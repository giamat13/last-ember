using System;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// One bird of a flock (#93). On the ground it lives: pecks, hops, looks around, flicks its wings and chirps. When
    /// you come near it freezes and stares at you (alert); when you come closer it flaps away, climbing, and reports
    /// back once it is out of sight. The model has two wings, each a child hinged at the body.
    /// </summary>
    public class Bird : MonoBehaviour, IDamageable, IInteractable
    {
        private enum Mode { Idle, Peck, Hop, Look, Flick, Alert, Flying, Dead }

        [SerializeField] private Transform wingLeft;
        [SerializeField] private Transform wingRight;
        [Tooltip("Wing roll (degrees) of a bird sitting with its wings folded.")]
        [SerializeField] private float foldDegrees = 75f;
        [SerializeField] private float flapDegrees = 50f;
        [SerializeField] private Vector2 flapHz = new Vector2(8f, 11f);
        [SerializeField] private Vector2 speed = new Vector2(6f, 9f);
        [Tooltip("Climb angle (degrees above the horizon).")]
        [SerializeField] private Vector2 climbDegrees = new Vector2(22f, 38f);
        [Tooltip("Seconds in the air before the bird is out of sight and goes back to the pool.")]
        [SerializeField] private Vector2 flightSeconds = new Vector2(4f, 6f);
        [Tooltip("Sideways turn (degrees) of the escape line, so a flock fans out.")]
        [SerializeField] private float fanDegrees = 35f;
        [Tooltip("Sideways sway (m/s) and its rate (Hz) while flying: birds never fly dead straight.")]
        [SerializeField] private float swayMetersPerSecond = 1.2f;
        [SerializeField] private float swayHz = 1.6f;
        [Tooltip("In the air: seconds of flapping, then seconds of gliding with open wings.")]
        [SerializeField] private Vector2 flapBurstSeconds = new Vector2(0.5f, 0.9f);
        [SerializeField] private Vector2 glideSeconds = new Vector2(0.15f, 0.35f);

        [Header("Species")]
        [Tooltip("Key of the name text: name.bird.<id>.")]
        [SerializeField] private string speciesId = "sparrow";
        [Tooltip("Relative chance that a new flock is this species.")]
        [SerializeField] private float weight = 1f;
        [Tooltip("Only seen in autumn and winter (birds of the cold north).")]
        [SerializeField] private bool coldOnly;
        [SerializeField] private Vector2Int flockSize = new Vector2Int(3, 6);

        [Header("Hunting")]
        [Tooltip("What a dead bird gives when you take it.")]
        [SerializeField] private ItemDefinition meat;
        [SerializeField] private int meatCount = 1;
        [Tooltip("Feathers for arrows (#68).")]
        [SerializeField] private ItemDefinition feather;
        [SerializeField] private int featherCount = 2;
        [SerializeField] private float takeSeconds = 1.5f;
        [Tooltip("Game hours a dead bird lies there before it rots away.")]
        [SerializeField] private float rotGameHours = 12f;

        [Header("On the ground")]
        [SerializeField] private Vector2 idleSeconds = new Vector2(0.6f, 2.8f);
        [SerializeField] private float peckPitchDegrees = 30f;
        [SerializeField] private float hopMeters = 0.14f;
        [SerializeField] private float hopHeight = 0.05f;
        [SerializeField] private float lookDegrees = 55f;
        [Tooltip("Share of idle moments that end in a chirp (needs a player within earshot).")]
        [Range(0f, 1f)] [SerializeField] private float chirpChance = 0.18f;
        [SerializeField] private float alertPitchDegrees = -12f;
        [SerializeField] private float alertTurnDegreesPerSecond = 360f;

        /// <summary>Called once when the bird has flown out of sight.</summary>
        public Action<Bird> Finished;
        /// <summary>Ground height (m) under a point, so hops follow the terrain.</summary>
        public Func<Vector3, float> Ground;

        /// <summary>Called once when the bird is shot or struck dead (the flock forgets it).</summary>
        public Action<Bird, bool> Died;
        /// <summary>Called when a dead bird is taken or has rotted away (it goes back to the pool).</summary>
        public Action<Bird> Gone;

        public float Weight => weight;
        public bool ColdOnly => coldOnly;
        public Vector2Int FlockSize => flockSize;
        /// <summary>Index of the species in the flock spawner (set by it).</summary>
        public int Kind { get; set; }
        private string Name => Loc.Get("name.bird." + speciesId);

        /// <summary>Crossing the sky (not scared from the ground).</summary>
        public bool IsSky { get; private set; }

        public bool IsDead => mode == Mode.Dead;
        public bool IsFlying => mode == Mode.Flying;

        private Mode mode = Mode.Idle;
        private Vector3 velocity, restPosition;
        private float delay, flightLeft, flapRate, flapPhase, swayPhase, modeTime, modeLength, nextAction;
        private float flapLeft, glideLeft, pitch, yawStart, yawTarget, wingOpen;
        private Vector3 hopFrom, hopTo;
        private bool airborne;
        private double diedAt;

        private Vector3 baseScale = Vector3.zero;

        private void Awake() => baseScale = transform.localScale;

        /// <summary>Flies across the sky (no scare): a steady line, flapping and gliding. Bigger, so it can be seen up high.</summary>
        public void Cruise(Vector3 position, Vector3 direction, float speedMetersPerSecond, float seconds, float sizeFactor)
        {
            if (baseScale == Vector3.zero) baseScale = transform.localScale;
            gameObject.SetActive(true);
            transform.localScale = baseScale * sizeFactor;
            transform.position = position;
            IsSky = true;
            mode = Mode.Flying;
            delay = 0f;
            airborne = true; // no take-off call
            velocity = direction.normalized * speedMetersPerSecond;
            flightLeft = seconds;
            flapRate = UnityEngine.Random.Range(flapHz.x, flapHz.y) * 0.7f;
            flapPhase = UnityEngine.Random.value * Mathf.PI * 2f;
            swayPhase = UnityEngine.Random.value * Mathf.PI * 2f;
            flapLeft = UnityEngine.Random.Range(flapBurstSeconds.x, flapBurstSeconds.y) * 1.5f;
            glideLeft = 0f;
            pitch = 0f;
            SetWings(0f);
        }

        public void Perch(Vector3 position, float yaw)
        {
            IsSky = false;
            if (baseScale != Vector3.zero) transform.localScale = baseScale;
            mode = Mode.Idle;
            airborne = false;
            diedAt = 0.0;
            restPosition = position;
            pitch = 0f;
            wingOpen = foldDegrees;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            nextAction = UnityEngine.Random.Range(0f, idleSeconds.y);
            gameObject.SetActive(true);
            SetWings(foldDegrees);
        }

        /// <summary>Freezes and stares at the threat: the moment before it flies.</summary>
        public void Alert(Vector3 threat)
        {
            if (mode == Mode.Flying || mode == Mode.Alert) return;
            mode = Mode.Alert;
            var to = threat - transform.position; to.y = 0f;
            yawTarget = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to).eulerAngles.y : transform.eulerAngles.y;
        }

        /// <summary>The threat went away: back to normal life.</summary>
        public void Relax()
        {
            if (mode != Mode.Alert) return;
            Begin(Mode.Idle, 0f);
            pitch = 0f;
            nextAction = UnityEngine.Random.Range(idleSeconds.x, idleSeconds.y);
        }

        /// <summary>Takes off after <paramref name="delaySeconds"/>, away from <paramref name="threat"/>.</summary>
        public void TakeOff(Vector3 threat, float delaySeconds)
        {
            if (mode == Mode.Flying) return;
            mode = Mode.Flying;
            delay = delaySeconds;
            var away = transform.position - threat;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            away = Quaternion.Euler(0f, UnityEngine.Random.Range(-fanDegrees, fanDegrees), 0f) * away.normalized;
            float climb = UnityEngine.Random.Range(climbDegrees.x, climbDegrees.y) * Mathf.Deg2Rad;
            velocity = (away * Mathf.Cos(climb) + Vector3.up * Mathf.Sin(climb)) * UnityEngine.Random.Range(speed.x, speed.y);
            flightLeft = UnityEngine.Random.Range(flightSeconds.x, flightSeconds.y);
            flapRate = UnityEngine.Random.Range(flapHz.x, flapHz.y);
            flapPhase = UnityEngine.Random.value * Mathf.PI * 2f;
            swayPhase = UnityEngine.Random.value * Mathf.PI * 2f;
            flapLeft = UnityEngine.Random.Range(flapBurstSeconds.x, flapBurstSeconds.y);
            glideLeft = 0f;
            pitch = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (mode == Mode.Dead) { if (GameClock.TotalHours - diedAt > rotGameHours) Gone?.Invoke(this); return; }
            if (mode == Mode.Flying) { Fly(dt); return; }
            if (mode == Mode.Alert) { LookAtThreat(dt); return; }
            modeTime += dt;
            switch (mode)
            {
                case Mode.Idle:
                    if ((nextAction -= dt) <= 0f) ChooseAction();
                    break;
                case Mode.Peck: // two quick dips of the beak
                    pitch = peckPitchDegrees * Mathf.Max(0f, Mathf.Sin(modeTime / modeLength * Mathf.PI * 4f));
                    if (modeTime >= modeLength) End();
                    break;
                case Mode.Hop:
                {
                    float t = Mathf.Clamp01(modeTime / modeLength);
                    var p = Vector3.Lerp(hopFrom, hopTo, t);
                    p.y += Mathf.Sin(t * Mathf.PI) * hopHeight;
                    transform.position = p;
                    pitch = -10f * Mathf.Sin(t * Mathf.PI);
                    if (t >= 1f) { restPosition = hopTo; End(); }
                    break;
                }
                case Mode.Look: // quick turn of the whole body, a short stare
                {
                    float t = Mathf.Clamp01(modeTime / 0.25f);
                    transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(yawStart, yawTarget, Mathf.SmoothStep(0f, 1f, t)), 0f);
                    if (modeTime >= modeLength) End();
                    break;
                }
                case Mode.Flick: // wings slip open and shut again
                    SetWings(foldDegrees - 35f * Mathf.Sin(Mathf.Clamp01(modeTime / modeLength) * Mathf.PI));
                    if (modeTime >= modeLength) { SetWings(foldDegrees); End(); }
                    break;
            }
            transform.rotation = Quaternion.Euler(pitch, transform.eulerAngles.y, 0f);
        }

        private void ChooseAction()
        {
            float r = UnityEngine.Random.value;
            if (r < chirpChance) { Chirp(); nextAction = UnityEngine.Random.Range(idleSeconds.x, idleSeconds.y); return; }
            r = UnityEngine.Random.value;
            if (r < 0.40f) Begin(Mode.Peck, UnityEngine.Random.Range(0.7f, 1.1f));
            else if (r < 0.65f) StartHop();
            else if (r < 0.90f) { yawStart = transform.eulerAngles.y; yawTarget = yawStart + UnityEngine.Random.Range(-lookDegrees, lookDegrees); Begin(Mode.Look, UnityEngine.Random.Range(0.5f, 1.2f)); }
            else Begin(Mode.Flick, 0.35f);
        }

        private void StartHop()
        {
            var dir = Quaternion.Euler(0f, transform.eulerAngles.y + UnityEngine.Random.Range(-70f, 70f), 0f) * Vector3.forward;
            hopFrom = restPosition;
            hopTo = restPosition + dir * UnityEngine.Random.Range(0.5f, 1f) * hopMeters;
            if (Ground != null) hopTo.y = Ground(hopTo);
            Begin(Mode.Hop, 0.22f);
        }

        private void Begin(Mode m, float length) { mode = m; modeTime = 0f; modeLength = length; }

        private void End()
        {
            mode = Mode.Idle;
            pitch = 0f;
            transform.position = restPosition;
            nextAction = UnityEngine.Random.Range(idleSeconds.x, idleSeconds.y);
        }

        private void Chirp() => PlayerAudio.PlayNamedAt("chirp", transform.position, 0.35f, 30f);

        private void LookAtThreat(float dt)
        {
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, yawTarget, alertTurnDegreesPerSecond * dt);
            pitch = Mathf.MoveTowards(pitch, alertPitchDegrees, 60f * dt); // stands tall
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        private void Fly(float dt)
        {
            if (delay > 0f) { delay -= dt; return; }
            if (!airborne)
            {
                airborne = true;
                SetWings(0f);
                PlayerAudio.PlayNamedAt("chirp", transform.position, 0.45f, 35f); // alarm call
            }
            swayPhase += swayHz * Mathf.PI * 2f * dt;
            var side = Vector3.Cross(Vector3.up, velocity).normalized;
            transform.position += (velocity + side * (Mathf.Sin(swayPhase) * swayMetersPerSecond)) * dt;
            transform.rotation = Quaternion.LookRotation(velocity) * Quaternion.Euler(0f, 0f, Mathf.Cos(swayPhase) * 12f);

            if (flapLeft > 0f)
            {
                flapLeft -= dt;
                flapPhase += flapRate * Mathf.PI * 2f * dt;
                SetWings(Mathf.Sin(flapPhase) * flapDegrees);
                if (flapLeft <= 0f) glideLeft = UnityEngine.Random.Range(glideSeconds.x, glideSeconds.y);
            }
            else
            {
                SetWings(-8f); // gliding, wings spread and a little raised
                if ((glideLeft -= dt) <= 0f) flapLeft = UnityEngine.Random.Range(flapBurstSeconds.x, flapBurstSeconds.y);
            }
            if ((flightLeft -= dt) <= 0f) Finish();
        }

        private void Finish()
        {
            mode = Mode.Idle;
            gameObject.SetActive(false);
            Finished?.Invoke(this);
        }

        /// <summary>Any hit kills a bird this small: it drops where it is and lies on its side.</summary>
        public void TakeHit(HitInfo hit)
        {
            if (mode == Mode.Dead) return;
            bool wasFlying = mode == Mode.Flying;
            mode = Mode.Dead;
            diedAt = GameClock.TotalHours;
            var p = transform.position;
            if (Ground != null) p.y = Ground(p);
            transform.SetPositionAndRotation(p + Vector3.up * 0.03f, Quaternion.Euler(0f, transform.eulerAngles.y, 90f));
            SetWings(foldDegrees);
            PlayerAudio.PlayNamedAt("chirp", p, 0.5f, 35f);
            Died?.Invoke(this, wasFlying);
        }

        public string GetDisplayName(PlayerContext p) => mode == Mode.Dead ? Loc.Format("name.dead", Name) : null;
        public string GetActionLabel(PlayerContext p) => mode == Mode.Dead ? Loc.Get("hud.pickup") : null;
        public float GetHoldSeconds(PlayerContext p) => takeSeconds / p.Skills.Model.GatherSpeed;

        public void Interact(PlayerContext p)
        {
            if (mode != Mode.Dead) return;
            Give(p, meat, meatCount);
            Give(p, feather, featherCount);
            PlayerAudio.Play(PlayerAudio.Sfx.HitFlesh, 0.4f);
            GameEvents.Message(Loc.Format("msg.butchered", Name));
            Gone?.Invoke(this);
        }

        private void Give(PlayerContext p, ItemDefinition item, int count)
        {
            if (item == null) return;
            int given = p.Bag.Give(item, count);
            if (given < count) WorldItem.Spawn(new ItemStack(item, count - given, GameClock.TotalHours), transform.position + Vector3.up * 0.3f, Quaternion.identity);
        }

        /// <summary>Called when the flock is dropped without a scare (the player walked far away).</summary>
        public void Recycle()
        {
            mode = Mode.Idle;
            gameObject.SetActive(false);
        }

        // 0 = wings open flat, foldDegrees = folded back along the body. Between: swept back by the same share.
        private void SetWings(float degrees)
        {
            float t = Mathf.Clamp01(degrees / foldDegrees);
            float yaw = 80f * t, roll = degrees * (1f - 0.7f * t);
            if (wingLeft != null) wingLeft.localRotation = Quaternion.Euler(0f, -yaw, 0f) * Quaternion.Euler(0f, 0f, roll);
            if (wingRight != null) wingRight.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -roll);
        }
    }
}

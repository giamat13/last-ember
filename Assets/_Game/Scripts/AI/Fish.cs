using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>
    /// A fish swimming in the river. Wanders slowly near its home spot between the river bed and the surface,
    /// darts away from a wading or moving player. Killed by a spear (or stone), it becomes a fish item.
    /// </summary>
    public class Fish : MonoBehaviour, IDamageable
    {
        [Tooltip("Keeps the fish this far (m) above the bed and below the surface.")]
        [SerializeField] private float waterMargin = 0.12f;
        [SerializeField] private float turnSpeed = 4f;
        [Tooltip("Body wave while swimming: tail beats per second when holding still and per m/s of speed.")]
        [SerializeField] private float beatsAtRest = 0.9f;
        [SerializeField] private float beatsPerMetre = 1.6f;
        [Tooltip("Bend (degrees) of the last spine bone at full swimming speed; the head swings a little the other way.")]
        [SerializeField] private float bendDegrees = 14f;
        [Tooltip("Phase delay (radians) of the wave from one spine bone to the next: the wave runs head to tail.")]
        [SerializeField] private float waveLag = 0.9f;
        [Tooltip("Upward speed (m/s) of a leap out of the water.")]
        [SerializeField] private float jumpSpeed = 3.6f;
        [SerializeField] private float fleeSeconds = 1.6f;
        [Tooltip("A player moving faster than this (m/s) near the fish scares it.")]
        [SerializeField] private float scarePlayerSpeed = 1.2f;
        [Tooltip("Killed within this distance (m) of the player, the fish stays on the spear and goes into the bag.")]
        [SerializeField] private float spearKeepDistance = 3.2f;

        private FishDefinition definition;
        private float health;
        private Vector3 home, target, heading;
        private float speed, beatPhase, fleeUntil, retargetAt;
        private bool jumping;
        private Vector3 jumpVelocity;
        private Transform[] spine;
        private Quaternion[] spineRest;
        private Vector3[] spineAxis;
        private Vector3 lastPlayerPos;
        private static int groundMask;

        public FishDefinition Definition => definition;
        public System.Action<Fish> Despawned;
        /// <summary>Raised when a leaping fish falls back into the water.</summary>
        public System.Action<Fish> Landed;
        public bool Jumping => jumping;

        private void Awake()
        {
            var skin = GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin == null || skin.bones.Length == 0) return;
            spine = skin.bones;
            spineRest = new Quaternion[spine.Length];
            spineAxis = new Vector3[spine.Length];
            for (int i = 0; i < spine.Length; i++)
            {
                spineRest[i] = spine[i].localRotation;
                spineAxis[i] = spine[i].InverseTransformDirection(transform.up);
            }
        }

        public void Spawn(FishDefinition def, Vector3 pos)
        {
            definition = def;
            health = def.health;
            home = pos;
            transform.position = pos;
            heading = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            transform.rotation = Quaternion.LookRotation(heading);
            fleeUntil = 0f;
            jumping = false;
            PickTarget();
            if (PlayerContext.Local != null) lastPlayerPos = PlayerContext.Local.transform.position;
            if (groundMask == 0) groundMask = ~LayerMask.GetMask("Water", "Player", "FirstPerson", "Animal");
        }

        /// <summary>Height of the river bed under a point, or null where there is no ground.</summary>
        private static float? BedAt(Vector3 p)
        {
            var from = new Vector3(p.x, RiverWater.Level + 2f, p.z);
            return Physics.Raycast(from, Vector3.down, out var hit, 60f, groundMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : (float?)null;
        }

        private bool DeepEnough(Vector3 p)
        {
            var bed = BedAt(p);
            return bed.HasValue && RiverWater.Level - bed.Value >= definition.minDepth;
        }

        private void PickTarget()
        {
            for (int i = 0; i < 6; i++)
            {
                var c = Random.insideUnitCircle * definition.homeRadius;
                var p = home + new Vector3(c.x, 0f, c.y);
                if (DeepEnough(p)) { target = p; break; }
            }
            retargetAt = Time.time + Random.Range(4f, 10f);
        }

        private void Update()
        {
            if (definition == null || !RiverWater.HasWater) return;
            float dt = Time.deltaTime;
            Vector3 pos = transform.position;
            if (jumping) { UpdateJump(dt); return; }

            var player = PlayerContext.Local;
            if (player != null && dt > 0f)
            {
                Vector3 pp = player.transform.position;
                float playerSpeed = (pp - lastPlayerPos).magnitude / dt;
                lastPlayerPos = pp;
                bool wading = RiverWater.DepthAt(pp) > 0.15f;
                Vector3 away = pos - pp; away.y = 0f;
                if (away.magnitude < definition.fleeRange && (wading || playerSpeed > scarePlayerSpeed))
                    Scare(away);
            }

            bool fleeing = Time.time < fleeUntil;
            Vector3 want = target - pos; want.y = 0f;
            if (!fleeing && (want.magnitude < 0.5f || Time.time > retargetAt)) { PickTarget(); want = target - pos; want.y = 0f; }
            if (fleeing) want = heading;
            if (want.sqrMagnitude > 0.0001f)
                heading = Vector3.Slerp(heading, want.normalized, (fleeing ? turnSpeed * 3f : turnSpeed) * dt).normalized;

            // the current: a fish that holds lies facing upstream and swims to stay; one that does not drifts with it (#154)
            Vector3 flow = RiverWater.FlowAt(pos);
            float hold = fleeing ? 1f : definition.currentHold;
            if (!fleeing && hold > 0.5f && flow.sqrMagnitude > 0.0025f)
                heading = Vector3.Slerp(heading, -flow.normalized, (hold - 0.5f) * turnSpeed * dt).normalized;

            float wantSpeed = fleeing ? definition.dartSpeed : definition.swimSpeed;
            speed = Mathf.MoveTowards(speed, wantSpeed, definition.dartSpeed * 3f * dt);
            Vector3 next = pos + heading * (speed * dt) + flow * ((1f - hold) * dt);
            var bed = BedAt(next);
            if (!bed.HasValue || RiverWater.Level - bed.Value < definition.minDepth)
            {
                // the bank: turn back instead of beaching
                heading = -heading; fleeUntil = 0f; PickTarget();
                return;
            }
            // fleeing fish dive to the bottom, calm ones cruise near the surface
            float wantY = fleeing ? bed.Value + waterMargin : RiverWater.Level - definition.cruiseDepth;
            next.y = Mathf.Clamp(Mathf.Lerp(pos.y, wantY, dt), bed.Value + waterMargin, RiverWater.Level - waterMargin);
            transform.position = next;

            float effort = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01((speed + flow.magnitude * hold) / Mathf.Max(0.01f, definition.swimSpeed)));
            Swim(dt, effort * (fleeing ? 1.4f : 1f), Quaternion.LookRotation(heading));
        }

        /// <summary>A travelling wave along the spine: small at the head, strongest at the tail.</summary>
        private void Swim(float dt, float effort, Quaternion facing)
        {
            beatPhase += dt * Mathf.PI * 2f * (beatsAtRest + speed * beatsPerMetre);
            float bend = bendDegrees * effort;
            transform.rotation = facing * Quaternion.Euler(0f, -Mathf.Sin(beatPhase) * bend * 0.2f, 0f);
            if (spine == null) return;
            for (int i = 0; i < spine.Length; i++)
            {
                float k = (i + 1f) / spine.Length;
                spine[i].localRotation = spineRest[i] * Quaternion.AngleAxis(Mathf.Sin(beatPhase - i * waveLag) * bend * k, spineAxis[i]);
            }
        }

        /// <summary>Leaps out of the water (a salmon on its run, a trout after a fly). False when the spot is not right.</summary>
        public bool Jump()
        {
            if (jumping || definition == null || !RiverWater.HasWater || RiverWater.Frozen) return false;
            float flight = 2f * jumpSpeed / -Physics.gravity.y;
            Vector3 landing = transform.position + heading * (speed + 1f) * flight;
            if (!DeepEnough(landing)) return false;
            jumping = true;
            var p = transform.position; p.y = RiverWater.Level - 0.05f;
            transform.position = p;
            jumpVelocity = heading * (speed + 1f) + Vector3.up * jumpSpeed * Random.Range(0.8f, 1.1f);
            return true;
        }

        private void UpdateJump(float dt)
        {
            jumpVelocity += Physics.gravity * dt;
            transform.position += jumpVelocity * dt;
            speed = definition.dartSpeed;
            Swim(dt, 1.6f, Quaternion.LookRotation(jumpVelocity));
            if (jumpVelocity.y >= 0f || transform.position.y > RiverWater.Level - 0.1f) return;
            jumping = false;
            Landed?.Invoke(this);
        }

        private void Scare(Vector3 away)
        {
            if (away.sqrMagnitude < 0.0001f) away = heading;
            heading = away.normalized;
            fleeUntil = Time.time + fleeSeconds;
        }

        public void TakeHit(HitInfo hit)
        {
            if (definition == null) return;
            health -= hit.Damage;
            if (health > 0f) { Scare(transform.position - hit.Point + hit.Direction); return; }

            var stack = new ItemStack(definition.item, 1, GameClock.TotalHours);
            var player = PlayerContext.Local;
            bool kept = player != null && Vector3.Distance(player.transform.position, transform.position) <= spearKeepDistance
                        && player.Bag.Give(definition.item, 1) == 1;
            if (kept)
            {
                PlayerAudio.Play(PlayerAudio.Sfx.HitFlesh, 0.5f);
                GameEvents.Message(Loc.Format("msg.speared", definition.displayName));
            }
            else
            {
                // A dead fish floats belly-up where it was hit.
                var surface = new Vector3(transform.position.x, RiverWater.Level - 0.03f, transform.position.z);
                var item = WorldItem.Spawn(stack, surface, Quaternion.Euler(0f, transform.eulerAngles.y, 180f));
                var rb = item != null ? item.GetComponent<Rigidbody>() : null;
                if (rb != null) rb.isKinematic = true;
                GameEvents.Message(Loc.Format("msg.killed", definition.displayName));
            }
            Despawn();
        }

        public void Despawn()
        {
            if (Despawned != null) Despawned(this);
            else Destroy(gameObject);
        }
    }
}

using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>
    /// Procedural first-person arms: lag behind the head on a spring, bob with steps, swing/thrust/throw/eat
    /// with wind-up, strike and eased recovery, turning about the elbow; shiver when cold.
    /// </summary>
    public class FirstPersonHands : MonoBehaviour
    {
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform leftArm;
        [SerializeField] private float swayAmount = 0.02f;
        [SerializeField] private float swaySmooth = 8f;

        [Tooltip("Degrees the arms lag behind a fast turn of the head.")]
        [SerializeField] private float swayDegrees = 4f;
        [Tooltip("Arm-local point the arm turns about: the elbow, so swings move the hand in an arc, not spin it.")]
        [SerializeField] private Vector3 elbow = new Vector3(0f, -0.02f, -0.3f);

        private PlayerContext ctx;
        private Vector3 rightRest, leftRest;
        private Quaternion rightRestRot, leftRestRot;
        private Vector2 sway, swayVel, leftSway, leftSwayVel;
        private float bobAmp, sprintBlend;
        private float swing = -1f, swingDuration = 0.4f;
        private bool thrust;
        private float eat = -1f;
        private float throwT = -1f;
        private bool aiming;
        private bool holding;
        private float aimBlend, holdBlend, torchBlend;
        private HandGrip grip;
        [Header("Torch grip (designed in Blender against the arm mesh)")]
        [Tooltip("Camera-space move of the arm while holding a torch.")]
        [SerializeField] private Vector3 torchGripOffset = new Vector3(0f, 0.04f, 0f);
        [Tooltip("Turn of the arm: the roll stands the fist's hole (and the torch in it) upright, the pitch leans it forward.")]
        [SerializeField] private Vector3 torchGripEuler = new Vector3(0f, 0f, -62f);
        [Tooltip("The same right arm with the fingers closed round a stick and the wrist cocked (le_arms torch pose); shown instead of the normal hand while the grip is Torch.")]
        [SerializeField] private GameObject rightHandMesh;
        [SerializeField] private GameObject rightTorchHandMesh;
        [Header("Working (preparing an item)")]
        [Tooltip("How far the right hand moves and tilts at each beat of work.")]
        [SerializeField] private Vector3 workTapOffset = new Vector3(0f, -0.03f, 0.05f);
        [SerializeField] private float workTiltDegrees = 20f;
        private CraftingSystem crafting;
        private WorkDust dust;
        private int lastBeat = -1;

        private void Awake()
        {
            ctx = GetComponentInParent<PlayerContext>();
            crafting = ctx.GetComponent<CraftingSystem>();
            dust = gameObject.AddComponent<WorkDust>();
            rightRest = rightArm.localPosition; rightRestRot = rightArm.localRotation;
            leftRest = leftArm.localPosition; leftRestRot = leftArm.localRotation;
        }

        /// <summary>Share of a swing (0..1) when the blow lands: the end of the fast strike in <see cref="Blow"/>.</summary>
        public static float HitMoment(bool isThrust) => isThrust ? ThrustHitEnd : SwingHitEnd;
        private const float ThrustHitEnd = 0.45f, SwingHitEnd = 0.48f;
        private float hitStop;

        /// <summary>Holds the arm still for a moment where the blow landed: the weight of the hit.</summary>
        public void HitStop(float seconds) => hitStop = Mathf.Max(hitStop, seconds);

        public float PlaySwing(bool isThrust, float slow = 1f) { swing = 0f; thrust = isThrust; return swingDuration = (isThrust ? 0.42f : 0.55f) * slow; }
        public void PlayEat() => eat = 0f;
        public void PlayThrow() => throwT = 0f;
        public void SetAiming(bool a) => aiming = a;
        public void SetHolding(bool h) => holding = h;
        public void SetGrip(HandGrip g) => grip = g;

        /// <summary>
        /// A blow's shape over t 0..1: a short pull back (to -wind) until windEnd, a fast strike to 1 by hitEnd,
        /// then an eased return to rest. Real blows load first and spend most of their time recovering.
        /// </summary>
        public static float Blow(float t, float windEnd, float hitEnd, float wind)
        {
            if (t <= 0f || t >= 1f) return 0f;
            if (t < windEnd) return -wind * Mathf.SmoothStep(0f, 1f, t / windEnd);
            if (t < hitEnd) { float k = (t - windEnd) / (hitEnd - windEnd); return Mathf.Lerp(-wind, 1f, 1f - (1f - k) * (1f - k)); }
            return 1f - Mathf.SmoothStep(0f, 1f, (t - hitEnd) / (1f - hitEnd));
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            var m = ctx.Motor;
            Vector2 look = ctx != null && !ctx.InputBlocked ? ctx.Controls.Look.ReadValue<Vector2>() : Vector2.zero;
            // Arms trail the head: a damped spring, the left a touch slower so the two don't move as one block.
            Vector2 swayTarget = Vector2.ClampMagnitude(-look * swayAmount * 0.05f, 0.05f);
            sway = Vector2.SmoothDamp(sway, swayTarget, ref swayVel, 1f / swaySmooth);
            leftSway = Vector2.SmoothDamp(leftSway, swayTarget, ref leftSwayVel, 1.4f / swaySmooth);

            // Step bob: amplitude eases in and out, so stopping, landing or starting a sprint never pops.
            float ampTarget = m.IsGrounded ? Mathf.Clamp01(m.HorizontalSpeed / 4f) * (m.IsSprinting ? 0.03f : 0.015f) : 0f;
            bobAmp = Mathf.Lerp(bobAmp, ampTarget, dt * 6f);
            float ph = m.StepPhase * Mathf.PI * 2f;
            Vector3 bob = new Vector3(Mathf.Cos(ph) * bobAmp, -Mathf.Abs(Mathf.Sin(ph)) * bobAmp * 1.2f, 0f);
            float bobRoll = Mathf.Cos(ph) * bobAmp * 80f;

            // Breathing idle + cold shiver
            float breathe = Mathf.Sin(Time.time * (ctx.Vitals.Model.Stamina < 40f ? 3.2f : 1.4f));
            float cold = ctx.Vitals.Model.Warmth < ctx.Vitals.Settings.lowThreshold
                ? Mathf.InverseLerp(ctx.Vitals.Settings.lowThreshold, 0f, ctx.Vitals.Model.Warmth) : 0f;
            Vector3 shiver = new Vector3(Mathf.PerlinNoise(Time.time * 30f, 1f) - 0.5f, Mathf.PerlinNoise(2f, Time.time * 30f) - 0.5f, 0f) * cold * 0.012f;

            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, dt * 4f);
            float aim = Mathf.SmoothStep(0f, 1f, aimBlend);
            sprintBlend = Mathf.MoveTowards(sprintBlend, m.IsSprinting && m.HorizontalSpeed > 4f ? 1f : 0f, dt * 3f);
            holdBlend = Mathf.MoveTowards(holdBlend, holding ? 1f : 0f, dt * 4f);
            torchBlend = Mathf.MoveTowards(torchBlend, holding && grip == HandGrip.Torch ? 1f : 0f, dt * 4f);

            // Right arm: offsets in camera space, turns about the elbow.
            Vector3 rOff = new Vector3(sway.x, sway.y, 0f) + bob + shiver + Vector3.up * breathe * 0.004f;
            Quaternion rTurn = Quaternion.Euler(-sway.y * swayDegrees * 20f + breathe * 0.6f, sway.x * swayDegrees * 20f, bobRoll - sway.x * swayDegrees * 10f);
            rTurn *= Quaternion.Euler(new Vector3(15f, -10f, 10f) * sprintBlend);
            rOff += new Vector3(0.05f, 0.12f, -0.15f) * aim;          // raise spear over shoulder
            rTurn *= Quaternion.Euler(-35f * aim, 0f, 0f);
            float tg = Mathf.SmoothStep(0f, 1f, torchBlend);
            rOff += torchGripOffset * tg;
            rTurn *= Quaternion.Euler(torchGripEuler * tg);
            if (rightTorchHandMesh != null && rightTorchHandMesh.activeSelf != (tg > 0.5f))
            {
                rightTorchHandMesh.SetActive(tg > 0.5f);
                rightHandMesh.SetActive(tg <= 0.5f);
            }
            ApplyWork(ref rOff, ref rTurn);

            if (swing >= 0f)
            {
                if (hitStop > 0f) hitStop -= dt;
                else swing += dt / swingDuration;
                if (thrust)
                {
                    float s = Blow(swing, 0.3f, ThrustHitEnd, 0.35f);
                    rOff += new Vector3(-0.04f, 0.03f, 0.32f) * s;
                    rTurn *= Quaternion.Euler(6f * s, 0f, 0f);
                }
                else
                {
                    float s = Blow(swing, 0.3f, SwingHitEnd, 0.45f);
                    rOff += new Vector3(-0.22f, -0.06f, 0.16f) * s;
                    rTurn *= Quaternion.Euler(35f * s, -45f * s, -15f * s);
                }
                if (swing >= 1f) swing = -1f;
            }
            if (throwT >= 0f)
            {
                throwT += dt / 0.5f;
                float s = Blow(throwT, 0.35f, 0.5f, 0.6f);
                rOff += new Vector3(-0.05f, 0.06f, 0.38f) * s;
                rTurn *= Quaternion.Euler(55f * s, 0f, 0f);
                if (throwT >= 1f) throwT = -1f;
            }
            if (eat >= 0f)
            {
                eat += dt / 1.1f;
                // Up to the mouth, a few small chews, back down.
                float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.3f, eat)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, eat)));
                float chew = Mathf.Sin(Mathf.InverseLerp(0.3f, 0.75f, eat) * Mathf.PI * 6f) * up;
                rOff += new Vector3(-0.18f, 0.18f, -0.1f) * up + Vector3.down * 0.008f * chew;
                rTurn *= Quaternion.Euler(-30f * up + 4f * chew, -30f * up, 0f);
                if (eat >= 1f) eat = -1f;
            }
            Pose(rightArm, rightRest, rightRestRot, rOff, rTurn);

            // Left arm: lowered when the right hand holds something, otherwise relaxed; mirrors the bob.
            Vector3 lOff = new Vector3(leftSway.x, leftSway.y, 0f) * 0.8f + new Vector3(-bob.x, bob.y, 0f) * 0.9f + shiver + Vector3.up * breathe * 0.004f;
            lOff += new Vector3(0f, -0.03f, 0f) * (1f - holdBlend) + new Vector3(0f, -0.1f, 0f) * aim;
            Quaternion lTurn = Quaternion.Euler(-leftSway.y * swayDegrees * 16f + breathe * 0.6f, leftSway.x * swayDegrees * 16f, -bobRoll - leftSway.x * swayDegrees * 8f);
            Pose(leftArm, leftRest, leftRestRot, lOff, lTurn);
        }

        /// <summary>Rest pose, then turned about the elbow and moved by offset (camera space).</summary>
        private void Pose(Transform arm, Vector3 rest, Quaternion restRot, Vector3 offset, Quaternion turn)
        {
            Quaternion rot = turn * restRot;
            arm.localRotation = rot;
            arm.localPosition = rest + offset + restRot * elbow - rot * elbow;
        }

        /// <summary>While preparing an item the hand taps once per beat; each tap throws a puff of dust.</summary>
        private void ApplyWork(ref Vector3 rPos, ref Quaternion rRot)
        {
            if (crafting == null || !crafting.IsCrafting || crafting.Beats <= 0f) { lastBeat = -1; return; }
            float beatPos = crafting.Progress01 * crafting.Beats;
            float tap = (1f + Mathf.Cos(beatPos * Mathf.PI * 2f)) * 0.5f; // 1 exactly on each beat: the blow lands
            rPos += workTapOffset * tap;
            rRot *= Quaternion.Euler(workTiltDegrees * tap, 0f, 0f);
            int beat = Mathf.FloorToInt(beatPos);
            if (beat != lastBeat) { lastBeat = beat; dust.Puff(rightArm.position); }
        }
    }
}

using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>
    /// Procedural first-person arms: sway with the mouse, bob with steps, swing/thrust/throw/eat motions,
    /// shiver when cold. Placeholder arms until the Blender hands arrive in phase 3.
    /// </summary>
    public class FirstPersonHands : MonoBehaviour
    {
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform leftArm;
        [SerializeField] private float swayAmount = 0.02f;
        [SerializeField] private float swaySmooth = 8f;

        private PlayerContext ctx;
        private Vector3 rightRest, leftRest;
        private Quaternion rightRestRot, leftRestRot;
        private Vector3 sway;
        private float swing = -1f, swingDuration = 0.4f;
        private bool thrust;
        private float eat = -1f;
        private float throwT = -1f;
        private bool aiming;
        private bool holding;
        private float aimBlend;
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

        public void PlaySwing(bool isThrust) { swing = 0f; thrust = isThrust; swingDuration = isThrust ? 0.35f : 0.45f; }
        public void PlayEat() => eat = 0f;
        public void PlayThrow() => throwT = 0f;
        public void SetAiming(bool a) => aiming = a;
        public void SetHolding(bool h) => holding = h;

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            Vector2 look = ctx != null && !ctx.InputBlocked ? ctx.Controls.Look.ReadValue<Vector2>() : Vector2.zero;
            Vector3 targetSway = new Vector3(-look.x, -look.y, 0f) * swayAmount * 0.05f;
            targetSway = Vector3.ClampMagnitude(targetSway, 0.05f);
            sway = Vector3.Lerp(sway, targetSway, dt * swaySmooth);

            var m = ctx.Motor;
            float ph = m.StepPhase * Mathf.PI * 2f;
            float amp = m.IsGrounded ? Mathf.Clamp01(m.HorizontalSpeed / 4f) * (m.IsSprinting ? 0.03f : 0.015f) : 0f;
            Vector3 bob = new Vector3(Mathf.Cos(ph) * amp, Mathf.Sin(ph * 2f) * amp * 0.6f, 0f);

            // Breathing idle + cold shiver
            float breathe = Mathf.Sin(Time.time * (ctx.Vitals.Model.Stamina < 40f ? 3.2f : 1.4f)) * 0.004f;
            float cold = ctx.Vitals.Model.Warmth < ctx.Vitals.Settings.lowThreshold
                ? Mathf.InverseLerp(ctx.Vitals.Settings.lowThreshold, 0f, ctx.Vitals.Model.Warmth) : 0f;
            Vector3 shiver = new Vector3(Mathf.PerlinNoise(Time.time * 30f, 1f) - 0.5f, Mathf.PerlinNoise(2f, Time.time * 30f) - 0.5f, 0f) * cold * 0.012f;

            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, dt * 5f);

            // Right arm actions
            Vector3 rPos = rightRest + sway + bob + shiver + Vector3.up * breathe;
            Quaternion rRot = rightRestRot;
            if (sprintTilt(m)) rRot *= Quaternion.Euler(15f, -10f, 10f);
            rPos += new Vector3(0.05f, 0.12f, -0.15f) * aimBlend;          // raise spear over shoulder
            rRot *= Quaternion.Euler(-35f * aimBlend, 0f, 0f);
            ApplyWork(ref rPos, ref rRot);

            if (swing >= 0f)
            {
                swing += dt / swingDuration;
                float s = Mathf.Sin(Mathf.Clamp01(swing) * Mathf.PI);
                if (thrust) rPos += new Vector3(-0.05f, 0.03f, 0.35f) * s;
                else { rPos += new Vector3(-0.25f, -0.05f, 0.2f) * s; rRot *= Quaternion.Euler(40f * s, -50f * s, 0f); }
                if (swing >= 1f) swing = -1f;
            }
            if (throwT >= 0f)
            {
                throwT += dt / 0.35f;
                float s = Mathf.Sin(Mathf.Clamp01(throwT) * Mathf.PI);
                rPos += new Vector3(-0.05f, 0.05f, 0.4f) * s;
                rRot *= Quaternion.Euler(60f * s, 0f, 0f);
                if (throwT >= 1f) throwT = -1f;
            }
            if (eat >= 0f)
            {
                eat += dt / 0.9f;
                float s = Mathf.Sin(Mathf.Clamp01(eat) * Mathf.PI);
                rPos += new Vector3(-0.18f, 0.18f, -0.1f) * s;
                rRot *= Quaternion.Euler(-30f * s, -30f * s, 0f);
                if (eat >= 1f) eat = -1f;
            }
            rightArm.localPosition = rPos;
            rightArm.localRotation = rRot;

            // Left arm: lowered when holding something, otherwise relaxed. Shivers too.
            Vector3 lPos = leftRest + sway * 0.8f + bob * 0.9f + shiver + Vector3.up * breathe;
            if (!holding) lPos += new Vector3(0f, -0.03f, 0f);
            lPos += new Vector3(0f, -0.1f, 0f) * aimBlend;
            leftArm.localPosition = lPos;
            leftArm.localRotation = leftRestRot;
        }

        private static bool sprintTilt(PlayerMotor m) => m.IsSprinting && m.HorizontalSpeed > 4f;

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

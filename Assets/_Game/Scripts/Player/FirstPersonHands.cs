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
        // where the hands meet over the work, in front of the chest (camera space, from the rest pose)
        private static readonly Vector3 WorkRight = new Vector3(-0.03f, 0.045f, -0.115f), WorkRightEuler = new Vector3(-28f, -13f, 0f);
        private static readonly Vector3 WorkLeft = new Vector3(0.05f, 0.06f, -0.085f), WorkLeftEuler = new Vector3(-28f, 13f, 0f);
        [Header("Working (preparing an item, #164)")]
        [Tooltip("Arm movement for each kind of work; the recipe says which one.")]
        [SerializeField] private WorkShape[] workShapes =
        {
            new WorkShape { motion = WorkMotion.Knap, blow = true, debris = WorkDebris.Dust,
                rightPose = WorkRight, rightPoseEuler = WorkRightEuler,
                leftPose = WorkLeft, leftPoseEuler = WorkLeftEuler,
                rightStroke = new Vector3(-0.01f, -0.045f, 0.01f), rightStrokeEuler = new Vector3(28f, 0f, 0f),
                leftStroke = new Vector3(0f, -0.004f, 0f) },
            new WorkShape { motion = WorkMotion.Carve, blow = true, debris = WorkDebris.Chips,
                rightPose = WorkRight, rightPoseEuler = WorkRightEuler,
                leftPose = WorkLeft, leftPoseEuler = WorkLeftEuler,
                rightStroke = new Vector3(0.035f, -0.01f, 0.04f), rightStrokeEuler = new Vector3(8f, -12f, 0f),
                leftStroke = new Vector3(0f, 0f, -0.003f) },
            new WorkShape { motion = WorkMotion.Twist, blow = false,
                rightPose = WorkRight, rightPoseEuler = WorkRightEuler,
                leftPose = WorkLeft, leftPoseEuler = WorkLeftEuler,
                rightStroke = new Vector3(0f, 0.008f, 0f), rightStrokeEuler = new Vector3(0f, 0f, 30f),
                leftStroke = new Vector3(0f, -0.006f, 0f), leftStrokeEuler = new Vector3(0f, 0f, -24f) },
            new WorkShape { motion = WorkMotion.Wrap, blow = false,
                rightPose = WorkRight, rightPoseEuler = WorkRightEuler,
                leftPose = WorkLeft, leftPoseEuler = WorkLeftEuler,
                rightStroke = new Vector3(0f, 0.03f, 0f), rightStrokeEuler = new Vector3(18f, 0f, 0f),
                rightCircle = new Vector3(0f, 0f, -0.028f), leftStrokeEuler = new Vector3(0f, 0f, 6f) },
            new WorkShape { motion = WorkMotion.Weave, blow = false,
                rightPose = WorkRight, rightPoseEuler = WorkRightEuler,
                leftPose = WorkLeft, leftPoseEuler = WorkLeftEuler,
                rightStroke = new Vector3(-0.02f, 0f, 0.025f), rightStrokeEuler = new Vector3(0f, -10f, 0f),
                rightCircle = new Vector3(0f, 0.018f, 0f), leftStrokeEuler = new Vector3(0f, 6f, 0f) },
        };
        [Tooltip("Share of a beat at which a blow lands (debris flies).")]
        [SerializeField] private float workHitMoment = 0.5f;
        private CraftingSystem crafting;
        private CraftVisual craftVisual;
        private WorkDust dust, chips;
        private int lastBeat = -1;
        private float workBlend;
        private Vector3 leftWorkOffset;
        private Quaternion leftWorkTurn = Quaternion.identity;

        private void Awake()
        {
            ctx = GetComponentInParent<PlayerContext>();
            crafting = ctx.GetComponent<CraftingSystem>();
            craftVisual = GetComponent<CraftVisual>();
            dust = gameObject.AddComponent<WorkDust>();
            chips = gameObject.AddComponent<WorkDust>().AsWoodChips();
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

        /// <summary>A cup to the mouth and tipped (#28); burnt: a quick sip, the hand jerks away and shakes.</summary>
        public void PlayDrink(bool burnt) { drink = 0f; drinkBurnt = burnt; }
        public bool Drinking => drink >= 0f;
        private float drink = -1f;
        private bool drinkBurnt;

        // Brewing tea (#28): both hands over the cup in the work pose, the right reaching to a point. Set each frame.
        private bool brewCalled;
        // brewing happens lower and further out than crafting, so the cup and both hands stay in view
        private static readonly Vector3 BrewBase = new Vector3(0f, -0.1f, 0.1f);
        private float brewW, brewReachW;
        private Vector3 brewLeftExtra, brewLeftEuler, brewRightEuler, brewReach;
        private Transform brewRightAnchor;

        /// <summary>Called every frame while brewing; the pose eases out when the calls stop.</summary>
        public void Brew(Vector3 leftExtra, Vector3 leftEuler, Vector3 rightEuler, Transform rightAnchor, Vector3 rightTarget, float reach)
        {
            brewCalled = true;
            brewLeftExtra = leftExtra; brewLeftEuler = leftEuler; brewRightEuler = rightEuler;
            brewRightAnchor = rightAnchor; brewReach = rightTarget; brewReachW = Mathf.Clamp01(reach);
        }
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
            torchBlend = Mathf.MoveTowards(torchBlend, holding && grip != HandGrip.Fist ? 1f : 0f, dt * 4f);

            // Right arm: offsets in camera space, turns about the elbow.
            Vector3 rOff = new Vector3(sway.x, sway.y, 0f) + bob + shiver + Vector3.up * breathe * 0.004f;
            Vector3 carried = rOff;
            Quaternion rTurn = Quaternion.Euler(-sway.y * swayDegrees * 20f + breathe * 0.6f, sway.x * swayDegrees * 20f, bobRoll - sway.x * swayDegrees * 10f);
            rTurn *= Quaternion.Euler(new Vector3(15f, -10f, 10f) * sprintBlend);
            rOff += new Vector3(0.05f, 0.12f, -0.15f) * aim;          // raise spear over shoulder
            rTurn *= Quaternion.Euler(-35f * aim, 0f, 0f);
            float tg = Mathf.SmoothStep(0f, 1f, torchBlend) * (1f - workBlend); // working: the torch is put aside
            rOff += torchGripOffset * tg;
            rTurn *= Quaternion.Euler(torchGripEuler * tg);
            if (rightTorchHandMesh != null && rightTorchHandMesh.activeSelf != (tg > 0.5f))
            {
                rightTorchHandMesh.SetActive(tg > 0.5f);
                rightHandMesh.SetActive(tg <= 0.5f);
            }
            ApplyWork(dt, ref rOff, ref rTurn);
            brewW = Mathf.MoveTowards(brewW, brewCalled ? 1f : 0f, dt * 3f);
            if (!brewCalled) brewReachW = Mathf.MoveTowards(brewReachW, 0f, dt * 3f);
            brewCalled = false;
            float bw = Mathf.SmoothStep(0f, 1f, brewW);
            rOff += (WorkRight + BrewBase) * bw;
            rTurn *= Quaternion.Euler((WorkRightEuler + brewRightEuler) * bw);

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
            if (drink >= 0f)
            {
                drink += dt / (drinkBurnt ? 0.9f : 1.6f);
                if (drinkBurnt)
                {
                    // up, a sip, a jerk away from the mouth and a shake of the hand
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.3f, drink)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.55f, drink)));
                    float jerk = Mathf.Sin(Mathf.InverseLerp(0.35f, 1f, drink) * Mathf.PI) * (1f - Mathf.InverseLerp(0.5f, 1f, drink));
                    float shake = Mathf.Sin(drink * 70f) * jerk;
                    rOff += new Vector3(-0.17f, 0.2f, -0.1f) * up + new Vector3(0.06f, -0.04f, 0.05f) * jerk + Vector3.right * 0.01f * shake;
                    rTurn *= Quaternion.Euler(-25f * up - 20f * jerk, -25f * up, -40f * up + 8f * shake);
                }
                else
                {
                    // up to the lips, tipped further as it empties, back down
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, drink)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, drink)));
                    float tip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.75f, drink)) * up;
                    rOff += new Vector3(-0.17f, 0.2f, -0.1f) * up + new Vector3(0f, 0.02f, 0f) * tip;
                    rTurn *= Quaternion.Euler(-25f * up - 25f * tip, -25f * up, -40f * up - 35f * tip);
                }
                if (drink >= 1f) drink = -1f;
            }
            Pose(rightArm, rightRest, rightRestRot, rOff, rTurn);
            // brewing: the right hand's anchor (tongs, herbs, twig) is pulled onto its target over the cup
            if (brewRightAnchor != null && brewReachW > 0f && bw > 0f)
                rightArm.position += (brewReach - brewRightAnchor.position) * brewReachW * bw;

            // Left arm: lowered when the right hand holds something, otherwise relaxed; mirrors the bob.
            Vector3 lOff = new Vector3(leftSway.x, leftSway.y, 0f) * 0.8f + new Vector3(-bob.x, bob.y, 0f) * 0.9f + shiver + Vector3.up * breathe * 0.004f;
            lOff += (new Vector3(0f, -0.03f, 0f) * (1f - holdBlend) + new Vector3(0f, -0.1f, 0f) * aim) * (1f - workBlend) + leftWorkOffset;
            Quaternion lTurn = Quaternion.Euler(-leftSway.y * swayDegrees * 16f + breathe * 0.6f, leftSway.x * swayDegrees * 16f, -bobRoll - leftSway.x * swayDegrees * 8f);
            lTurn *= leftWorkTurn;
            lOff += (WorkLeft + BrewBase + brewLeftExtra) * bw;
            lTurn *= Quaternion.Euler((WorkLeftEuler + brewLeftEuler) * bw);
            Pose(leftArm, leftRest, leftRestRot, lOff, lTurn);
            PoseBow(dt, carried);
        }

        [Header("Bow (#68): camera space, for a bow in the right hand; the arms are then mirrored, so the left one holds it")]
        [SerializeField] private Vector3 bowCarry = new Vector3(0.24f, -0.2f, 0.55f);
        [SerializeField] private Vector3 bowCarryEuler = new Vector3(12f, 25f, -15f);
        [SerializeField] private Vector3 bowAim = new Vector3(0.07f, -0.13f, 0.62f);
        [SerializeField] private Vector3 bowAimEuler = new Vector3(0f, 0f, 5f);
        [Tooltip("Turn of the arm that pulls the string.")]
        [SerializeField] private Vector3 bowPullEuler = new Vector3(-6f, 35f, -40f);
        [Tooltip("The hollow of that hand's fingers, on the arm.")]
        [SerializeField] private Vector3 pullHand = new Vector3(0f, -0.034f, 0.084f);
        [Tooltip("Share of the real draw that is shown: at full draw the hand is beside the cheek, out of sight.")]
        [SerializeField, Range(0f, 1f)] private float bowPullShown = 0.5f;
        [Tooltip("Where the arrow lies on the bow: beside the handle and above the fist (m), and its nock to its middle.")]
        [SerializeField] private Vector3 arrowRest = new Vector3(0.03f, 0.07f, 0.33f);
        private Transform bow, bowArrow;
        private ItemDefinition bowItem;
        private SkinnedMeshRenderer bowMesh;
        private float bowDraw, bowPull, bowRaise, bowGrab;
        private Vector2 bowWander;

        /// <summary>Each frame: the bow in the hand (null = none), the arrow on its string, the draw (0..1) and how far off (degrees) the aim is.</summary>
        public void SetBow(Transform model, ItemDefinition item, Transform arrow, float draw01, Vector2 wander)
        {
            if (model != bow) { bow = model; bowMesh = model != null ? model.GetComponentInChildren<SkinnedMeshRenderer>() : null; bowPull = bowRaise = bowGrab = 0f; }
            bowItem = item; bowArrow = arrow; bowDraw = draw01; bowWander = wander;
        }

        private void PoseBow(float dt, Vector3 carried)
        {
            transform.localScale = new Vector3(bow != null ? -1f : 1f, 1f, 1f);
            if (bow == null) return;
            bool drawing = bowArrow != null;
            bowRaise = Mathf.MoveTowards(bowRaise, drawing ? 1f : 0f, dt * (drawing ? 5f : 2f));
            bowGrab = Mathf.MoveTowards(bowGrab, drawing ? 1f : 0f, dt * (drawing ? 8f : 4f));
            bowPull = Mathf.MoveTowards(bowPull, bowDraw * bowPullShown, dt * (drawing ? 6f : 25f)); // the string snaps back
            float up = Mathf.SmoothStep(0f, 1f, bowRaise), free = 1f - Mathf.SmoothStep(0f, 1f, workBlend);

            var wander = Quaternion.Euler(-bowWander.y, -bowWander.x, 0f); // mirrored: left is right
            var at = wander * Vector3.Lerp(bowCarry, bowAim, up) + carried * (1f - 0.6f * up);
            // the model's +Z is its upper limb; its string has to face the archer
            bool stringPlus = bowItem.stringRest.x > 0f;
            var toModel = Quaternion.LookRotation(Vector3.up, stringPlus ? Vector3.left : Vector3.right);
            var turn = wander * Quaternion.Slerp(Quaternion.Euler(bowCarryEuler), Quaternion.Euler(bowAimEuler), up) * toModel;

            var anchor = bow.parent;
            var inArm = anchor.localRotation * bow.localRotation;
            var arm = turn * Quaternion.Inverse(inArm);
            rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, arm, free);
            rightArm.localPosition = Vector3.Lerp(rightArm.localPosition, at - arm * (anchor.localPosition + anchor.localRotation * bow.localPosition), free);

            if (bowMesh != null) bowMesh.SetBlendShapeWeight(0, bowPull * 100f);
            var nock = Vector3.Lerp(bowItem.stringRest, bowItem.stringDrawn, bowPull);
            if (bowArrow != null)
            {
                var side = Quaternion.Inverse(toModel) * Vector3.right;
                var line = (side * arrowRest.x + Vector3.forward * arrowRest.y - nock).normalized;
                bowArrow.SetLocalPositionAndRotation(nock + line * arrowRest.z, Quaternion.LookRotation(line));
            }
            float grab = Mathf.SmoothStep(0f, 1f, bowGrab) * free;
            var pull = wander * Quaternion.Euler(bowPullEuler);
            leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, pull, grab);
            leftArm.localPosition = Vector3.Lerp(leftArm.localPosition, at + turn * nock - pull * pullHand, grab);
        }

        /// <summary>Rest pose, then turned about the elbow and moved by offset (camera space).</summary>
        private void Pose(Transform arm, Vector3 rest, Quaternion restRot, Vector3 offset, Quaternion turn)
        {
            Quaternion rot = turn * restRot;
            arm.localRotation = rot;
            arm.localPosition = rest + offset + restRot * elbow - rot * elbow;
        }

        /// <summary>
        /// While preparing an item both hands come together over the work and move the way the recipe's work needs
        /// (knapping blows, carving strokes, twisting, winding, weaving), one stroke per beat; blows throw debris.
        /// </summary>
        private void ApplyWork(float dt, ref Vector3 rPos, ref Quaternion rRot)
        {
            bool working = crafting != null && crafting.IsCrafting && crafting.Beats > 0f;
            workBlend = Mathf.MoveTowards(workBlend, working ? 1f : 0f, dt * 3f);
            leftWorkOffset = Vector3.zero; leftWorkTurn = Quaternion.identity;
            if (workBlend <= 0f) { lastBeat = -1; return; }
            var motion = working ? crafting.Current.motion : lastMotion;
            lastMotion = motion;
            var shape = workShapes[0];
            foreach (var s in workShapes) if (s.motion == motion) { shape = s; break; }

            float w = Mathf.SmoothStep(0f, 1f, workBlend);
            float beatPos = working ? crafting.Progress01 * crafting.Beats : 0f;
            float phase = beatPos - Mathf.Floor(beatPos);
            float stroke = shape.blow ? Blow(phase, 0.3f, workHitMoment, 0.5f) : Mathf.Sin(phase * Mathf.PI * 2f);
            float loop = shape.blow ? 0f : Mathf.Cos(phase * Mathf.PI * 2f);
            stroke *= w; loop *= w;
            rPos += shape.rightPose * w + shape.rightStroke * stroke + shape.rightCircle * loop;
            rRot *= Quaternion.Euler(shape.rightPoseEuler * w + shape.rightStrokeEuler * stroke);
            leftWorkOffset = shape.leftPose * w + shape.leftStroke * stroke;
            leftWorkTurn = Quaternion.Euler(shape.leftPoseEuler * w + shape.leftStrokeEuler * stroke);

            if (!working) return;
            // debris flies when the blow lands (or at each stroke of smooth work)
            int beat = Mathf.FloorToInt(beatPos + 1f - (shape.blow ? workHitMoment : 0f));
            if (beat == lastBeat) return;
            bool first = lastBeat < 0;
            lastBeat = beat;
            if (first || shape.debris == WorkDebris.None) return;
            var at = craftVisual != null ? craftVisual.WorkPoint.position : rightArm.position;
            if (shape.debris == WorkDebris.Chips) chips.Puff(at, -transform.forward, 0.3f);
            else dust.Puff(at);
        }
        private WorkMotion lastMotion;
    }
}

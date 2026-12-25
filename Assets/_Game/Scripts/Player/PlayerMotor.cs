using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// First-person movement on a CharacterController: walk, sprint (stamina), crouch/sneak, jump,
    /// water slowdown and swimming, slopes, bag weight slowdown, fall damage, and the noise animals hear.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private PlayerSettings settings;
        [SerializeField] private Transform cameraRoot;

        private CharacterController cc;
        private PlayerContext ctx;
        private Vector3 velocity;
        private Vector3 windPush; // smoothed so a gust eases in and out
        private float currentHeight;
        private bool wasGrounded = true;
        private float fallStartY;
        private float lastNoiseTime;
        private float lastStepPhase;
        private float slopeMultiplier = 1f;
        private int groundMask;
        private int headroomMask;

        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsGrounded => cc != null && cc.isGrounded;
        public bool InWater { get; private set; }
        public bool IsSwimming { get; private set; }
        public float WaterDepth { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public float StepPhase { get; private set; }
        public float EyeHeight => currentHeight - settings.eyeFromTop;
        public PlayerSettings Settings => settings;
        /// <summary>Fired with the landing speed (m/s).</summary>
        public event System.Action<float> Landed;
        public event System.Action Stepped;
        /// <summary>Walking on snow (checked at each step).</summary>
        public bool OnSnow { get; private set; }
        public event System.Action Jumped;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            ctx = GetComponent<PlayerContext>();
            groundMask = ~LayerMask.GetMask("Player", "FirstPerson", "Water", "Animal");
            headroomMask = ~LayerMask.GetMask("Player", "Water");
            currentHeight = settings.standHeight;
            ApplyHeight();
        }

        /// <summary>Steps taken for you while your hands are busy (a trade): world direction, length = share of the walking speed.</summary>
        public Vector3 Guided { get; set; }

        private bool throughIce;

        public void Teleport(Vector3 pos)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            velocity = Vector3.zero;
            fallStartY = pos.y;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool blocked = ctx.InputBlocked || ctx.Vitals.IsDead;
            Vector2 move = blocked || ctx.Vitals.Seated ? Vector2.zero : ctx.Controls.Move.ReadValue<Vector2>();
            if (Guided != Vector3.zero) move = new Vector2(Vector3.Dot(transform.right, Guided), Vector3.Dot(transform.forward, Guided));
            bool wantSprint = !blocked && ctx.Controls.Sprint.IsPressed();
            bool wantCrouch = !blocked && ctx.Controls.Crouch.IsPressed();

            // Water
            // A hole in the ice lets you fall in; under the ice anywhere else (it froze, or you swam out of the hole) you climb out on top.
            bool inHole = RiverWater.Frozen && IceHoles.InHole(transform.position);
            if (inHole != throughIce)
            {
                throughIce = inHole;
                foreach (var ice in IceSheet.All) if (ice != null) Physics.IgnoreCollision(cc, ice, inHole);
            }
            if (RiverWater.FrozenAt(transform.position) && RiverWater.BedDepthAt(transform.position) > 0.05f)
                Teleport(new Vector3(transform.position.x, RiverWater.Level + 0.1f, transform.position.z));
            WaterDepth = RiverWater.DepthAt(transform.position);
            InWater = WaterDepth > 0.15f;

            // Crouch (can't stand up under something)
            if (!wantCrouch && IsCrouching)
            {
                float up = settings.standHeight - currentHeight;
                if (Physics.SphereCast(transform.position + Vector3.up * (currentHeight - cc.radius), cc.radius * 0.9f,
                        Vector3.up, out _, up + 0.05f, headroomMask, QueryTriggerInteraction.Ignore))
                    wantCrouch = true;
            }
            IsCrouching = wantCrouch;
            float targetHeight = IsCrouching ? settings.crouchHeight : settings.standHeight;
            currentHeight = Mathf.MoveTowards(currentHeight, targetHeight, dt * 4f);
            ApplyHeight();

            // Speed
            bool moving = move.sqrMagnitude > 0.01f;
            IsSprinting = wantSprint && moving && move.y > 0.1f && !IsCrouching && ctx.Vitals.Model.CanSprint
                          && !ctx.Vitals.BrokenLeg;
            float speed = IsCrouching ? settings.crouchSpeed : IsSprinting ? settings.sprintSpeed : settings.walkSpeed;
            speed *= Mathf.Lerp(1f, settings.fullLoadSpeedMultiplier, ctx.Bag.Inventory.Load01);
            if (IsSprinting) speed *= ctx.Skills.Model.SprintFactor;
            if (IsSwimming) speed *= ctx.Skills.Model.SwimFactor;
            if (InWater) speed *= Mathf.Lerp(1f, settings.waterSpeedMultiplier, Mathf.Clamp01(WaterDepth / 0.8f));
            if (ctx.Vitals.IsLimping) speed *= settings.limpSpeedMultiplier;
            speed *= ctx.Vitals.MovementMultiplier;
            speed *= LastEmber.Core.GameSession.Human.speedMultiplier;
            // deep snow: a strong build pushes through it more easily
            if (OnSnow && !InWater) speed *= LastEmber.Core.Weather.WadeMultiplier(1f / Mathf.Max(0.5f, LastEmber.Core.GameSession.Human.carryMultiplier));

            // Slopes: walking uphill, or fast down a steep slope, is slower (smoothed so it does not jump).
            Vector3 wish = (transform.right * move.x + transform.forward * move.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            float slopeTarget = cc.isGrounded && wish.sqrMagnitude > 0.01f
                ? settings.SlopeSpeedMultiplier(GradeAlong(wish)) : 1f;
            slopeMultiplier = Mathf.MoveTowards(slopeMultiplier, slopeTarget, dt * settings.slopeSmoothing);
            speed *= slopeMultiplier;

            // wind: a roof or the water keeps it off; a strong build stands firmer in it (#125)
            bool inWind = !ctx.Vitals.Sheltered && !ctx.Vitals.IsDead && !ctx.Vitals.Seated && !ctx.Sleep.Asleep && !(InWater && WaterDepth > settings.swimDepth);
            float windBody = 1f / Mathf.Max(0.5f, LastEmber.Core.GameSession.Human.carryMultiplier);
            if (inWind) speed *= settings.WindSpeedMultiplier(Vector3.Dot(wish.normalized, WindSystem.Direction), WindSystem.Strength, windBody);
            Vector3 windTarget = inWind ? WindSystem.Direction * settings.WindPush(WindSystem.Strength, windBody) : Vector3.zero;
            windPush = Vector3.Lerp(windPush, windTarget, 1f - Mathf.Exp(-settings.windPushSmoothing * dt));
            Vector3 push = windPush;

            // the river current carries anyone in it; swimming upstream costs breath, and with none left it is slow (#154)
            Vector3 flow = InWater ? RiverWater.FlowAt(transform.position) : Vector3.zero;
            if (flow.sqrMagnitude > 0.0001f)
            {
                bool swimming = WaterDepth > settings.swimDepth;
                push += settings.CurrentPush(flow, WaterDepth, swimming, windBody, ctx.Skills.Model.Level01(Skill.Swimming));
                float against = swimming ? Mathf.Max(0f, -Vector3.Dot(wish, flow)) : 0f;
                if (against > 0.01f && !ctx.Vitals.Model.TrySpendStamina(settings.currentStaminaPerSecond * against * dt))
                    speed *= settings.currentTiredSpeed;
            }

            Vector3 targetVel = wish * speed;
            Vector3 horiz = new Vector3(velocity.x, 0f, velocity.z);
            float accel = cc.isGrounded ? settings.acceleration : settings.acceleration * settings.airControl;
            horiz = Vector3.MoveTowards(horiz, targetVel, accel * speed * dt + accel * dt);

            // Swimming (deep water): Jump rises, Crouch dives, and with no key held the head drifts to the surface.
            IsSwimming = InWater && WaterDepth > settings.swimDepth;
            if (IsSwimming)
            {
                float eyeY = transform.position.y + EyeHeight;
                float drift = Mathf.Clamp((RiverWater.Level + settings.swimHeadClearance - eyeY) * settings.swimSurfacePull,
                    -settings.swimFloatSpeed, settings.swimFloatSpeed);
                float targetY = !blocked && ctx.Controls.Jump.IsPressed() ? settings.swimRiseSpeed
                    : IsCrouching ? -settings.swimSinkSpeed : drift;
                velocity.y = Mathf.MoveTowards(velocity.y, targetY, settings.swimAcceleration * dt);
            }
            else
            {
                // Gravity / jump
                if (cc.isGrounded)
                {
                    if (velocity.y < 0f) velocity.y = -2f;
                    if (!blocked && ctx.Controls.Jump.WasPressedThisFrame() && !IsCrouching && !ctx.Vitals.BrokenLeg)
                    {
                        if (ctx.Vitals.Model.TrySpendStamina(ctx.Vitals.Settings.jumpStaminaCost))
                        {
                            velocity.y = Mathf.Sqrt(settings.jumpHeight * -2f * settings.gravity);
                            Jumped?.Invoke();
                        }
                    }
                }
                velocity.y += settings.gravity * dt;
            }
            velocity.x = horiz.x; velocity.z = horiz.z;

            float yBefore = transform.position.y;
            cc.Move((velocity + push) * dt);

            // being blown along is not walking: no steps or footstep noise from the push alone
            Vector3 own = cc.velocity - push;
            HorizontalSpeed = Mathf.Min(new Vector2(own.x, own.z).magnitude, horiz.magnitude);

            // Landing & falls
            if (!cc.isGrounded && wasGrounded) fallStartY = yBefore;
            if (!cc.isGrounded) fallStartY = Mathf.Max(fallStartY, transform.position.y);
            if (cc.isGrounded && !wasGrounded)
            {
                float fallHeight = fallStartY - transform.position.y;
                float landSpeed = Mathf.Sqrt(Mathf.Max(0f, 2f * -settings.gravity * fallHeight));
                Landed?.Invoke(landSpeed);
                ctx.Vitals.OnLanded(landSpeed, fallHeight, InWater);
                if (fallHeight > 0.6f) EmitNoise(settings.noiseJumpLand);
            }
            wasGrounded = cc.isGrounded;

            // Footstep phase (drives head bob and footstep sounds)
            if (cc.isGrounded && HorizontalSpeed > 0.3f)
            {
                float freq = IsSprinting ? settings.bobFrequencySprint : settings.bobFrequencyWalk;
                if (IsCrouching) freq *= 0.7f;
                StepPhase += dt * freq * Mathf.Clamp(HorizontalSpeed / settings.walkSpeed, 0.5f, 1.6f);
                float stepIdx = Mathf.Floor(StepPhase * 2f);
                if (stepIdx != lastStepPhase)
                {
                    lastStepPhase = stepIdx;
                    OnSnow = LastEmber.Core.Weather.SnowDepth > 0f && LastEmber.World.TerrainSurface.SnowUnder(transform.position, groundMask);
                    Stepped?.Invoke();
                    float noise = IsCrouching ? settings.noiseCrouch : IsSprinting ? settings.noiseSprint : settings.noiseWalk;
                    if (InWater) noise *= 1.4f;
                    EmitNoise(noise);
                }
            }
        }

        /// <summary>Rise over run of the ground in the walking direction (+ uphill, - downhill). 0 on flat ground.</summary>
        private float GradeAlong(Vector3 dir)
        {
            if (!Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 0.8f,
                    groundMask, QueryTriggerInteraction.Ignore))
                return 0f;
            Vector3 along = Vector3.ProjectOnPlane(dir, hit.normal);
            float run = new Vector2(along.x, along.z).magnitude;
            return run > 0.001f ? along.y / run : 0f;
        }

        private void EmitNoise(float radius)
        {
            if (Time.time - lastNoiseTime < 0.2f) return;
            lastNoiseTime = Time.time;
            GameEvents.Noise(transform.position, radius);
        }

        private void ApplyHeight()
        {
            cc.height = currentHeight;
            cc.center = new Vector3(0f, currentHeight * 0.5f, 0f);
            if (cameraRoot != null)
                cameraRoot.localPosition = new Vector3(0f, currentHeight - settings.eyeFromTop, 0f);
        }
    }
}

using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// First-person movement on a CharacterController: walk, sprint (stamina), crouch/sneak, jump,
    /// water slowdown, bag weight slowdown, fall damage, and the noise animals hear.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private PlayerSettings settings;
        [SerializeField] private Transform cameraRoot;

        private CharacterController cc;
        private PlayerContext ctx;
        private Vector3 velocity;
        private float currentHeight;
        private bool wasGrounded = true;
        private float fallStartY;
        private float lastNoiseTime;
        private float lastStepPhase;

        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsGrounded => cc != null && cc.isGrounded;
        public bool InWater { get; private set; }
        public float WaterDepth { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public float StepPhase { get; private set; }
        public float EyeHeight => currentHeight - settings.eyeFromTop;
        public PlayerSettings Settings => settings;
        /// <summary>Fired with the landing speed (m/s).</summary>
        public event System.Action<float> Landed;
        public event System.Action Stepped;
        public event System.Action Jumped;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            ctx = GetComponent<PlayerContext>();
            currentHeight = settings.standHeight;
            ApplyHeight();
        }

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
            Vector2 move = blocked ? Vector2.zero : ctx.Controls.Move.ReadValue<Vector2>();
            bool wantSprint = !blocked && ctx.Controls.Sprint.IsPressed();
            bool wantCrouch = !blocked && ctx.Controls.Crouch.IsPressed();

            // Water
            WaterDepth = RiverWater.DepthAt(transform.position);
            InWater = WaterDepth > 0.15f;

            // Crouch (can't stand up under something)
            if (!wantCrouch && IsCrouching)
            {
                float up = settings.standHeight - currentHeight;
                if (Physics.SphereCast(transform.position + Vector3.up * (currentHeight - cc.radius), cc.radius * 0.9f,
                        Vector3.up, out _, up + 0.05f, ~LayerMask.GetMask("Player", "Water"), QueryTriggerInteraction.Ignore))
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
            if (InWater) speed *= Mathf.Lerp(1f, settings.waterSpeedMultiplier, Mathf.Clamp01(WaterDepth / 0.8f));
            if (ctx.Vitals.IsLimping) speed *= settings.limpSpeedMultiplier;
            speed *= ctx.Vitals.MovementMultiplier;

            Vector3 wish = (transform.right * move.x + transform.forward * move.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            Vector3 targetVel = wish * speed;
            Vector3 horiz = new Vector3(velocity.x, 0f, velocity.z);
            float accel = cc.isGrounded ? settings.acceleration : settings.acceleration * settings.airControl;
            horiz = Vector3.MoveTowards(horiz, targetVel, accel * speed * dt + accel * dt);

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
            float g = settings.gravity;
            if (InWater && WaterDepth > 0.9f) g *= 0.3f; // floats a bit in deep water
            velocity.y += g * dt;
            velocity.x = horiz.x; velocity.z = horiz.z;

            float yBefore = transform.position.y;
            cc.Move(velocity * dt);

            HorizontalSpeed = new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude;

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
                    Stepped?.Invoke();
                    float noise = IsCrouching ? settings.noiseCrouch : IsSprinting ? settings.noiseSprint : settings.noiseWalk;
                    if (InWater) noise *= 1.4f;
                    EmitNoise(noise);
                }
            }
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

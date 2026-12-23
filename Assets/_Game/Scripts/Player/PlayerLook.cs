using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>Mouse look: yaw on the body, pitch on the camera root. Also head bob, landing dip and shake.</summary>
    public class PlayerLook : MonoBehaviour
    {
        [SerializeField] private PlayerSettings settings;
        [SerializeField] private Transform pitchRoot;   // camera root (moves with crouch)
        [SerializeField] private Transform bobRoot;     // child of pitchRoot holding the camera

        public static float SensitivityScale = 1f;

        /// <summary>Finger drags since the last frame, in mouse counts.</summary>
        public static Vector2 Drag;

        /// <summary>When on, moving the mouse up looks down.</summary>
        public static bool InvertY;

        private PlayerContext ctx;
        private float pitch;
        private float landDip, landDipVel;
        private float shake;
        private float shiverAmount;
        private Vector3 bobOffset;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            SensitivityScale = PlayerPrefs.GetFloat("le.sensitivity", 1f);
            InvertY = PlayerPrefs.GetInt("le.invertY", 0) == 1;
        }

        /// <summary>Looking up (negative) or down, in degrees.</summary>
        public float Pitch
        {
            get => pitch;
            set => pitch = Mathf.Clamp(value, -settings.maxPitch, settings.maxPitch);
        }

        private void Start()
        {
            ctx.Motor.Landed += OnLanded;
        }

        private void OnLanded(float speed)
        {
            landDip -= Mathf.Min(0.18f, speed * settings.landDipPerSpeed);
        }

        /// <summary>Camera shake (e.g. a heavy hit). Amount ~0.05-0.3.</summary>
        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        /// <summary>A short drop of the view that springs back: the weight of a blow landing (metres).</summary>
        public void Jolt(float metres) => landDip -= metres;

        public void SetShiver(float amount01) => shiverAmount = amount01;

        /// <summary>How far (m) the eyes are lowered, e.g. lying down to sleep.</summary>
        public float EyeDrop { get; set; }

        public void AddRecoil(float degrees) => pitch = Mathf.Clamp(pitch - degrees, -settings.maxPitch, settings.maxPitch);

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!ctx.InputBlocked && !ctx.Vitals.IsDead)
            {
                Vector2 d = ctx.Controls.Look.ReadValue<Vector2>() * settings.mouseSensitivity * SensitivityScale;
                // A stick is a speed, a mouse is a distance: keep the stick the same at any frame rate.
                if (ctx.Controls.Look.activeControl?.device is UnityEngine.InputSystem.Gamepad) d *= Time.deltaTime * 60f;
                d += Drag * (settings.mouseSensitivity * SensitivityScale);
                // Cold hands make aim unsteady.
                transform.Rotate(0f, d.x, 0f, Space.Self);
                float vertical = InvertY ? -d.y : d.y;
                pitch = Mathf.Clamp(pitch - vertical, -settings.maxPitch, settings.maxPitch);
            }

            Drag = Vector2.zero;

            // Bob
            var m = ctx.Motor;
            float amp = m.IsGrounded ? settings.bobAmplitude * Mathf.Clamp01(m.HorizontalSpeed / settings.walkSpeed) : 0f;
            if (m.IsSprinting) amp *= 1.5f;
            if (m.IsCrouching) amp *= 0.6f;
            float ph = m.StepPhase * Mathf.PI * 2f;
            Vector3 targetBob = new Vector3(Mathf.Cos(ph) * amp * 0.6f, Mathf.Abs(Mathf.Sin(ph)) * amp - amp * 0.5f, 0f);
            bobOffset = Vector3.Lerp(bobOffset, targetBob, dt * 12f);

            // Landing dip springs back
            landDip = Mathf.SmoothDamp(landDip, 0f, ref landDipVel, 0.12f);

            // Shake and shiver
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.5f);
            float t = Time.time;
            Vector3 jitter = new Vector3(Mathf.PerlinNoise(t * 25f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 25f) - 0.5f, 0f) * shake;
            float shiver = shiverAmount * settings.coldTremorDegrees;
            Vector3 shiverRot = new Vector3((Mathf.PerlinNoise(t * 18f, 3f) - 0.5f) * shiver, (Mathf.PerlinNoise(7f, t * 18f) - 0.5f) * shiver, 0f);

            pitchRoot.localRotation = Quaternion.Euler(pitch + shiverRot.x + jitter.y * 10f, shiverRot.y + jitter.x * 10f, 0f);
            if (bobRoot != null) bobRoot.localPosition = bobOffset + new Vector3(0f, landDip - EyeDrop, 0f) + jitter * 0.05f;
        }
    }
}

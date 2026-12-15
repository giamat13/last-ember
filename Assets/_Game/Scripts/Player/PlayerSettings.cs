using UnityEngine;

namespace LastEmber.Player
{
    [CreateAssetMenu(menuName = "Last Ember/Player Settings", fileName = "PlayerSettings")]
    public class PlayerSettings : ScriptableObject
    {
        [Header("Movement (m/s)")]
        public float walkSpeed = 3.2f;
        [Tooltip("How far the view trembles at full cold, in degrees (cold hands make aim unsteady).")]
        public float coldTremorDegrees = 1.5f;
        public float sprintSpeed = 6.2f;
        public float crouchSpeed = 1.5f;
        public float waterSpeedMultiplier = 0.55f;
        [Tooltip("Speed multiplier at full bag weight.")]
        public float fullLoadSpeedMultiplier = 0.6f;
        [Tooltip("Speed multiplier when health is low (limp).")]
        public float limpSpeedMultiplier = 0.7f;
        public float acceleration = 12f;
        public float airControl = 0.25f;
        public float jumpHeight = 1.0f;
        public float gravity = -20f;
        public float standHeight = 1.75f;
        public float crouchHeight = 1.1f;
        public float eyeFromTop = 0.12f;

        [Header("Slopes")]
        [Tooltip("Speed lost per unit of grade going uphill (rise over run). 0.45 = about a quarter slower on a 30 degree climb.")]
        public float uphillSlowPerGrade = 0.45f;
        [Tooltip("Speed lost per unit of grade going downhill: the player picks their footing on a steep descent.")]
        public float downhillSlowPerGrade = 0.35f;
        [Tooltip("Slowest speed on any slope, as a fraction of normal speed.")]
        public float minSlopeSpeedMultiplier = 0.35f;
        [Tooltip("How fast the slope slowdown follows the ground (per second).")]
        public float slopeSmoothing = 4f;

        [Header("Wind (#125)")]
        [Tooltip("Wind strength (0..1) below which it does not change walking speed.")]
        public float windCalmStrength = 0.3f;
        [Tooltip("Share of speed lost walking straight into the strongest wind, and gained walking with it.")]
        public float windAgainstSlowdown = 0.35f;
        public float windWithBoost = 0.15f;
        [Tooltip("Wind strength above which it pushes you even while you stand.")]
        public float windPushStrength = 0.9f;
        [Tooltip("Push in the strongest wind (m/s).")]
        public float windPushSpeed = 0.8f;
        [Tooltip("How fast the push rises and falls (per second; 1 = about a second).")]
        public float windPushSmoothing = 1.2f;

        /// <param name="along">Dot of the walking direction and the wind: 1 = wind at your back, -1 = in your face.</param>
        /// <param name="bodyFactor">Below 1 for a strong, heavy build, above 1 for a light one.</param>
        public float WindSpeedMultiplier(float along, float strength, float bodyFactor) =>
            1f + along * Mathf.InverseLerp(windCalmStrength, 1f, strength) * bodyFactor * (along < 0f ? windAgainstSlowdown : windWithBoost);

        /// <summary>Metres per second the wind drags a standing body.</summary>
        public float WindPush(float strength, float bodyFactor) =>
            Mathf.InverseLerp(windPushStrength, 1f, strength) * windPushSpeed * bodyFactor;

        [Header("Swimming (m/s)")]
        [Tooltip("Water this deep at the feet (m) means swimming: about chest deep.")]
        public float swimDepth = 1.1f;
        [Tooltip("Rise speed while Jump is held in deep water.")]
        public float swimRiseSpeed = 1.8f;
        [Tooltip("Sink speed while Crouch is held in deep water (diving).")]
        public float swimSinkSpeed = 1.4f;
        [Tooltip("Largest drift with no key held. The head is pulled to the surface and the body floats there.")]
        public float swimFloatSpeed = 0.3f;
        [Tooltip("How strongly the drift pulls the head to the surface (per second per metre).")]
        public float swimSurfacePull = 1.5f;
        [Tooltip("Height of the eyes above the water when floating (m). Above 0 so the view is not underwater at rest.")]
        public float swimHeadClearance = 0.1f;
        [Tooltip("How fast the vertical speed changes in water (m/s every second).")]
        public float swimAcceleration = 6f;

        [Header("River current (#154)")]
        [Tooltip("Share of the current that carries a swimmer (1 = drifts at the current's full speed).")]
        public float currentCarrySwimming = 0.85f;
        [Tooltip("Share of the current that pushes someone wading waist deep (less in shallower water).")]
        public float currentCarryWading = 0.3f;
        [Tooltip("Water this deep (m) pushes a wader with the full wading share.")]
        public float currentWadeDepth = 0.9f;
        [Tooltip("Share of the drift a fully trained swimmer holds against.")]
        public float currentSkillResist = 0.35f;
        [Tooltip("Stamina per second while swimming straight into a 1 m/s current.")]
        public float currentStaminaPerSecond = 7f;
        [Tooltip("Swimming speed into the current when out of breath (x this).")]
        public float currentTiredSpeed = 0.55f;

        /// <summary>How fast the current carries a body in the water (m/s). A strong build and swimming skill hold better.</summary>
        public Vector3 CurrentPush(Vector3 flow, float depth, bool swimming, float bodyFactor, float swimSkill01)
        {
            float share = swimming ? currentCarrySwimming : currentCarryWading * Mathf.Clamp01(depth / Mathf.Max(0.1f, currentWadeDepth));
            return flow * (share * bodyFactor * (1f - currentSkillResist * swimSkill01));
        }

        [Header("Underwater view")]
        [Tooltip("Colour laid over the whole screen while the head is under water. Alpha is the strength.")]
        public Color underwaterTint = new Color(0.03f, 0.18f, 0.22f, 0.6f);
        public Color underwaterFogColor = new Color(0.04f, 0.2f, 0.24f);
        [Tooltip("Fog density under water. Higher = murkier. 0.2 gives about 5 m of clear view.")]
        public float underwaterFogDensity = 0.2f;
        [Tooltip("Seconds to fade in and out when the head goes under and comes up.")]
        public float underwaterFadeSeconds = 0.35f;
        [Tooltip("Low-pass cutoff (Hz) that muffles all sound while the head is under water.")]
        public float underwaterMuffleCutoff = 700f;

        [Header("Look")]
        public float mouseSensitivity = 0.12f;
        public float maxPitch = 85f;

        [Header("Feel")]
        public float bobFrequencyWalk = 1.9f;
        public float bobFrequencySprint = 2.7f;
        public float bobAmplitude = 0.035f;
        public float landDipPerSpeed = 0.012f;

        [Header("Noise radius (m) heard by animals")]
        public float noiseSprint = 26f;
        public float noiseWalk = 11f;
        public float noiseCrouch = 3.5f;
        public float noiseJumpLand = 15f;

        [Header("Interaction")]
        public float interactDistance = 2.6f;

        [Header("Bag")]
        public int bagSlots = 20;
        public float maxCarryKg = 25f;

        [Header("Breath in the cold (#92)")]
        public Material breathMaterial;
        [Tooltip("Breath shows below this air temperature (°C).")]
        public float breathBelowC = 5f;
        [Tooltip("Seconds between breaths at rest, and when out of breath (stamina empty).")]
        public float breathIntervalRest = 3.6f;
        public float breathIntervalTired = 1.3f;

        [Header("On fire (#186)")]
        public Material burnFlameMaterial;
        [Tooltip("Tiles per side of the flame sheet texture (ProcTextures.FlameTiles).")]
        public int burnFlameTiles = 4;
        public float burnLightIntensity = 2.5f;
        public float burnLightRange = 7f;

        /// <summary>
        /// Speed multiplier on a slope. grade = rise over run along the walking direction
        /// (positive uphill, negative downhill). Flat ground gives 1.
        /// </summary>
        public float SlopeSpeedMultiplier(float grade)
        {
            float m = grade > 0f ? 1f - grade * uphillSlowPerGrade : 1f + grade * downhillSlowPerGrade;
            return Mathf.Clamp(m, minSlopeSpeedMultiplier, 1f);
        }
    }
}

using UnityEngine;

namespace LastEmber.Player
{
    [CreateAssetMenu(menuName = "Last Ember/Player Settings", fileName = "PlayerSettings")]
    public class PlayerSettings : ScriptableObject
    {
        [Header("Movement (m/s)")]
        public float walkSpeed = 3.2f;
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
    }
}

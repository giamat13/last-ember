using UnityEngine;

namespace LastEmber.Survival
{
    [CreateAssetMenu(menuName = "Last Ember/Survival Settings", fileName = "SurvivalSettings")]
    public class SurvivalSettings : ScriptableObject
    {
        [Header("Hunger (per game hour)")]
        public float hungerDrainPerHour = 4f;
        public float hungerHardWorkMultiplier = 2f;
        public float starvationDamagePerHour = 3f;

        [Header("Thirst (per game hour)")]
        public float thirstDrainPerHour = 6f;
        public float thirstHotMultiplier = 1.5f;
        public float hotTemperatureC = 24f;
        public float dehydrationDamagePerHour = 6f;

        [Header("Warmth")]
        [Tooltip("Effective temperature where body warmth neither rises nor falls.")]
        public float comfortTemperatureC = 15f;
        [Tooltip("Warmth lost per game hour per degree below comfort.")]
        public float warmthLossPerDegreeHour = 1.1f;
        [Tooltip("Warmth gained per game hour per degree above comfort.")]
        public float warmthGainPerDegreeHour = 1.6f;
        [Tooltip("Multiplier on body-warmth change while wrapped in a hide; applies to both warming and cooling.")]
        [Range(0f, 1f)] public float hideCoverWarmthRateMultiplier = 0.6f;
        public float maxWarmthChangePerHour = 45f;
        public float hypothermiaDamagePerHour = 5f;
        [Tooltip("Extra cold when wet (multiplier on loss).")]
        public float wetColdMultiplier = 1.6f;

        [Header("Wetness (0-100)")]
        public float wetnessGainInWaterPerSecond = 40f;
        public float wetnessDryPerHour = 20f;
        public float wetnessDryNearFirePerHour = 120f;

        [Header("Health")]
        public float restHealPerHour = 2f;
        [Tooltip("Vitals must all be above this to heal by resting.")]
        public float restHealThreshold = 50f;
        public float lowThreshold = 25f;

        [Header("Dehydration vision")]
        [Tooltip("Distance from the camera where dehydration blur starts (m).")]
        public float dehydrationBlurStartDistance = 0.5f;
        [Tooltip("Distance from the camera where dehydration blur reaches its maximum radius (m).")]
        public float dehydrationBlurEndDistance = 12f;
        [Tooltip("Maximum Gaussian blur radius when thirst is empty. 0 disables the effect.")]
        [Range(0f, 1f)] public float dehydrationBlurMaxRadius = 0.8f;

        [Header("Stamina (per real second)")]
        public float sprintStaminaPerSecond = 6.7f; // about 15 s of sprint
        public float jumpStaminaCost = 9f;
        public float attackStaminaCost = 8f;
        public float staminaRegenPerSecond = 18f;
        public float staminaRegenDelay = 1f;
        [Tooltip("Regen multiplier when hunger is below the low threshold.")]
        public float hungryRegenMultiplier = 0.4f;

        [Header("Food poisoning")]
        public float poisonDurationHours = 2f;
        public float poisonHealthDamageTotal = 15f;
        public float poisonThirstDrainPerHour = 18f;
        public float poisonVomitIntervalHours = 0.5f;

        [Header("Water")]
        public float riverWaterThirst = 25f;
        [Tooltip("Seconds to hold E for one drink. Holding on keeps drinking.")]
        public float drinkHoldSeconds = 1.2f;
        [Range(0, 1)] public float riverWaterSicknessChance = 0.04f;

        [Header("Drowning (real seconds)")]
        public float breathSeconds = 30f;
        public float breathRecoveryPerSecond = 3f;
        public float drowningDamagePerSecond = 5f;

        [Header("Falls")]
        public float safeFallSpeed = 9f;
        public float fallDamagePerSpeed = 7f;

        [Header("Fire")]
        [Tooltip("Standing closer than this (m, on the ground) to a lit fire burns the player.")]
        public float fireBurnRadius = 0.9f;
        [Tooltip("Health lost per real second while standing in the fire.")]
        public float fireBurnDamagePerSecond = 6f;
        [Tooltip("Minimum seconds between 'the fire burns you' warnings.")]
        public float fireMessageCooldown = 2f;
        [Tooltip("Seconds the player keeps burning after stepping into a fire, unless they get into water.")]
        public float onFireSeconds = 6f;
        [Tooltip("Health lost per second while burning away from the fire.")]
        public float onFireDamagePerSecond = 4f;
        [Tooltip("Water this deep (m) puts the fire out.")]
        public float douseDepth = 0.15f;
    }
}

using UnityEngine;

namespace LastEmber.Survival
{
    [CreateAssetMenu(menuName = "Last Ember/Survival Settings", fileName = "SurvivalSettings")]
    public class SurvivalSettings : ScriptableObject
    {
        [Tooltip("How many beds you remember: if the newest is taken apart you wake at the one before.")]
        [Min(1)] public int rememberedBeds = 8;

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
        [Tooltip("Share of the hide's insulation left when soaked through.")]
        [Range(0f, 1f)] public float wetInsulationShare = 0.5f;

        [Header("Wetness (0-100)")]
        public float wetnessGainInWaterPerSecond = 40f;
        public float wetnessGainInRainPerHour = 60f;
        public float wetnessDryPerHour = 20f;
        public float wetnessDryInSunPerHour = 45f;
        public float wetnessDryNearFirePerHour = 120f;

        [Header("Health")]
        public float restHealPerHour = 2f;
        [Tooltip("Vitals must all be above this to heal by resting.")]
        public float restHealThreshold = 50f;
        [Tooltip("Resting heal is this much faster by a fire, and when sitting.")]
        public float fireHealMultiplier = 1.5f;
        public float seatedHealMultiplier = 1.5f;
        [Tooltip("Health a meal gives back per point of hunger it fills (food that harms gives none).")]
        public float foodHealPerHunger = 0.2f;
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

        [Header("Vision mushroom (fly agaric)")]
        [Tooltip("How long a vision lasts (game hours).")]
        public float visionHours = 1.5f;
        [Tooltip("Share of the vision spent coming up, and spent fading out.")]
        [Range(0f, 1f)] public float visionRiseShare = 0.2f;
        [Range(0f, 1f)] public float visionFadeShare = 0.4f;
        [Tooltip("Chance to faint at the height of the vision, times the body's damage-taken multiplier.")]
        [Range(0f, 1f)] public float visionFaintChance = 0.25f;
        [Tooltip("Health lost falling down in a faint.")]
        public float visionFaintDamage = 6f;
        [Tooltip("Chance to keep a new idea when the vision ends, plus the Creativity bonus at full skill.")]
        [Range(0f, 1f)] public float visionIdeaChance = 0.45f;
        [Range(0f, 1f)] public float visionIdeaCreativityBonus = 0.3f;
        [Tooltip("At full strength: lens warp, colour fringe, hue swing (degrees), extra saturation, field-of-view breathing (degrees).")]
        public float visionLensWarp = 0.35f;
        public float visionChroma = 0.8f;
        public float visionHueSwing = 70f;
        public float visionSaturation = 45f;
        public float visionFovBreath = 5f;
        [Tooltip("Volume of the humming in your ears at full strength.")]
        [Range(0f, 1f)] public float visionHumVolume = 0.35f;

        [Header("Food poisoning")]
        public float poisonDurationHours = 2f;
        public float poisonHealthDamageTotal = 15f;
        public float poisonThirstDrainPerHour = 18f;
        public float poisonVomitIntervalHours = 0.5f;

        [Header("Stony ground")]
        [Tooltip("Chance that a stone taken from stony ground comes with a flint too.")]
        [Range(0, 1)] public float stonyFlintChance = 0.15f;

        [Header("Digging for roots (#106)")]
        [Range(0, 1)] public float rootDigChance = 0.25f;
        [Range(0, 1)] public float rootMountainFactor = 0.3f;
        [Range(0, 1)] public float rootTundraFactor = 0.6f;
        [Range(0, 1)] public float rootWinterFactor = 0.1f;

        [Header("Water")]
        public float riverWaterThirst = 25f;
        [Tooltip("Seconds to hold E for one drink. Holding on keeps drinking.")]
        public float drinkHoldSeconds = 1.2f;
        [Tooltip("Flowing river and hot spring.")]
        [Range(0, 1)] public float riverWaterSicknessChance = 0.03f;
        [Range(0, 1)] public float lakeWaterSicknessChance = 0.12f;
        [Range(0, 1)] public float bogWaterSicknessChance = 0.3f;
        [Tooltip("How long a sickness from bog water lasts, times a normal food poisoning.")]
        public float bogSicknessStrength = 2f;
        [Tooltip("Part of the water risk that full Perception takes away (you know where to dip).")]
        [Range(0, 1)] public float waterPerceptionBonus = 0.5f;

        /// <summary>Chance one drink of unboiled water makes this body sick.</summary>
        public float WaterSicknessChance(LastEmber.Core.WaterSource source, float healMultiplier, float perception01)
        {
            float chance = source == LastEmber.Core.WaterSource.Bog ? bogWaterSicknessChance
                : source == LastEmber.Core.WaterSource.Lake ? lakeWaterSicknessChance : riverWaterSicknessChance;
            return Mathf.Clamp01(chance / Mathf.Max(0.01f, healMultiplier) * (1f - waterPerceptionBonus * perception01));
        }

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

        [Header("Tiredness (rest 0-100, 100 = rested)")]
        [Tooltip("Rest lost per game hour awake.")]
        public float restDrainPerHour = 4f;
        [Tooltip("Rest gained per game hour asleep (8 hours fill an empty bar).")]
        public float sleepRestPerHour = 12.5f;
        [Tooltip("Hard work (sprinting, chopping) tires this much faster.")]
        public float restHardWorkMultiplier = 1.5f;
        [Tooltip("Below the low threshold, stamina comes back this much slower.")]
        public float tiredStaminaRegenMultiplier = 0.6f;
        [Tooltip("How blurry the eyes get at rest 0 (same blur as thirst).")]
        public float tiredBlurMax = 0.6f;

        [Header("Sleep")]
        [Tooltip("Hunger and thirst go down this much slower while asleep.")]
        public float sleepNeedsMultiplier = 0.5f;
        [Tooltip("Resting heal is this much faster while asleep.")]
        public float sleepHealMultiplier = 2.5f;
        [Tooltip("Game hours of sleep when lying down in the day (at night: until sunrise).")]
        public float daySleepHours = 8f;
        [Tooltip("Shortest sleep, in game hours, before the night alone can wake you.")]
        public float minSleepHours = 1f;
        [Tooltip("Game hours you stay up after waking with no rest left, before you drop again.")]
        public float passOutGraceHours = 0.5f;
        [Tooltip("Time runs this many times faster while asleep (the world goes on, as a time-lapse).")]
        public float sleepTimeScale = 40f;
        [Tooltip("Physics steps are made this many times longer while asleep, so the fast time stays light.")]
        public float sleepPhysicsStepScale = 10f;
        [Tooltip("Chance per game hour of waking for no reason in the night.")]
        public float randomWakeChancePerHour = 0.03f;
        [Tooltip("Chance per game hour of waking while hungry, thirsty or cold (below the low threshold).")]
        public float needWakeChancePerHour = 0.6f;
        [Tooltip("A hunting predator wakes you only this close (m); wolves pacing further off (across the river) do not. A bite always wakes.")]
        public float dangerWakeDistance = 6f;
        [Tooltip("At the top Perception level, danger is heard this much further away (0.6 = 60% further).")]
        public float dangerWakePerceptionBonus = 0.6f;
        [Tooltip("Sleep quality on the bare ground (a bed is 1). Lower quality: less rest, fewer ideas.")]
        public float groundSleepQuality = 0.5f;
        [Tooltip("A little luck: each night's sleep is a random share between this and 1 of what the conditions allow.")]
        public float minSleepDepth = 0.85f;
        [Tooltip("Sleep depth when freezing (warmth 0); full depth from twice the low threshold up.")]
        public float coldSleepFactor = 0.35f;
        [Tooltip("Sleep depth when starving or parched (0); full depth above the low threshold.")]
        public float needSleepFactor = 0.7f;
        [Tooltip("Sleep depth when soaked through (wetness 100).")]
        public float wetSleepFactor = 0.6f;
        [Tooltip("Sleep depth near death; full depth from twice the low threshold of health up.")]
        public float painSleepFactor = 0.5f;
        [Tooltip("Sleep depth out in the open with no fire or shelter: you half listen for animals all night.")]
        public float exposedSleepFactor = 0.8f;
        [Tooltip("At top Perception you sleep this much lighter out in the open (sharp ears, light sleep).")]
        public float perceptionLightSleep = 0.5f;
        [Tooltip("Waking with less rest than this says you slept badly.")]
        public float poorSleepBelow = 80f;
        [Tooltip("Lying down: how far the eyes drop (m) and how far up they look (degrees).")]
        public float lyingEyeDrop = 1.25f;
        public float lyingPitch = -50f;
        [Tooltip("Sitting on a seat (#187): how far the eyes drop (m), and rest drain while seated (x).")]
        public float seatedEyeDrop = 0.85f;
        public float seatedRestDrainFactor = 0.4f;

        [Header("Wounds and infection (#113)")]
        [Tooltip("A predator hit of at least this much (after toughness) leaves an open wound.")]
        public float woundMinDamage = 5f;
        [Tooltip("Game hours an untreated wound takes to get infected (longer for a tough body).")]
        public float woundInfectionDelayHours = 24f;
        [Tooltip("Game hours an untreated infection lasts (shorter for a tough body).")]
        public float infectionHours = 72f;
        [Tooltip("Fever: warmth gained and lost per hour at the peak of a swing, and hours per full swing.")]
        public float feverWarmthPerHour = 40f;
        public float feverCycleHours = 2f;
    }
}

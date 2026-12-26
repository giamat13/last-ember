using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.AI
{
    [CreateAssetMenu(menuName = "Last Ember/Animal", fileName = "Animal_")]
    public class AnimalDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        /// <summary>The name to show, in the player's language.</summary>
        public string Title => Loc.Name("animal", id, displayName);
        public float health = 20f;
        [Tooltip("Sound it makes when hurt (ProceduralAudio name). Empty: growl for predators, squeak for prey.")]
        public string hurtSound;
        [Tooltip("The footprint it leaves in the snow (sizes and stride in WeatherSettings).")]
        public LastEmber.Core.TrackKind trackKind;

        [Header("Wounds")]
        [Tooltip("Seconds of bleeding a hit adds, per point of damage. 0 = it does not bleed.")]
        public float bleedSecondsPerDamage;
        [Tooltip("Share of its full health lost per real second while it bleeds.")]
        public float bleedHealthPerSecond = 0.009f;
        [Tooltip("A drop of blood every this many metres while it bleeds (a heavy wound: closer, a light one: further).")]
        public float bloodSpacing = 1.6f;
        [Tooltip("Size of its drops (a big animal leaves bigger ones).")]
        public float bloodScale = 1f;

        [Tooltip("While it bleeds it runs this share of its speed (it limps).")]
        [Range(0f, 1f)] public float woundSpeedFactor = 0.75f;
        [Tooltip("While it bleeds, running drains its endurance this many times faster.")]
        public float woundTireFactor = 3f;
        [Tooltip("A master thrower's wound weighs this much more (share added at full Throwing).")]
        public float hunterSkillWoundBonus = 0.5f;

        [Header("Speeds (m/s)")]
        public float walkSpeed = 1.2f;
        public float runSpeed = 9f;
        public float turnSpeed = 360f;

        [Header("Endurance (real seconds)")]
        [Tooltip("Seconds of full-speed running when rested. 0 = never tires.")]
        public float sprintSeconds;
        [Tooltip("Seconds to recover from empty to full while not sprinting.")]
        public float recoverySeconds = 20f;
        [Tooltip("A tired animal can sprint again once this much strength is back.")]
        [Range(0, 1)] public float recoveredFraction = 0.5f;
        [Tooltip("Running speed while tired (m/s).")]
        public float tiredRunSpeed = 4f;

        [Header("Senses")]
        public float sightRange = 25f;
        [Tooltip("Full cone angle in degrees.")]
        public float sightAngle = 220f;
        [Tooltip("Sight range multiplier at full night (moonless).")]
        public float nightSightMultiplier = 0.45f;
        [Tooltip("How much fog cuts this animal's sight (0 = not at all, it trusts its nose; 1 = it sees only as far as the fog allows).")]
        [Range(0f, 1f)] public float fogSightFactor = 1f;
        [Tooltip("Multiplier on the noise radius the player makes.")]
        public float hearing = 1f;
        public float smellRange = 18f;
        [Tooltip("Seconds of suspicion before reacting (freezing in place).")]
        public float suspicionSeconds = 0.6f;

        [Header("Behaviour")]
        public float wanderRadius = 15f;
        public float fleeDistance = 35f;
        [Tooltip("Reindeer: after running that far it stands and looks back this long (real seconds).")]
        public float lookBackSeconds = 9f;
        [Tooltip("Reindeer: while looking back, it runs again if it notices you closer than this share of fleeDistance.")]
        [Range(0f, 1f)] public float lookBackRunFraction = 0.6f;
        [Tooltip("Flee when health falls below this fraction (predators).")]
        [Range(0, 1)] public float fleeHealthFraction = 0.35f;

        [Header("Predator")]
        public bool predator;
        public float attackDamage = 12f;
        [Tooltip("Predators: stalk time multiplier in winter from the second year on (hungrier).")]
        public float hungryWinterStalkMultiplier = 0.6f;
        public float attackRange = 1.6f;
        public float attackCooldown = 1.6f;
        [Tooltip("Distance kept from the player while circling before an attack.")]
        public float circleRadius = 7f;
        public bool fearsFire = true;
        [Tooltip("Seconds it keeps burning after a hit with a lit torch, unless it reaches water first.")]
        public float burnSeconds = 8f;
        [Tooltip("Health lost per second while burning.")]
        public float burnDamagePerSecond = 3f;
        [Tooltip("How far it looks for a river bank to put the fire out (m).")]
        public float waterSearchRadius = 40f;

        [Header("Hunting other animals")]
        [Tooltip("Ids of the animals it hunts and eats. Empty: hunts none.")]
        public string[] preyIds = new string[0];
        public float huntRange = 40f;
        [Tooltip("It gives up a chase after this many real seconds.")]
        public float huntChaseSeconds = 30f;
        [Tooltip("The prey notices it and runs once it is this close (m).")]
        public float huntSpookDistance = 12f;
        [Tooltip("Real seconds spent eating a kill before nothing is left.")]
        public float eatSeconds = 30f;
        [Tooltip("Game hours without hunting after a meal or a failed chase (the latter a quarter of this).")]
        public float huntRestHours = 6f;

        [Header("Food on the ground")]
        [Tooltip("Item ids it comes to eat when they lie on the ground (fallen fruit).")]
        public string[] foodIds = new string[0];
        public float foodSmellRange = 50f;
        [Tooltip("Real seconds to eat one.")]
        public float foodEatSeconds = 15f;

        public bool Eats(string itemId) => foodIds != null && System.Array.IndexOf(foodIds, itemId) >= 0;

        [Header("Drops (butchering)")]
        public ItemAmount[] drops;
        [Tooltip("Added to the drops in autumn and winter only (reindeer antlers: shed in spring, growing in summer).")]
        public ItemAmount[] coldSeasonDrops;
        public float butcherSeconds = 3f;
        [Tooltip("Skinning (#53) takes this share of butcherSeconds; the butchering after it takes the rest.")]
        [Range(0.1f, 0.9f)] public float skinShare = 0.35f;
        [Tooltip("How many times longer skinning takes with a plain sharp stone instead of a knife.")]
        public float stoneSkinFactor = 1.6f;

        /// <summary>What butchering it gives in this season.</summary>
        public IEnumerable<ItemAmount> DropsFor(Season season)
        {
            if (drops != null) foreach (var d in drops) yield return d;
            if (coldSeasonDrops != null && (season == Season.Autumn || season == Season.Winter))
                foreach (var d in coldSeasonDrops) yield return d;
        }
    }
}

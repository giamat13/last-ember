using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.AI
{
    [CreateAssetMenu(menuName = "Last Ember/Animal", fileName = "Animal_")]
    public class AnimalDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public float health = 20f;

        [Header("Speeds (m/s)")]
        public float walkSpeed = 1.2f;
        public float runSpeed = 9f;
        public float turnSpeed = 360f;

        [Header("Senses")]
        public float sightRange = 25f;
        [Tooltip("Full cone angle in degrees.")]
        public float sightAngle = 220f;
        [Tooltip("Sight range multiplier at full night (moonless).")]
        public float nightSightMultiplier = 0.45f;
        [Tooltip("Multiplier on the noise radius the player makes.")]
        public float hearing = 1f;
        public float smellRange = 18f;
        [Tooltip("Seconds of suspicion before reacting (freezing in place).")]
        public float suspicionSeconds = 0.6f;

        [Header("Behaviour")]
        public float wanderRadius = 15f;
        public float fleeDistance = 35f;
        [Tooltip("Flee when health falls below this fraction (predators).")]
        [Range(0, 1)] public float fleeHealthFraction = 0.35f;

        [Header("Predator")]
        public bool predator;
        public float attackDamage = 12f;
        public float attackRange = 1.6f;
        public float attackCooldown = 1.6f;
        [Tooltip("Distance kept from the player while circling before an attack.")]
        public float circleRadius = 7f;
        public bool fearsFire = true;

        [Header("Drops (butchering)")]
        public ItemAmount[] drops;
        public float butcherSeconds = 3f;
    }
}

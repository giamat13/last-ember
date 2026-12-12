using System.Collections.Generic;
using LastEmber.Crafting;
using UnityEngine;

namespace LastEmber.Building
{
    /// <summary>Tuning of one kind of trap (#69): what it catches, how likely, and what happens to a catch left too long.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Trap", fileName = "Trap_")]
    public class TrapDefinition : ScriptableObject
    {
        [Tooltip("Animal ids it can take.")]
        public string[] catches;
        [Tooltip("The animal stays alive and stuck (a pit) instead of dying (a snare).")]
        public bool holdsAlive;
        [Tooltip("An animal this close (m, flat) to the middle is in it.")]
        public float triggerRadius = 0.8f;
        [Tooltip("Chance that an animal walking in is caught.")]
        [Range(0, 1)] public float catchChance = 0.5f;
        [Tooltip("Chance that a miss leaves it broken (less with practised hands).")]
        [Range(0, 1)] public float breakChance;

        [Header("While the player is away")]
        [Tooltip("The animal it takes when nobody is there to see.")]
        public string awayAnimal;
        [Tooltip("Catches per game hour away.")]
        public float awayPerHour = 0.05f;
        public string[] baitIds;
        public float baitFactor = 3f;
        public float awayDistance = 60f;

        [Header("A catch left too long")]
        public float spoilHours = 36f;
        [Tooltip("After this many hours a scavenger may find a dead catch.")]
        public float scavengeAfterHours = 6f;
        public float scavengePerHour = 0.06f;

        [Header("Pit")]
        [Tooltip("Real seconds of digging; 0 = ready as soon as it is placed.")]
        public float digSeconds;
        public ItemDefinition digTool;
        public float digStamina = 40f;
        [Tooltip("How deep a caught animal sinks (m), never more than most of its height.")]
        public float sinkDepth = 2f;
        [Tooltip("Share of its full health the fall takes from an animal.")]
        [Range(0, 1)] public float animalHurt = 0.35f;
        [Tooltip("Damage to a player who walks onto it.")]
        public float playerHurt;

        [Header("Setting again")]
        [Tooltip("Used up to set it again after a catch.")]
        public List<ItemAmount> resetCost = new List<ItemAmount>();
        [Tooltip("Used up (as well) when it broke.")]
        public List<ItemAmount> repairCost = new List<ItemAmount>();

        /// <summary>Chance of at least one catch in this many game hours away.</summary>
        public float AwayChance(float hours, float factor) => 1f - Mathf.Exp(-awayPerHour * factor * Mathf.Max(0f, hours));
    }
}

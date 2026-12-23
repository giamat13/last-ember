using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.AI
{
    public enum FishWater { RiverAndLake, River, Lake }

    /// <summary>One species of river fish: when it runs, how it swims and what it gives.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Fish", fileName = "Fish_")]
    public class FishDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        /// <summary>The name to show, in the player's language.</summary>
        public string Title => Loc.Name("fish", id, displayName);
        public Fish prefab;
        [Tooltip("The whole fish you get when it is caught (raw, spoils, cooks on the fire).")]
        public ItemDefinition item;

        [Header("Water")]
        [Tooltip("Where it lives: flowing rivers, still lakes, or both.")]
        public FishWater water = FishWater.RiverAndLake;
        [Tooltip("Also lives in the shallow, muddy pools of a bog (few species can).")]
        public bool livesInBogs;

        [Header("Season")]
        [Tooltip("The season the species comes up the river (spawning run).")]
        public Season season;
        [Tooltip("Lives in the river all year (still rarer than a seasonal run).")]
        public bool allYear;
        [Tooltip("Relative chance among the species in season.")]
        public float abundance = 1f;
        public Vector2Int schoolSize = new Vector2Int(1, 3);

        [Header("Body")]
        public float health = 8f;
        [Tooltip("Water this shallow (m) is too shallow for the species.")]
        public float minDepth = 0.35f;
        [Tooltip("Usual depth (m) under the surface it cruises at: shallow enough to be seen from the bank.")]
        public float cruiseDepth = 0.35f;

        [Header("Swimming")]
        public float swimSpeed = 0.6f;
        public float dartSpeed = 4f;
        [Tooltip("A moving or wading player this close (m) scares the fish away.")]
        public float fleeRange = 3.5f;
        [Tooltip("How far (m) a fish wanders from where it was spawned.")]
        public float homeRadius = 8f;

        [Tooltip("Chance that a sign of this fish in the water is a leap out of it, not just a ring.")]
        public float jumpChance = 0.15f;

        [Tooltip("How well it holds its place in a river current, facing upstream (1, trout and salmon) or lets it carry it (0).")]
        [Range(0f, 1f)] public float currentHold = 0.5f;

        public bool InSeason(Season s) => allYear || s == season;

        /// <summary>Lives in this water? null = either kind.</summary>
        public bool LivesIn(bool? lake, bool bog) => bog ? livesInBogs : LivesIn(lake);

        public bool LivesIn(bool? lake) => lake == null || water == FishWater.RiverAndLake || (water == FishWater.Lake) == lake.Value;
    }
}

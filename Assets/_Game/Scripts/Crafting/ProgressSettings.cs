using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Crafting
{
    /// <summary>Tuning for skills, ideas, the experiments that lead to them and the hints lying in the world.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Progress Settings", fileName = "ProgressSettings")]
    public class ProgressSettings : ScriptableObject
    {
        public SkillTuning skills = new SkillTuning();
        public IdeaTuning ideas = new IdeaTuning();

        [Header("Practice")]
        public float runMetresPerPractice = 20f;
        public float carryMetresPerPractice = 30f;
        [Tooltip("Share of the bag's weight limit that counts as carrying a load.")]
        public float heavyLoad = 0.5f;
        public float swimSecondsPerPractice = 5f;

        [Header("Noticing clues")]
        public float noticeRange = 9f;
        [Tooltip("The notice range grows by this share at the highest perception.")]
        public float perceptionRangeBonus = 1f;
        public float noticeAngle = 40f;
        [Tooltip("Perception needed before a noticed clue says more than a vague hint.")]
        public float clearHintPerception = 0.3f;

        [Header("Experiments")]
        public ItemDefinition stick;
        public ItemDefinition straightStick;
        public ItemDefinition stone;
        public ItemDefinition sharpStone;
        public ItemDefinition pyrite;
        public ItemDefinition tinder;
        [Range(0, 1)] public float sparkCatchChance = 0.5f;
        [Range(0, 1)] public float flakeChance = 0.08f;
        public float rubSeconds = 3f;
        public float rubStaminaPerSecond = 4f;
        public int maxScratches = 64;

        [Header("Straight sticks falling from trees")]
        [Tooltip("Game hours before the first one falls, and between falls.")]
        public float firstFallHours = 3f;
        public float fallEveryHours = 8f;
        public float treeRadius = 14f;
        [Range(0, 1)] public float branchStraightChance = 0.1f;

        [Header("Hint placement (metres from the player)")]
        public float hintMinDistance = 15f;
        public float hintMaxDistance = 45f;
        [Tooltip("A hint farther than this is moved near the player again.")]
        public float hintForgetDistance = 120f;

        [Header("Prefabs")]
        public GameObject oldFirePrefab;
        public GameObject smoulderPrefab;
        public GameObject scratchedRockPrefab;
        public GameObject oldSpearPrefab;
        public GameObject scratchPrefab;
        public ParticleSystem sparkPrefab;
        public ParticleSystem smokePuffPrefab;
    }
}

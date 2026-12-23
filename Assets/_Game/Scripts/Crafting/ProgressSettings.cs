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
        public TutorialTuning tutorial = new TutorialTuning();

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
        public ItemDefinition stone;
        public ItemDefinition sharpStone;
        public ItemDefinition pyrite;
        public ItemDefinition tinder;
        [Range(0, 1)] public float sparkCatchChance = 0.5f;
        [Range(0, 1)] public float flakeChance = 0.08f;
        public float rubSeconds = 3f;
        public float rubStaminaPerSecond = 4f;
        [Tooltip("Seconds of drilling to light a fire (dry weather, unpractised hands).")]
        public float drillSeconds = 8f;
        public float drillStaminaPerSecond = 5f;
        [Tooltip("Share of the drilling speed lost in full rain or snow.")]
        [Range(0f, 1f)] public float drillWetPenalty = 0.8f;
        public int maxScratches = 64;

        [Header("Carving on trees")]
        [Tooltip("Squares per side of the drawing grid.")]
        public int carvingPixels = 64;
        [Tooltip("Width of the carved patch on the trunk (m).")]
        public float carvingSize = 0.3f;
        [Tooltip("The carving wraps around the trunk, at most this far around it (degrees).")]
        public float carvingMaxArc = 120f;
        [Tooltip("Squares per side of the mesh that follows the bark.")]
        public int carvingGrid = 12;
        [Tooltip("Brush radius in grid squares.")]
        public float carvingBrush = 1.4f;
        [Tooltip("A new carving this close (m) on the same side of a tree replaces the old one.")]
        public float carvingSameSpot = 0.5f;
        [Tooltip("How far (m) the carving stands off the trunk's collider, so bark bumps don't hide it.")]
        public float carvingOutset = 0.008f;
        public Color carvingColor = new Color(0.86f, 0.76f, 0.58f, 1f);
        public Color carvingBarkColor = new Color(0.27f, 0.22f, 0.17f, 1f);

        [Header("Stones laid in a shape")]
        [Tooltip("Squares per side of the drawing grid; each square drawn is one stone.")]
        public int shapeGrid = 12;
        [Tooltip("Metres between neighbouring stones.")]
        public float shapeSpacing = 0.28f;
        [Tooltip("Stone size compared with a stone you carry.")]
        public float shapeStoneScale = 3f;
        [Tooltip("Brush radius in grid squares.")]
        public float shapeBrush = 0.6f;
        public Color shapeStoneColor = new Color(0.66f, 0.64f, 0.6f, 1f);
        public Color shapeGroundColor = new Color(0.3f, 0.27f, 0.2f, 1f);

        [Header("Taking structures apart")]
        public float dismantleSeconds = 1.5f;

        [Header("Sticks falling from trees")]
        [Tooltip("Game hours before the first one falls, and between falls.")]
        public float firstFallHours = 3f;
        public float fallEveryHours = 8f;
        public float treeRadius = 14f;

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
        public GameObject carvingPrefab;
        public ParticleSystem sparkPrefab;
        public ParticleSystem smokePuffPrefab;
    }
}

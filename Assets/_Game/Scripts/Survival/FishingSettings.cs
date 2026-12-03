using UnityEngine;

namespace LastEmber.Survival
{
    /// <summary>Tuning for fishing with a rod.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Fishing Settings", fileName = "FishingSettings")]
    public class FishingSettings : ScriptableObject
    {
        [Tooltip("Real seconds from the cast to a bite (random in this range).")]
        public Vector2 biteSeconds = new Vector2(5f, 10f);
        [Tooltip("Real seconds to press E once the float goes under.")]
        public float strikeWindow = 3f;
        [Tooltip("Farthest a line can be cast (m).")]
        public float castRange = 6f;
        [Tooltip("Walking this far (m) from the float pulls the line out.")]
        public float leaveDistance = 9f;
        [Tooltip("How deep (m) the float is pulled on a bite.")]
        public float biteDip = 0.07f;
        public float catchXp = 1.5f;

        [Header("Look")]
        [Tooltip("Size of the twig float against the stick model.")]
        public float floatScale = 0.1f;
        public float lineWidth = 0.004f;
        public Color lineColor = new Color(0.32f, 0.27f, 0.18f);
    }
}

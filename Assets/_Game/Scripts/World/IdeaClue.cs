using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.World
{
    /// <summary>Something in the world that can give the player an idea when seen (an old fire, a straight stick...).</summary>
    public class IdeaClue : MonoBehaviour
    {
        public CueType cue;
        [Tooltip("Aim point above the object's origin.")]
        public float height = 0.2f;

        private static readonly List<IdeaClue> all = new List<IdeaClue>();
        public static IReadOnlyList<IdeaClue> All => all;

        public bool Noticed { get; set; }

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        /// <summary>In range, in front of the eyes and not hidden behind something else.</summary>
        public bool VisibleFrom(Transform eye, float range, float angle)
        {
            Vector3 to = transform.position + Vector3.up * height - eye.position;
            float distance = to.magnitude;
            if (distance > range || Vector3.Angle(eye.forward, to) > angle) return false;
            int mask = ~LayerMask.GetMask("Player", "FirstPerson", "Water");
            return !Physics.Raycast(eye.position, to / distance, out var hit, distance - 0.3f, mask, QueryTriggerInteraction.Ignore)
                   || hit.collider.transform.IsChildOf(transform);
        }
    }
}

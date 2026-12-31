using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Survival
{
    /// <summary>
    /// The space under a roof (branch lean-to, #49): warmer, out of the wind, and you sleep there without
    /// half listening for animals. Ask <see cref="Covers"/> for a point.
    /// </summary>
    public class Shelter : MonoBehaviour
    {
        [Tooltip("The space under the roof, in local metres.")]
        public Vector3 insideCenter = new Vector3(0f, 0.65f, 0.8f);
        public Vector3 insideSize = new Vector3(2.3f, 1.3f, 1.5f);
        [Tooltip("Rock all around (a cave, #128): warmer than a branch roof.")]
        public bool cave;
        [Tooltip("Hides all round (a tent, #72): warmer than a branch roof.")]
        public bool hide;

        private static readonly List<Shelter> all = new List<Shelter>();

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        public bool Contains(Vector3 world)
        {
            Vector3 d = transform.InverseTransformPoint(world) - insideCenter;
            return Mathf.Abs(d.x) <= insideSize.x * 0.5f && Mathf.Abs(d.y) <= insideSize.y * 0.5f && Mathf.Abs(d.z) <= insideSize.z * 0.5f;
        }

        /// <summary>The shelter around a point (a cave wins over a roof), or null.</summary>
        public static Shelter At(Vector3 world)
        {
            Shelter found = null;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Contains(world) && (found == null || all[i].cave)) found = all[i];
            return found;
        }
    }
}

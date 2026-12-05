using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Survival
{
    /// <summary>Anything that warms the area around it (campfire, torch). Registered in a static list.</summary>
    public class HeatSource : MonoBehaviour
    {
        public static readonly List<HeatSource> All = new List<HeatSource>();

        [SerializeField] private float maxHeatC = 25f;
        [SerializeField] private float radius = 4f;
        [Tooltip("Full heat within this distance (m): 1 for a fire, the whole pool for a hot spring.")]
        [SerializeField] private float fullRadius = 1f;
        [Tooltip("0-1 output, set by the owner (e.g. fire strength).")]
        [Range(0, 1)] public float output = 1f;
        [Tooltip("Animals that fear fire keep this far away (m), scaled by output.")]
        public float fearRadius = 9f;
        [Tooltip("Radius within which wetness dries quickly.")]
        public float dryRadius = 3f;
        [Tooltip("Standing in it burns (a campfire; not a torch).")]
        public bool burns = true;

        public bool IsActive => isActiveAndEnabled && output > 0.01f;
        public float Radius => radius;

        public void Configure(float heat, float r) { maxHeatC = heat; radius = r; }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>Heat at a position: full within fullRadius, falling to 0 at radius (inverse-square-ish).</summary>
        public float HeatAt(Vector3 pos)
        {
            if (!IsActive) return 0f;
            float d = Vector3.Distance(pos, transform.position);
            if (d >= radius) return 0f;
            float t = Mathf.Clamp01((d - fullRadius) / Mathf.Max(0.01f, radius - fullRadius));
            return maxHeatC * output * (1f - t) * (1f - t * 0.3f);
        }

        public static float TotalHeatAt(Vector3 pos)
        {
            float total = 0f;
            for (int i = 0; i < All.Count; i++) total += All[i].HeatAt(pos);
            return total;
        }

        public static bool IsNearFire(Vector3 pos, float extra = 0f)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var h = All[i];
                if (h.IsActive && Vector3.Distance(pos, h.transform.position) < h.dryRadius + extra) return true;
            }
            return false;
        }

        /// <summary>True when a lit fire is within reach of a point on the ground (distance in the ground plane).</summary>
        public static bool IsWithinFireReach(Vector3 feet, float reach)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var h = All[i];
                if (!h.IsActive || !h.burns) continue;
                var p = h.transform.position;
                float dx = feet.x - p.x, dz = feet.z - p.z;
                if (dx * dx + dz * dz < reach * reach) return true;
            }
            return false;
        }

        /// <summary>Strongest fear a fire exerts at a position: returns the fire within its fear radius, or null.</summary>
        public static HeatSource FearSourceAt(Vector3 pos)
        {
            HeatSource best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var h = All[i];
                if (!h.IsActive) continue;
                float r = h.fearRadius * Mathf.Lerp(0.5f, 1f, h.output);
                float d = Vector3.Distance(pos, h.transform.position);
                if (d < r && d < bestD) { best = h; bestD = d; }
            }
            return best;
        }
    }
}

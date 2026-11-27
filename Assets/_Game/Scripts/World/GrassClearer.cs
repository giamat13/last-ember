using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// Removes terrain grass in a circle around a built thing (campfire, shelter), so grass does not grow through it.
    /// Chunks that stream in later are cleared too, through <see cref="ApplyAll"/>.
    /// </summary>
    public class GrassClearer : MonoBehaviour
    {
        [Tooltip("Radius in metres with no grass around this object.")]
        [SerializeField] private float radius = 1.1f;

        private static readonly List<GrassClearer> active = new List<GrassClearer>();

        private void OnEnable()
        {
            active.Add(this);
            foreach (var t in Terrain.activeTerrains) ApplyTo(t);
        }

        private void OnDisable() => active.Remove(this);

        /// <summary>Clears grass for every active clearer that overlaps a freshly built terrain chunk.</summary>
        public static void ApplyAll(Terrain terrain)
        {
            foreach (var c in active) c.ApplyTo(terrain);
        }

        private void ApplyTo(Terrain terrain)
        {
            if (terrain == null) return;
            var td = terrain.terrainData;
            if (td == null || td.detailPrototypes.Length == 0) return;

            Vector3 local = transform.position - terrain.transform.position;
            Vector3 size = td.size;
            if (local.x + radius < 0f || local.z + radius < 0f || local.x - radius > size.x || local.z - radius > size.z) return;

            int res = td.detailResolution;
            float cell = size.x / res;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((local.x - radius) / cell), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((local.x + radius) / cell), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((local.z - radius) / cell), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((local.z + radius) / cell), 0, res - 1);
            int w = x1 - x0 + 1, h = z1 - z0 + 1;
            float r2 = radius * radius;

            for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
            {
                var map = td.GetDetailLayer(x0, z0, w, h, layer);
                bool changed = false;
                for (int z = 0; z < h; z++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x0 + x + 0.5f) * cell - local.x;
                        float dz = (z0 + z + 0.5f) * cell - local.z;
                        if (dx * dx + dz * dz > r2 || map[z, x] == 0) continue;
                        map[z, x] = 0;
                        changed = true;
                    }
                if (changed) td.SetDetailLayer(x0, z0, layer, map);
            }
        }
    }
}

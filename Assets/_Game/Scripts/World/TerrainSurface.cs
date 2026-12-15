using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Reads the terrain splat map to tell what the player stands on.</summary>
    public static class TerrainSurface
    {
        /// <summary>Index of the rock and gravel layers in the terrain's layer list (set by the world builder).</summary>
        public const int RockLayer = 2;
        public const int GravelLayer = 3;

        public static bool IsRocky(Terrain t, Vector3 worldPos)
        {
            if (t == null) return false;
            var data = t.terrainData;
            Vector3 local = worldPos - t.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            var a = data.GetAlphamaps(x, z, 1, 1);
            int layers = a.GetLength(2);
            float rock = 0f;
            if (layers > RockLayer) rock += a[0, 0, RockLayer];
            // the gravel slot shows snow while snow lies (WorldStreamer)
            if (layers > GravelLayer && !IsSnowLayer(data.terrainLayers[GravelLayer])) rock += a[0, 0, GravelLayer];
            return rock > 0.5f;
        }

        /// <summary>Whether the ground just under <paramref name="feet"/> is snow: snowy terrain or an object tagged snowy.</summary>
        public static bool SnowUnder(Vector3 feet, int mask) => SnowUnder(feet, mask, out _);

        public static bool SnowUnder(Vector3 feet, int mask, out RaycastHit hit)
        {
            if (!Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, out hit, 1f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.GetComponentInParent<SurfaceTag>() is SurfaceTag tag) return tag.snow;
            return hit.collider is TerrainCollider tc && IsSnowy(tc.GetComponent<Terrain>(), hit.point);
        }

        /// <summary>Whether the ground under <paramref name="feet"/> is soft earth that takes a print (#97): low on the bank
        /// just above the water, or any earth when <paramref name="rainSoaked"/>. Never rock, snow, water or a built floor.</summary>
        public static bool MudUnder(Vector3 feet, int mask, float aboveWater, bool rainSoaked, out RaycastHit hit)
        {
            if (!Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, out hit, 1f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (!(hit.collider is TerrainCollider tc)) return false;
            var world = WorldStreamer.Instance != null ? WorldStreamer.Instance.Settings : null;
            if (world != null && hit.point.y < world.waterLevel) return false; // under the water
            bool bank = world != null && hit.point.y <= world.waterLevel + aboveWater;
            if (!bank && !rainSoaked) return false;
            var t = tc.GetComponent<Terrain>();
            return !IsRocky(t, hit.point) && !IsSnowy(t, hit.point);
        }

        public static bool IsSnowLayer(TerrainLayer l) =>
            l != null && l.name.IndexOf("snow", System.StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Checks terrain layers whose asset name contains "snow".</summary>
        public static bool IsSnowy(Terrain t, Vector3 worldPos)
        {
            if (t == null || t.terrainData.terrainLayers == null) return false;
            var data = t.terrainData;
            var layers = data.terrainLayers;
            bool hasSnowLayer = false;
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] != null &&
                    layers[i].name.IndexOf("snow", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hasSnowLayer = true;
                    break;
                }
            }
            if (!hasSnowLayer) return false;

            Vector3 local = worldPos - t.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            var a = data.GetAlphamaps(x, z, 1, 1);
            float snowWeight = 0f;
            for (int i = 0; i < layers.Length && i < a.GetLength(2); i++)
            {
                if (layers[i] != null &&
                    layers[i].name.IndexOf("snow", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    snowWeight += a[0, 0, i];
            }
            return snowWeight > 0.35f;
        }
    }
}

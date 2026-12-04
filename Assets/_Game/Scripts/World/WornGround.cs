using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Worn paths (#190): where you walk again and again the grass is trodden away and the earth shows, like the
    /// path between the fire, the shelter and the river. Unused paths fade back over the days (the grass returns
    /// when the land is built again).
    /// </summary>
    public class WornGround : MonoBehaviour, ISaveParticipant
    {
        [Tooltip("Size (m) of one patch of ground that wears.")]
        [SerializeField] private float cellSize = 2f;
        [Tooltip("Steps on one patch before the grass is gone.")]
        [SerializeField] private float wornAt = 40f;
        [Tooltip("Wear that comes back to grass every game day.")]
        [SerializeField] private float healPerDay = 6f;
        [Tooltip("How much of the ground turns to bare earth (0-1).")]
        [SerializeField] private float dirtAmount = 0.85f;
        [SerializeField] private float stepLength = 0.9f;
        private const int DirtLayer = 1; // WorldGenSettings.terrainLayers: grass, dirt, gravel, rock

        private static WornGround instance;
        private readonly Dictionary<Vector2Int, float> wear = new Dictionary<Vector2Int, float>();
        private PlayerContext ctx;
        private Vector3 lastPos;
        private float walked;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private void OnEnable()
        {
            instance = this;
            SaveService.Register(this);
            GameEvents.OnNewDay += Heal;
            lastPos = transform.position;
        }

        private void OnDisable()
        {
            if (instance == this) instance = null;
            SaveService.Unregister(this);
            GameEvents.OnNewDay -= Heal;
        }

        private void Update()
        {
            Vector3 pos = transform.position;
            Vector3 d = pos - lastPos;
            lastPos = pos;
            d.y = 0f;
            if (!ctx.Motor.IsGrounded || ctx.Motor.InWater || d.sqrMagnitude > 4f) return; // a teleport is not a walk
            walked += d.magnitude;
            if (walked < stepLength) return;
            walked -= stepLength;
            var cell = new Vector2Int(Mathf.FloorToInt(pos.x / cellSize), Mathf.FloorToInt(pos.z / cellSize));
            wear.TryGetValue(cell, out float w);
            wear[cell] = w + 1f;
            if (w < wornAt && w + 1f >= wornAt)
                foreach (var t in Terrain.activeTerrains) Tread(cell, t);
        }

        private void Heal(int day)
        {
            var keys = new List<Vector2Int>(wear.Keys);
            foreach (var k in keys)
            {
                float w = wear[k] - healPerDay;
                if (w <= 0f) wear.Remove(k); else wear[k] = w;
            }
        }

        /// <summary>Worn patches on a freshly built terrain chunk.</summary>
        public static void ApplyAll(Terrain terrain)
        {
            if (instance == null || terrain == null) return;
            foreach (var kv in instance.wear)
                if (kv.Value >= instance.wornAt) instance.Tread(kv.Key, terrain);
        }

        private void Tread(Vector2Int cell, Terrain terrain)
        {
            var td = terrain.terrainData;
            if (td == null) return;
            Vector3 size = td.size;
            Vector3 local = new Vector3((cell.x + 0.5f) * cellSize, 0f, (cell.y + 0.5f) * cellSize) - terrain.transform.position;
            if (local.x < 0f || local.z < 0f || local.x >= size.x || local.z >= size.z) return;

            // grass: clear the detail cells inside the patch
            int res = td.detailResolution;
            if (res > 0 && td.detailPrototypes.Length > 0)
            {
                float cell01 = size.x / res;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((local.x - cellSize * 0.5f) / cell01), 0, res - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((local.z - cellSize * 0.5f) / cell01), 0, res - 1);
                int n = Mathf.Max(1, Mathf.CeilToInt(cellSize / cell01));
                int w = Mathf.Min(n, res - x0), h = Mathf.Min(n, res - z0);
                var empty = new int[h, w];
                for (int layer = 0; layer < td.detailPrototypes.Length; layer++) td.SetDetailLayer(x0, z0, layer, empty);
            }

            // ground: blend the splat pixel under the patch towards bare earth
            int ax = Mathf.Clamp((int)(local.x / size.x * td.alphamapWidth), 0, td.alphamapWidth - 1);
            int az = Mathf.Clamp((int)(local.z / size.z * td.alphamapHeight), 0, td.alphamapHeight - 1);
            if (td.alphamapLayers <= DirtLayer) return;
            var a = td.GetAlphamaps(ax, az, 1, 1);
            for (int l = 0; l < td.alphamapLayers; l++)
                a[0, 0, l] = Mathf.Lerp(a[0, 0, l], l == DirtLayer ? 1f : 0f, dirtAmount);
            td.SetAlphamaps(ax, az, a);
        }

        public void Capture(SaveData save)
        {
            foreach (var kv in wear) save.worn.Add(new WornSave { x = kv.Key.x, z = kv.Key.y, wear = kv.Value });
        }

        public void Restore(SaveData save)
        {
            wear.Clear();
            lastPos = transform.position;
            var world = WorldStreamer.Instance;
            if (world != null && world.GroundChangedOnLoad) return; // paths of the old land
            foreach (var s in save.worn) wear[new Vector2Int(s.x, s.z)] = s.wear;
            foreach (var t in Terrain.activeTerrains) ApplyAll(t);
        }
    }
}

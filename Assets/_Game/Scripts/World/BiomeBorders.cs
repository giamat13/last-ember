using System.Collections.Generic;
using UnityEngine;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Debug view ("biome visual"): see-through coloured walls where one biome meets another, around the player.
    /// The wall colour mixes the two biomes it separates.
    /// </summary>
    public class BiomeBorders : MonoBehaviour
    {
        private const float Radius = 260f, Cell = 8f, WallHeight = 10f, RebuildDistance = 40f;

        private static BiomeBorders instance;
        private Mesh mesh;
        private Vector3 builtAt = new Vector3(float.MaxValue, 0f, 0f);

        /// <summary>Colour of each biome, in the order of <see cref="Biome"/>.</summary>
        private static readonly Color[] Colors =
        {
            new Color(0.2f, 0.6f, 1f),     // river: blue
            new Color(1f, 0.85f, 0.2f),    // steppe: yellow
            new Color(0.1f, 0.7f, 0.15f),  // forest: green
            new Color(0.75f, 0.75f, 0.8f), // mountains: grey
            new Color(0.65f, 0.9f, 0.3f),  // forest steppe: light green
            new Color(0.95f, 0.95f, 1f),   // tundra: white
            new Color(0f, 0.25f, 0.8f),    // lake: deep blue
        };

        public static bool IsOn => instance != null;

        /// <summary>Turns the view on or off; returns whether it is on now.</summary>
        public static bool Show(bool on)
        {
            if (!on && instance != null) { Destroy(instance.gameObject); instance = null; }
            if (on && instance == null) instance = new GameObject("BiomeBorders").AddComponent<BiomeBorders>();
            return on;
        }

        private void Awake()
        {
            mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            var r = GetComponent<MeshRenderer>();
            if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
        }

        private void Update()
        {
            var world = WorldStreamer.Instance;
            if (world == null || world.Noise == null || PlayerContext.Local == null) return;
            Vector3 p = PlayerContext.Local.transform.position;
            if ((new Vector2(p.x - builtAt.x, p.z - builtAt.z)).sqrMagnitude < RebuildDistance * RebuildDistance) return;
            builtAt = p;
            Build(world.Noise, p);
        }

        private void Build(WorldNoise noise, Vector3 center)
        {
            int n = Mathf.CeilToInt(Radius * 2f / Cell);
            float x0 = Mathf.Floor((center.x - Radius) / Cell) * Cell, z0 = Mathf.Floor((center.z - Radius) / Cell) * Cell;
            var grid = new Biome[n + 1, n + 1];
            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++)
                    grid[z, x] = noise.BiomeAt(x0 + (x + 0.5f) * Cell, z0 + (z + 0.5f) * Cell);

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            void Wall(float ax, float az, float bx, float bz, Biome a, Biome b)
            {
                var c = Color.Lerp(Colors[(int)a], Colors[(int)b], 0.5f);
                float ha = Mathf.Max(noise.Height(ax, az), noise.WaterLevel), hb = Mathf.Max(noise.Height(bx, bz), noise.WaterLevel);
                int i = verts.Count;
                verts.Add(new Vector3(ax, ha, az)); verts.Add(new Vector3(bx, hb, bz));
                verts.Add(new Vector3(bx, hb + WallHeight, bz)); verts.Add(new Vector3(ax, ha + WallHeight, az));
                var bottom = new Color(c.r, c.g, c.b, 0.6f); var top = new Color(c.r, c.g, c.b, 0.05f);
                colors.Add(bottom); colors.Add(bottom); colors.Add(top); colors.Add(top);
                // both faces, so the wall is seen from either side
                tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2, i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++)
                {
                    float ex = x0 + (x + 1) * Cell, ez = z0 + (z + 1) * Cell;
                    // the edge between this cell and the one to its east, then the one to its north
                    if (x < n && grid[z, x] != grid[z, x + 1]) Wall(ex, ez - Cell, ex, ez, grid[z, x], grid[z, x + 1]);
                    if (z < n && grid[z, x] != grid[z + 1, x]) Wall(ex - Cell, ez, ex, ez, grid[z, x], grid[z + 1, x]);
                }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>Collects vertices and per-material triangle lists, then builds one Mesh.</summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> Verts = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        private readonly List<int>[] subs;

        public MeshBuilder(int subMeshes = 1)
        {
            subs = new List<int>[subMeshes];
            for (int i = 0; i < subMeshes; i++) subs[i] = new List<int>();
        }

        public int TriangleCount { get { int n = 0; foreach (var s in subs) n += s.Count / 3; return n; } }

        private void Tri(int sub, int a, int b, int c) { subs[sub].Add(a); subs[sub].Add(b); subs[sub].Add(c); }

        /// <summary>A tapered tube from a to b. bend(t) offsets each ring sideways; jitter roughens the surface.</summary>
        public void Cylinder(int sub, Vector3 a, Vector3 b, float r0, float r1, int segs, int rings = 1,
            float vScale = 1f, Func<float, Vector3> bend = null, float jitter = 0f, int seed = 0, bool capTop = true, bool capBottom = false)
        {
            Vector3 axis = b - a;
            float len = axis.magnitude;
            Vector3 dir = axis / Mathf.Max(0.0001f, len);
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 up = Vector3.Cross(side, dir);
            int start = Verts.Count;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                Vector3 c = a + axis * t + (bend != null ? bend(t) : Vector3.zero);
                float rad = Mathf.Lerp(r0, r1, t);
                for (int s = 0; s <= segs; s++)
                {
                    float ang = s / (float)segs * Mathf.PI * 2f;
                    float j = jitter > 0f ? (Noise.N3(c * 3f + new Vector3(s * 0.7f, 0f, seed)) - 0.5f) * 2f * jitter : 0f;
                    Vector3 off = (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * rad * (1f + j);
                    Verts.Add(c + off);
                    Uvs.Add(new Vector2(s / (float)segs, t * len * vScale));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int i0 = start + r * (segs + 1) + s, i1 = i0 + 1, i2 = i0 + segs + 1, i3 = i2 + 1;
                    Tri(sub, i0, i2, i1); Tri(sub, i1, i2, i3);
                }
            if (capTop && r1 > 0.0001f) Cap(sub, start + rings * (segs + 1), segs, b + (bend != null ? bend(1f) : Vector3.zero), false);
            if (capBottom && r0 > 0.0001f) Cap(sub, start, segs, a + (bend != null ? bend(0f) : Vector3.zero), true);
        }

        private void Cap(int sub, int ringStart, int segs, Vector3 center, bool flip)
        {
            int c = Verts.Count;
            Verts.Add(center); Uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < segs; s++)
            {
                if (flip) Tri(sub, c, ringStart + s, ringStart + s + 1);
                else Tri(sub, c, ringStart + s + 1, ringStart + s);
            }
        }

        /// <summary>A cone with drooping skirt (spruce branch layer).</summary>
        public void Cone(int sub, Vector3 baseCenter, float radius, float height, int segs, float droop, float jitter, int seed)
        {
            int start = Verts.Count;
            Verts.Add(baseCenter + Vector3.up * height); Uvs.Add(new Vector2(0.5f, 1f));
            for (int s = 0; s <= segs; s++)
            {
                float ang = s / (float)segs * Mathf.PI * 2f + seed * 0.37f;
                float j = 1f + (Noise.N3(new Vector3(Mathf.Cos(ang) * 2f, seed, Mathf.Sin(ang) * 2f)) - 0.5f) * 2f * jitter;
                Vector3 p = baseCenter + new Vector3(Mathf.Cos(ang) * radius * j, -droop * j, Mathf.Sin(ang) * radius * j);
                Verts.Add(p); Uvs.Add(new Vector2(s / (float)segs * 2f, 0f));
            }
            for (int s = 0; s < segs; s++) Tri(sub, start, start + 2 + s, start + 1 + s);
            // underside (slightly raised so it reads as a layer)
            int c = Verts.Count;
            Verts.Add(baseCenter + Vector3.up * height * 0.25f); Uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < segs; s++) Tri(sub, c, start + 1 + s, start + 2 + s);
        }

        /// <summary>Noisy ellipsoid (rocks, foliage blobs, animal bodies).</summary>
        public void Blob(int sub, Vector3 center, Vector3 radii, int subdiv, float noiseAmp, float noiseFreq, int seed,
            float flattenBelow = -10f, Quaternion? rot = null)
        {
            Icosphere(subdiv, out var pts, out var tris);
            int start = Verts.Count;
            var q = rot ?? Quaternion.identity;
            foreach (var p0 in pts)
            {
                Vector3 n = p0.normalized;
                float d = 1f + (Noise.N3(n * noiseFreq + Vector3.one * seed) - 0.5f) * 2f * noiseAmp;
                Vector3 p = Vector3.Scale(n * d, radii);
                if (p.y < flattenBelow * radii.y) p.y = flattenBelow * radii.y;
                Verts.Add(center + q * p);
                Uvs.Add(new Vector2(Mathf.Atan2(n.z, n.x) / (Mathf.PI * 2f) + 0.5f, n.y * 0.5f + 0.5f) * 2f);
            }
            for (int i = 0; i < tris.Count; i += 3) Tri(sub, start + tris[i], start + tris[i + 1], start + tris[i + 2]);
        }

        /// <summary>A flat box (for simple parts).</summary>
        public void Box(int sub, Vector3 center, Vector3 size, Quaternion? rot = null)
        {
            var q = rot ?? Quaternion.identity;
            Vector3 h = size * 0.5f;
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in n)
            {
                Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(f, u);
                int s = Verts.Count;
                Vector3 fc = Vector3.Scale(f, h);
                Vector3 uu = Vector3.Scale(u, h), vv = Vector3.Scale(v, h);
                Verts.Add(center + q * (fc - uu - vv)); Uvs.Add(new Vector2(0, 0));
                Verts.Add(center + q * (fc + uu - vv)); Uvs.Add(new Vector2(1, 0));
                Verts.Add(center + q * (fc + uu + vv)); Uvs.Add(new Vector2(1, 1));
                Verts.Add(center + q * (fc - uu + vv)); Uvs.Add(new Vector2(0, 1));
                Tri(sub, s, s + 1, s + 2); Tri(sub, s, s + 2, s + 3);
            }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (Verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(Verts);
            m.SetUVs(0, Uvs);
            m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            m.UploadMeshData(false);
            return m;
        }

        // ---------- Icosphere ----------
        private static readonly Dictionary<int, (List<Vector3>, List<int>)> icoCache = new Dictionary<int, (List<Vector3>, List<int>)>();

        public static void Icosphere(int subdiv, out List<Vector3> pts, out List<int> tris)
        {
            if (icoCache.TryGetValue(subdiv, out var cached)) { pts = cached.Item1; tris = cached.Item2; return; }
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            pts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < pts.Count; i++) pts[i] = pts[i].normalized;
            tris = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdiv; s++)
            {
                var mid = new Dictionary<long, int>();
                var nt = new List<int>(tris.Count * 4);
                var p = pts;
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int idx)) return idx;
                    p.Add(((p[a] + p[b]) * 0.5f).normalized);
                    mid[key] = p.Count - 1;
                    return p.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = nt;
            }
            // In Unity a triangle (a,b,c) faces cross(b-a, c-a); this list already faces outward.
            icoCache[subdiv] = (pts, tris);
        }
    }

    public static class Noise
    {
        /// <summary>Cheap 3D noise from three 2D Perlin samples, 0..1.</summary>
        public static float N3(Vector3 p) =>
            (Mathf.PerlinNoise(p.x + 17.3f, p.y + 3.1f) + Mathf.PerlinNoise(p.y + 41.7f, p.z + 9.9f) + Mathf.PerlinNoise(p.z + 73.1f, p.x + 27.4f)) / 3f;
    }

    /// <summary>The placeholder meshes for the prototype (replaced by Blender models in phase 3).</summary>
    public static class ProcMeshes
    {
        // ---------- Vegetation ----------

        /// <summary>Spruce, ~12 m. Sub 0 = bark, 1 = needles.</summary>
        public static Mesh Spruce(int lod, int seed)
        {
            var b = new MeshBuilder(2);
            int[] trunkSegs = { 8, 6, 4 };
            b.Cylinder(0, Vector3.zero, new Vector3(0, 11f, 0), 0.24f, 0.04f, trunkSegs[lod], lod == 0 ? 3 : 1, 0.5f, null, lod == 0 ? 0.08f : 0f, seed);
            if (lod == 2)
            {
                b.Cone(1, new Vector3(0, 1.4f, 0), 2.5f, 10.8f, 6, 0.3f, 0.1f, seed);
            }
            else
            {
                int layers = lod == 0 ? 8 : 4;
                int segs = lod == 0 ? 10 : 7;
                for (int i = 0; i < layers; i++)
                {
                    float t = i / (float)(layers - 1);
                    float y = Mathf.Lerp(1.6f, 10.2f, t);
                    float r = Mathf.Lerp(2.7f, 0.5f, t) * (0.9f + Noise.N3(new Vector3(seed, i, 0)) * 0.25f);
                    float h = Mathf.Lerp(2.6f, 1.8f, t) * (lod == 0 ? 1f : 1.6f);
                    b.Cone(1, new Vector3(0, y, 0), r, h, segs, Mathf.Lerp(0.6f, 0.15f, t), 0.18f, seed * 13 + i);
                }
            }
            return b.Build($"SM_Tree_Spruce_{seed}_LOD{lod}");
        }

        /// <summary>Scots pine, ~13 m with a high crown. Sub 0 = bark, 1 = needles.</summary>
        public static Mesh Pine(int lod, int seed)
        {
            var b = new MeshBuilder(2);
            Vector3 Bend(float t) => new Vector3(Mathf.Sin(t * 2.1f + seed) * 0.35f * t, 0, Mathf.Cos(t * 1.7f + seed) * 0.25f * t);
            b.Cylinder(0, Vector3.zero, new Vector3(0, 11.5f, 0), 0.26f, 0.08f, lod == 0 ? 8 : lod == 1 ? 6 : 4, lod == 0 ? 4 : 2, 0.5f, Bend, lod == 0 ? 0.06f : 0f, seed);
            int blobs = lod == 0 ? 5 : lod == 1 ? 3 : 1;
            int sd = lod == 0 ? 2 : 1;
            for (int i = 0; i < blobs; i++)
            {
                float a = i * 2.4f + seed;
                float y = 9.5f + (i % 3) * 1.1f;
                float rr = blobs == 1 ? 0f : 1.3f;
                var c = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr) + Bend(y / 11.5f);
                var radii = blobs == 1 ? new Vector3(2.6f, 1.8f, 2.6f) : new Vector3(1.8f, 1.1f, 1.8f);
                b.Blob(1, c, radii, sd, 0.3f, 1.6f, seed * 7 + i);
            }
            return b.Build($"SM_Tree_Pine_{seed}_LOD{lod}");
        }

        /// <summary>Birch, ~9 m, white bark. Sub 0 = bark, 1 = leaves.</summary>
        public static Mesh Birch(int lod, int seed)
        {
            var b = new MeshBuilder(2);
            Vector3 Bend(float t) => new Vector3(Mathf.Sin(t * 2.5f + seed) * 0.3f * t, 0, Mathf.Cos(t * 2f + seed) * 0.2f * t);
            b.Cylinder(0, Vector3.zero, new Vector3(0, 8.5f, 0), 0.14f, 0.04f, lod == 0 ? 7 : lod == 1 ? 5 : 4, lod == 0 ? 4 : 2, 0.6f, Bend, 0f, seed);
            int blobs = lod == 0 ? 6 : lod == 1 ? 3 : 1;
            int sd = lod == 0 ? 2 : 1;
            for (int i = 0; i < blobs; i++)
            {
                float a = i * 2.1f + seed;
                float y = blobs == 1 ? 6.4f : 4.8f + (i % 3) * 1.3f;
                float rr = blobs == 1 ? 0f : 1.0f;
                var c = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr) + Bend(y / 8.5f);
                var radii = blobs == 1 ? new Vector3(2.0f, 2.6f, 2.0f) : new Vector3(1.4f, 1.3f, 1.4f);
                b.Blob(1, c, radii, sd, 0.35f, 1.8f, seed * 11 + i);
            }
            return b.Build($"SM_Tree_Birch_{seed}_LOD{lod}");
        }

        /// <summary>Low bush (crowberry/bilberry thicket). Sub 0 = leaves.</summary>
        public static Mesh Bush(int lod, int seed)
        {
            var b = new MeshBuilder(1);
            int n = lod == 0 ? 4 : 2;
            for (int i = 0; i < n; i++)
            {
                float a = i * 1.9f + seed;
                b.Blob(0, new Vector3(Mathf.Cos(a) * 0.35f, 0.35f, Mathf.Sin(a) * 0.35f), new Vector3(0.55f, 0.42f, 0.55f), lod == 0 ? 2 : 1, 0.35f, 2.2f, seed + i, -0.6f);
            }
            return b.Build($"SM_Bush_{seed}_LOD{lod}");
        }

        public static Mesh Berries(int seed)
        {
            var b = new MeshBuilder(1);
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.39996f;
                float r = 0.45f + (i % 3) * 0.12f;
                float y = 0.35f + Mathf.Sin(i * 1.3f) * 0.25f;
                b.Blob(0, new Vector3(Mathf.Cos(a) * r, y + 0.1f, Mathf.Sin(a) * r), Vector3.one * 0.035f, 0, 0f, 0f, i);
            }
            return b.Build("SM_Bush_Berries");
        }

        /// <summary>Rock, about 1 m across before scaling. Flattened base so it sits on the ground.</summary>
        public static Mesh Rock(int lod, int seed)
        {
            var b = new MeshBuilder(1);
            int[] sd = { 3, 2, 1 };
            b.Blob(0, Vector3.zero, new Vector3(1f, 0.7f, 0.85f), sd[lod], 0.28f, 1.3f, seed, -0.45f,
                Quaternion.Euler(0, seed * 37f, 0));
            return b.Build($"SM_Rock_{seed}_LOD{lod}");
        }

        // ---------- Items ----------

        public static Mesh Stick(int seed)
        {
            var b = new MeshBuilder(1);
            Vector3 Bend(float t) => new Vector3(Mathf.Sin(t * Mathf.PI) * 0.03f, Mathf.Sin(t * 5f + seed) * 0.01f, 0);
            b.Cylinder(0, new Vector3(0, 0, -0.45f), new Vector3(0, 0, 0.45f), 0.022f, 0.014f, 6, 4, 2f, Bend, 0.12f, seed, true, true);
            b.Cylinder(0, new Vector3(0.01f, 0, 0.05f), new Vector3(0.09f, 0.02f, 0.2f), 0.009f, 0.004f, 4, 1, 2f);
            return b.Build("SM_Stick");
        }

        public static Mesh Stone(int seed)
        {
            var b = new MeshBuilder(1);
            b.Blob(0, Vector3.zero, new Vector3(0.07f, 0.05f, 0.06f), 1, 0.25f, 1.5f, seed);
            return b.Build("SM_Stone");
        }

        public static Mesh SharpStone()
        {
            var b = new MeshBuilder(1);
            b.Blob(0, Vector3.zero, new Vector3(0.045f, 0.022f, 0.075f), 1, 0.3f, 2.5f, 5);
            return b.Build("SM_SharpStone");
        }

        /// <summary>Sub 0 = wood shaft, 1 = stone point, 2 = hide binding. Point at +Z.</summary>
        public static Mesh Spear()
        {
            var b = new MeshBuilder(3);
            b.Cylinder(0, new Vector3(0, 0, -1.0f), new Vector3(0, 0, 0.85f), 0.017f, 0.015f, 6, 3, 2f, null, 0.05f, 3, true, true);
            b.Blob(1, new Vector3(0, 0, 0.93f), new Vector3(0.022f, 0.009f, 0.085f), 1, 0.15f, 3f, 8);
            b.Cylinder(2, new Vector3(0, 0, 0.8f), new Vector3(0, 0, 0.88f), 0.022f, 0.02f, 6, 1, 2f);
            return b.Build("SM_Spear");
        }

        public static Mesh BerryHandful()
        {
            var b = new MeshBuilder(1);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.39996f;
                b.Blob(0, new Vector3(Mathf.Cos(a) * 0.02f * (i % 3), 0.008f * (i % 2), Mathf.Sin(a) * 0.02f * (i % 3)), Vector3.one * 0.011f, 1, 0f, 0f, i);
            }
            return b.Build("SM_Berries");
        }

        public static Mesh Meat()
        {
            var b = new MeshBuilder(1);
            b.Blob(0, Vector3.zero, new Vector3(0.09f, 0.035f, 0.065f), 2, 0.2f, 2f, 9);
            return b.Build("SM_Meat");
        }

        public static Mesh Hide()
        {
            var b = new MeshBuilder(1);
            b.Blob(0, Vector3.zero, new Vector3(0.28f, 0.015f, 0.2f), 2, 0.25f, 2.2f, 10);
            return b.Build("SM_Hide");
        }

        // ---------- Campfire ----------

        /// <summary>Sub 0 = stones, 1 = logs, 2 = ash.</summary>
        public static Mesh FirePit()
        {
            var b = new MeshBuilder(3);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                b.Blob(0, new Vector3(Mathf.Cos(a) * 0.55f, 0.05f, Mathf.Sin(a) * 0.55f), new Vector3(0.16f, 0.11f, 0.13f), 1, 0.3f, 2f, i, -0.5f, Quaternion.Euler(0, a * Mathf.Rad2Deg, 0));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                var foot = new Vector3(Mathf.Cos(a) * 0.38f, 0.02f, Mathf.Sin(a) * 0.38f);
                b.Cylinder(1, foot, new Vector3(Mathf.Cos(a) * 0.04f, 0.5f, Mathf.Sin(a) * 0.04f), 0.04f, 0.03f, 6, 1, 2f, null, 0.08f, i, true, true);
            }
            b.Blob(2, new Vector3(0, 0.0f, 0), new Vector3(0.42f, 0.04f, 0.42f), 1, 0.2f, 2f, 3, -0.2f);
            return b.Build("SM_Campfire");
        }

        public static Mesh EmberBed()
        {
            var b = new MeshBuilder(1);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.1f;
                b.Blob(0, new Vector3(Mathf.Cos(a) * 0.12f, 0.04f, Mathf.Sin(a) * 0.12f), new Vector3(0.07f, 0.03f, 0.05f), 1, 0.3f, 3f, i);
            }
            return b.Build("SM_Campfire_Embers");
        }

        // ---------- First-person arm ----------

        /// <summary>Forearm and hand, hand at the origin, arm reaching back along -Z. Sub 0 = skin, 1 = fur sleeve.</summary>
        public static Mesh Arm(bool left)
        {
            var b = new MeshBuilder(2);
            float s = left ? -1f : 1f;
            b.Cylinder(0, new Vector3(0.01f * s, -0.02f, -0.42f), new Vector3(0, 0, -0.04f), 0.042f, 0.034f, 10, 3, 2f, null, 0.02f, 1);
            b.Cylinder(1, new Vector3(0.015f * s, -0.03f, -0.6f), new Vector3(0.01f * s, -0.02f, -0.26f), 0.062f, 0.055f, 10, 2, 2f, null, 0.12f, 2, true, false);
            // palm and fingers
            b.Blob(0, new Vector3(0, 0, 0.02f), new Vector3(0.042f, 0.022f, 0.055f), 2, 0.05f, 2f, 3);
            for (int f = 0; f < 4; f++)
            {
                float x = (-0.025f + f * 0.017f) * s;
                b.Cylinder(0, new Vector3(x, 0.0f, 0.06f), new Vector3(x, -0.025f, 0.11f - Mathf.Abs(f - 1.5f) * 0.008f), 0.0085f, 0.0075f, 6, 2, 2f);
            }
            b.Cylinder(0, new Vector3(-0.035f * s, 0.005f, 0.02f), new Vector3(-0.05f * s, 0.02f, 0.07f), 0.01f, 0.008f, 6, 2, 2f);
            return b.Build(left ? "SM_FP_Arm_L" : "SM_FP_Arm_R");
        }
    }
}

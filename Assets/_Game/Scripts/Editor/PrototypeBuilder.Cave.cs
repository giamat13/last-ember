using LastEmber.Core;
using LastEmber.Player;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    public static partial class PrototypeBuilder
    {
        private const int CaveRings = 40, CaveArch = 14;

        /// <summary>
        /// The cave prefab (#85, #128): the inside of a tunnel that runs under a hillside and opens into a hall. The hill
        /// over it is the terrain (see <see cref="Caves.Shape"/>); the terrain has a hole at the mouth, which a short rock
        /// collar and porch frame. One mesh, box colliders for floor, walls and roof, shelter zones inside.
        /// </summary>
        public static void BuildCave(WorldGenSettings s)
        {
            var root = new GameObject("PF_Cave");
            var mesh = BuildUtil.SaveAsset(BuildCaveMesh(s), MeshDir + "/SM_Cave_A_LOD0.asset");
            BuildUtil.MeshObject("SM_Cave_A", root.transform, mesh, new[] { BlenderMaterial("Rock_Large_A") }, Vector3.zero);
            root.AddComponent<Cave>();

            // floor, walls and roof as boxes along the tunnel (primitives, never the full mesh)
            float T = CaveCollar, seg = 2f;
            var cols = BuildUtil.Child("Colliders", root.transform, Vector3.zero);
            for (float z = -Caves.PorchDepth + seg * 0.5f; z < s.caveLength; z += seg)
            {
                float hw = Caves.HalfWidth(s, z), h = Caves.Height(s, z);
                if (hw < 0.3f || h < 0.3f) continue;
                var part = BuildUtil.Child("Segment", cols.transform, new Vector3(Caves.PathX(s, z), 0f, z), CaveTurn(s, z));
                AddBox(part, new Vector3(0f, -0.5f, 0f), new Vector3(2f * (hw + T), 1f, seg + 0.4f));
                AddBox(part, new Vector3(-(hw + T * 0.5f), (h + T) * 0.5f, 0f), new Vector3(T, h + T, seg + 0.4f));
                AddBox(part, new Vector3(hw + T * 0.5f, (h + T) * 0.5f, 0f), new Vector3(T, h + T, seg + 0.4f));
                AddBox(part, new Vector3(0f, h + T * 0.5f, 0f), new Vector3(2f * (hw + T), T, seg + 0.4f));
            }
            // back wall of the hall
            float end = s.caveLength - s.caveEndSpan * 0.4f;
            var back = BuildUtil.Child("Back", cols.transform, new Vector3(Caves.PathX(s, end), 0f, end + T * 0.5f + 0.3f));
            AddBox(back, new Vector3(0f, (s.caveHallHeight + T) * 0.5f, 0f), new Vector3(s.caveHallWidth + 2f * T, s.caveHallHeight + T, T));

            // shelter zones from a few metres in to the hall: warm and out of the wind
            var zones = BuildUtil.Child("Shelter", root.transform, Vector3.zero);
            for (float z = 2.5f; z < s.caveLength - 1f; z += seg)
            {
                float hw = Caves.HalfWidth(s, z), h = Caves.Height(s, z);
                if (hw < 0.6f || h < 1f) continue;
                var part = BuildUtil.Child("Zone", zones.transform, new Vector3(Caves.PathX(s, z), 0f, z), CaveTurn(s, z));
                var sh = part.AddComponent<Shelter>();
                sh.cave = true;
                sh.insideCenter = new Vector3(0f, h * 0.5f, 0f);
                sh.insideSize = new Vector3(hw * 2f, h + 0.5f, seg + 0.2f);
            }

            BuildCaveArt(s, root.transform);
            BuildMyCaveArt(s, root.transform);
            s.cavePrefab = BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_Cave.prefab");
            EditorUtility.SetDirty(s);
        }

        /// <summary>Old paintings (#141) on the hall walls; <see cref="Cave.Init"/> switches the group off in caves without any.</summary>
        private static void BuildCaveArt(WorldGenSettings s, Transform cave)
        {
            var art = BuildUtil.Child("Art", cave, Vector3.zero);
            var mats = new Material[ProcTextures.CavePaintNames.Length];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = BuildUtil.TransparentMaterial($"{MatDir}/M_CavePaint_{ProcTextures.CavePaintNames[i]}.mat", BuildUtil.Lit, Color.white, false, ProcTextures.CavePaint(i), 0.05f);
            // z along the hall, side (+1 right / -1 left), which painting; each cave shows only some of them (see Cave.Init)
            var spots = new[] { (14.5f, 1f, 0), (15.5f, -1f, 2), (17.5f, 1f, 1), (18f, -1f, 3), (19.8f, 1f, 4), (19.8f, -1f, 0) };
            foreach (var (z, side, kind) in spots)
            {
                CaveQuad(s, art.transform, ProcTextures.CavePaintNames[kind], z, side, mats[kind], 1.5f, 1.7f);
            }
        }

        /// <summary>Your own paintings (#77), above the old ones, and the walls you mark the cave on.</summary>
        private static void BuildMyCaveArt(WorldGenSettings s, Transform cave)
        {
            var mine = BuildUtil.Child("Mine", cave, Vector3.zero);
            var spots = new[] { (15f, 1f), (15f, -1f), (17.2f, 1f), (17.2f, -1f), (19.4f, 1f), (19.4f, -1f) };
            for (int i = 0; i < Paintings.All.Length; i++)
            {
                var (z, side) = spots[i];
                int kind = Paintings.All[i].Art;
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_CavePaint_{ProcTextures.CavePaintNames[kind]}.mat");
                CaveQuad(s, mine.transform, Paintings.All[i].Id, z, side, mat, 2.9f, 1.1f);
            }
            // a touch zone along each side of the hall
            var wall = BuildUtil.Child("Wall", cave, Vector3.zero);
            wall.AddComponent<CaveWall>().Init(s);
            foreach (float side in new[] { -1f, 1f })
            {
                var c = wall.AddComponent<BoxCollider>();
                c.isTrigger = true;
                c.center = new Vector3(Caves.PathX(s, 17f) + side * (Caves.OpenHalfWidth(s, 17f) - 0.7f), 2f, 17f);
                c.size = new Vector3(0.5f, 1.6f, 6f);
            }
        }

        private static void CaveQuad(WorldGenSettings s, Transform parent, string name, float z, float side, Material mat, float height, float size)
        {
            float hw = Caves.OpenHalfWidth(s, z), h = Caves.OpenHeight(s, z);
            float th = Mathf.Asin(Mathf.Min(1f, height / h));
            // on the arch, pushed in past the lumpy rock, facing into the cave
            var onWall = new Vector3(side * Mathf.Cos(th) * hw, Mathf.Sin(th) * h, 0f);
            var outward = new Vector3(side * Mathf.Cos(th) / hw, Mathf.Sin(th) / h, 0f).normalized;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(Caves.PathX(s, z), 0f, z) + onWall - outward * 0.35f;
            go.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Rock around the mouth (m): wider than the terrain's hole, so its edge is never seen.</summary>
        private const float CaveCollar = 2.4f, CaveCollarEnd = 4.5f;

        private static Quaternion CaveTurn(WorldGenSettings s, float z) =>
            Quaternion.LookRotation(new Vector3(Caves.PathX(s, z + 0.5f) - Caves.PathX(s, z - 0.5f), 0f, 1f));

        private static void AddBox(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
        }

        /// <summary>
        /// Inner skin (faces in) with its floor, from the porch to the back of the hall; a short outer collar around the
        /// mouth (faces out, mostly under the hill) and the rim between them at the front of the porch.
        /// </summary>
        private static Mesh BuildCaveMesh(WorldGenSettings s)
        {
            float L = s.caveLength, z0 = -Caves.PorchDepth;
            int ring = CaveArch + 1;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // one skin: rings of an arch from the right ground point over the top to the left one
            int Skin(bool outer, float end, float closeAt, float span, float extra, float groundY)
            {
                int start = verts.Count;
                for (int i = 0; i <= CaveRings; i++)
                {
                    float z = Mathf.Lerp(z0, end, (float)i / CaveRings), zc = Mathf.Min(z, L);
                    float c = Caves.Closing(z, closeAt, span);
                    float hw = (Caves.OpenHalfWidth(s, zc) + extra) * c, h = (Caves.OpenHeight(s, zc) + extra) * c;
                    float px = Caves.PathX(s, zc);
                    for (int j = 0; j < ring; j++)
                    {
                        float th = Mathf.PI * j / CaveArch;
                        // lumpy rock, fading out where the end closes so the dome stays round; the feet stay on the floor
                        float bump = (Mathf.PerlinNoise(th * 2.3f + (outer ? 17f : 3f), z * 0.35f) - 0.5f) * (outer ? 1.2f : 0.5f)
                                     * Mathf.Min(1f, c * 2f) * Mathf.Sin(th);
                        float y = j == 0 || j == ring - 1 ? groundY : Mathf.Sin(th) * (h + bump);
                        verts.Add(new Vector3(px + Mathf.Cos(th) * (hw + bump), y, z));
                        uvs.Add(new Vector2(th * (hw + h) * 0.25f, z * 0.25f));
                    }
                }
                for (int i = 0; i < CaveRings; i++)
                    for (int j = 0; j < ring - 1; j++)
                    {
                        int a = start + i * ring + j, b = a + 1, c = a + ring + 1, d = a + ring;
                        if (outer) tris.AddRange(new[] { a, b, c, a, c, d });
                        else tris.AddRange(new[] { a, c, b, a, d, c });
                    }
                return start;
            }

            Skin(false, L, L, s.caveEndSpan, 0f, 0.04f); // a hair above the levelled ground under the porch
            // floor: between the two feet of every inner ring, facing up
            for (int i = 0; i < CaveRings; i++)
            {
                int r0 = i * ring, l0 = r0 + ring - 1, r1 = r0 + ring, l1 = l0 + ring;
                tris.AddRange(new[] { r0, l0, l1, r0, l1, r1 });
            }
            // collar: ends under the hill, so it never needs closing
            int outerStart = Skin(true, CaveCollarEnd, float.MaxValue, 1f, CaveCollar, -1f);
            // rim at the front of the porch: inner ring to collar ring, facing out
            for (int j = 0; j < ring - 1; j++)
                tris.AddRange(new[] { j, j + 1, outerStart + j + 1, j, outerStart + j + 1, outerStart + j });

            var mesh = new Mesh { name = "SM_Cave_A_LOD0" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            // self-check: the inner roof faces down, the collar's roof faces up
            int top = CaveRings / 2 * ring + ring / 2;
            if (mesh.normals[top].y > -0.5f || mesh.normals[outerStart + top].y < 0.5f)
                Debug.LogError($"Cave mesh faces the wrong way: inner {mesh.normals[top]}, outer {mesh.normals[outerStart + top]}");
            return mesh;
        }

        /// <summary>For batch mode (-executeMethod): the cave into the default world settings only.</summary>
        public static void BuildCaveOnly()
        {
            var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            BuildCave(s);
            AssetDatabase.SaveAssets();
        }
    }
}

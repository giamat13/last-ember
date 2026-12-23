using System.Collections.Generic;
using System.IO;
using System.Linq;
using LastEmber.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Takes the pictures the far trees are made of: every kind of tree from eight sides, plus the leaf trees without
    /// their leaves. Run it again whenever a tree model changes.
    /// </summary>
    public static class FarTreeBaker
    {
        private const string Dir = "Assets/_Game/Art/Textures/Trees/", ColorPath = Dir + "T_FarTrees_Color.png", ShapePath = Dir + "T_FarTrees_Shape.png";
        private const int Views = 8, Rows = 12, W = 128, H = 256, Fine = 4;

        [MenuItem("Tools/Last Ember/Bake Far Trees")]
        public static void Bake()
        {
            var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>("Assets/_Game/Data/World/WG_Default.asset");
            var color = new Color[W * Views * H * Rows]; // linear
            var shape = new Color[color.Length];
            var shader = Shader.Find("Hidden/Last Ember/Far Tree Bake");
            for (int row = 0, bare = s.treePrefabs.Length; row < s.treePrefabs.Length; row++)
            {
                var parts = Parts(s.treePrefabs[row]);
                Shot(parts, shader, row, color, shape, false);
                if (IsLeafTree(s.treePrefabs[row])) Shot(parts, shader, bare++, color, shape, true);
            }
            Directory.CreateDirectory(Dir);
            Save(color, ColorPath, true);
            Save(shape, ShapePath, false);
            AssetDatabase.Refresh();
            foreach (string path in new[] { ColorPath, ShapePath })
            {
                var t = (TextureImporter)AssetImporter.GetAtPath(path);
                t.sRGBTexture = path == ColorPath; t.mipmapEnabled = true; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear;
                t.anisoLevel = 1; t.maxTextureSize = 4096; t.npotScale = TextureImporterNPOTScale.None;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                t.mipMapsPreserveCoverage = path == ColorPath; t.alphaTestReferenceValue = 0.4f;
                t.SaveAndReimport();
            }
            Assign(s);
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Hands the pictures and the size of every tree to the world.</summary>
        public static void Assign(WorldGenSettings s)
        {
            var m = s.farTreeMaterial;
            if (m == null) return;
            m.SetTexture("_Color", AssetDatabase.LoadAssetAtPath<Texture2D>(ColorPath));
            m.SetTexture("_Shape", AssetDatabase.LoadAssetAtPath<Texture2D>(ShapePath));
            var bare = new float[8];
            int next = s.treePrefabs.Length;
            for (int i = 0; i < bare.Length; i++) bare[i] = i < s.treePrefabs.Length && IsLeafTree(s.treePrefabs[i]) ? next++ : -1f;
            m.SetVector("_Bare", new Vector4(bare[0], bare[1], bare[2], bare[3]));
            m.SetVector("_Bare2", new Vector4(bare[4], bare[5], bare[6], bare[7]));
            m.SetFloat("_Rows", Rows);
            s.farTreeFrames = s.treePrefabs.Select(p => Frame(Parts(p))).ToArray();
            EditorUtility.SetDirty(m);
        }

        private static bool IsLeafTree(GameObject prefab) => prefab.name.Contains("Birch") || prefab.name.Contains("Willow");

        private struct Part { public Mesh mesh; public int sub; public Material material; public Matrix4x4 place; }

        private static List<Part> Parts(GameObject prefab)
        {
            var group = prefab.GetComponentInChildren<LODGroup>();
            var renderers = group != null ? group.GetLODs()[0].renderers : prefab.GetComponentsInChildren<Renderer>();
            var root = prefab.transform.worldToLocalMatrix;
            var parts = new List<Part>();
            foreach (var r in renderers)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < mesh.subMeshCount; i++) parts.Add(new Part { mesh = mesh, sub = i, material = r.sharedMaterials[i], place = root * r.transform.localToWorldMatrix });
            }
            return parts;
        }

        /// <summary>Width and height of the picture and how far below the ground it starts (m).</summary>
        private static Vector3 Frame(List<Part> parts)
        {
            float wide = 0f, low = 0f, high = 0f;
            foreach (var p in parts)
                foreach (var v in p.mesh.vertices)
                {
                    var at = p.place.MultiplyPoint3x4(v);
                    wide = Mathf.Max(wide, new Vector2(at.x, at.z).magnitude);
                    low = Mathf.Min(low, at.y); high = Mathf.Max(high, at.y);
                }
            low = Mathf.Max(low, -0.3f);
            return new Vector3(wide * 2f, high - low, -low);
        }

        private static void Shot(List<Part> parts, Shader shader, int row, Color[] color, Color[] shape, bool bare)
        {
            var frame = Frame(parts);
            var materials = parts.Select(p =>
            {
                bool twigs = p.material.shader.name == "Last Ember/Plant";
                var m = new Material(shader);
                foreach (string map in new[] { "_BaseMap", "_Shape" }) m.SetTexture(map, p.material.GetTexture(map));
                m.SetColor("_BaseColor", p.material.GetColor("_BaseColor"));
                m.SetColor("_Upper", twigs ? Color.white : p.material.GetColor("_Upper"));
                m.SetFloat("_Cutoff", twigs ? p.material.GetFloat("_Cutoff") : -1f);
                m.SetFloat("_MostLeaf", twigs && bare ? 0.12f : 2f);
                return m;
            }).ToArray();

            int w = W * Fine, h = H * Fine;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var read = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
            var pixels = new Color[2][];
            for (int view = 0; view < Views; view++)
            {
                float a = view * Mathf.PI * 2f / Views;
                var from = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var middle = new Vector3(0f, frame.y * 0.5f - frame.z, 0f);
                var look = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(middle + from * 100f, Quaternion.LookRotation(-from), Vector3.one).inverse;
                var lens = Matrix4x4.Ortho(-frame.x * 0.5f, frame.x * 0.5f, -frame.y * 0.5f, frame.y * 0.5f, 1f, 200f);
                for (int pass = 0; pass < 2; pass++)
                {
                    var cmd = new CommandBuffer();
                    cmd.SetRenderTarget(rt);
                    cmd.ClearRenderTarget(true, true, Color.clear);
                    cmd.SetViewProjectionMatrices(look, lens);
                    for (int i = 0; i < parts.Count; i++) cmd.DrawMesh(parts[i].mesh, parts[i].place, materials[i], parts[i].sub, pass);
                    Graphics.ExecuteCommandBuffer(cmd);
                    cmd.Release();
                    RenderTexture.active = rt;
                    read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    RenderTexture.active = null;
                    pixels[pass] = read.GetPixels();
                }
                Shrink(pixels[0], pixels[1], view, row, color, shape);
            }
            Object.DestroyImmediate(read); rt.Release(); Object.DestroyImmediate(rt);
            foreach (var m in materials) Object.DestroyImmediate(m);
        }

        /// <summary>One fine shot into its place in the pictures: averaged, and its colours spread past the edge of the tree.</summary>
        private static void Shrink(Color[] fineColor, Color[] fineShape, int view, int row, Color[] color, Color[] shape)
        {
            var c = new Color[W * H]; var n = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Vector4 sum = Vector4.zero, facing = Vector4.zero;
                    for (int j = 0; j < Fine; j++)
                        for (int i = 0; i < Fine; i++)
                        {
                            int at = (y * Fine + j) * W * Fine + x * Fine + i;
                            if (fineColor[at].a < 0.5f) continue;
                            sum += (Vector4)fineColor[at]; facing += (Vector4)fineShape[at];
                        }
                    float share = sum.w / (Fine * Fine);
                    if (sum.w > 0f) { sum /= sum.w; facing /= share * Fine * Fine; }
                    c[y * W + x] = new Color(sum.x, sum.y, sum.z, share); n[y * W + x] = new Color(facing.x, facing.y, facing.z, facing.w);
                }
            Spread(c, n);
            int left = view * W, bottom = (Rows - 1 - row) * H;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int to = (bottom + y) * W * Views + left + x;
                    color[to] = c[y * W + x]; shape[to] = n[y * W + x];
                }
        }

        /// <summary>Empty points take the colour of their neighbours, so no dark rim shows when the picture is seen small.</summary>
        private static void Spread(Color[] c, Color[] n)
        {
            var has = c.Select(p => p.a > 0f).ToArray();
            for (int step = 0; step < 24; step++)
            {
                var now = (bool[])has.Clone();
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        if (has[i]) continue;
                        Color a = Color.clear, b = Color.clear; int count = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H || !has[ny * W + nx]) continue;
                            a += c[ny * W + nx]; b += n[ny * W + nx]; count++;
                        }
                        if (count == 0) continue;
                        c[i] = new Color(a.r / count, a.g / count, a.b / count, 0f); n[i] = b / count; now[i] = true;
                    }
                has = now;
            }
            var mean = Vector4.zero; var way = Vector4.zero; int all = 0;
            for (int i = 0; i < c.Length; i++) if (has[i]) { mean += (Vector4)c[i]; way += (Vector4)n[i]; all++; }
            if (all == 0) return;
            for (int i = 0; i < c.Length; i++) if (!has[i]) { c[i] = new Color(mean.x / all, mean.y / all, mean.z / all, 0f); n[i] = (Color)(way / all); }
        }

        private static void Save(Color[] pixels, string path, bool srgb)
        {
            var t = new Texture2D(W * Views, H * Rows, TextureFormat.RGBA32, false, true);
            t.SetPixels(srgb ? pixels.Select(p => { var g = p.gamma; g.a = p.a; return g; }).ToArray() : pixels);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }
    }
}

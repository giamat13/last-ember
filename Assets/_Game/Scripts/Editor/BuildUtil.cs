using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.EditorTools
{
    /// <summary>Small helpers for the builder: saving assets, wiring private fields, URP materials.</summary>
    public static class BuildUtil
    {
        public static T SaveAsset<T>(T asset, string path) where T : UnityEngine.Object
        {
            ProjectSetup.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                if (existing is Mesh em && asset is Mesh nm)
                {
                    // CopySerialized dropped the vertices of skinned meshes (only indices survived): copy the arrays
                    em.Clear();
                    em.indexFormat = nm.indexFormat;
                    em.vertices = nm.vertices; em.normals = nm.normals; em.tangents = nm.tangents;
                    em.uv = nm.uv; em.uv2 = nm.uv2; em.colors = nm.colors;
                    em.subMeshCount = nm.subMeshCount;
                    for (int s = 0; s < nm.subMeshCount; s++) em.SetTriangles(nm.GetTriangles(s), s);
                    em.boneWeights = nm.boneWeights; em.bindposes = nm.bindposes;
                    em.bounds = nm.bounds;
                    EditorUtility.SetDirty(em);
                    return existing;
                }
                if (existing is Material || existing is ScriptableObject)
                {
                    EditorUtility.CopySerialized(asset, existing);
                    EditorUtility.SetDirty(existing);
                    return existing;
                }
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Loads an existing ScriptableObject or creates it (so re-running the builder keeps GUIDs).</summary>
        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            ProjectSetup.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        /// <summary>
        /// Opening a new scene unloads assets that only C# code holds (the builder's data assets), leaving
        /// a dead wrapper. Load such an asset again from disk so references never save as empty.
        /// </summary>
        public static UnityEngine.Object Revive(UnityEngine.Object o)
        {
            if (ReferenceEquals(o, null) || o != null) return o;
#pragma warning disable CS0618
            var again = EditorUtility.InstanceIDToObject(o.GetInstanceID());
#pragma warning restore CS0618
            if (again == null) Debug.LogError("[LastEmber] Lost a reference to an unloaded asset.");
            return again;
        }

        public static void Set(UnityEngine.Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[LastEmber] {target.GetType().Name} has no serialized field '{field}'"); return; }
            switch (value)
            {
                case UnityEngine.Object o: p.objectReferenceValue = Revive(o); break;
                case null: p.objectReferenceValue = null; break;
                case float f: p.floatValue = f; break;
                case int i:
                    if (p.propertyType == SerializedPropertyType.LayerMask) p.intValue = i;
                    else if (p.propertyType == SerializedPropertyType.Float) p.floatValue = i;
                    else p.intValue = i;
                    break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Vector2 v2: p.vector2Value = v2; break;
                case Vector2Int v2i: p.vector2IntValue = v2i; break;
                case Vector3 v3: p.vector3Value = v3; break;
                case Color c: p.colorValue = c; break;
                case UnityEngine.Object[] arr:
                    p.arraySize = arr.Length;
                    for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = Revive(arr[k]);
                    break;
                case Vector3[] varr:
                    p.arraySize = varr.Length;
                    for (int k = 0; k < varr.Length; k++) p.GetArrayElementAtIndex(k).vector3Value = varr[k];
                    break;
                default: Debug.LogError($"[LastEmber] Unsupported value type for {field}: {value.GetType()}"); break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Materials ----------

        public static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
        /// <summary>Tools, structures, food, animals, people: lit like the world around them. Same value names as URP Lit.</summary>
        public static Shader Thing => Shader.Find("Last Ember/Thing");
        public static Shader SimpleLit => Shader.Find("Universal Render Pipeline/Simple Lit");
        public static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit");
        public static Shader ParticlesUnlit => Shader.Find("Universal Render Pipeline/Particles/Unlit");

        public static Material LitMaterial(string path, Color color, Texture2D tex = null, float smoothness = 0.15f, Color? emission = null, Vector2? tiling = null)
        {
            var m = new Material(Thing) { enableInstancing = true };
            m.SetColor("_BaseColor", color);
            if (tex != null) { m.SetTexture("_BaseMap", tex); if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value); }
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            Nature(m, path);
            return SaveAsset(m, path);
        }

        /// <summary>
        /// Material for a Blender bake: colour map with smoothness in its alpha, plus a normal map.
        /// One colour texture instead of colour + mask keeps memory low on weak PCs.
        /// </summary>
        public static Material BakedMaterial(string path, Texture2D baseColor, Texture2D normal, float bumpScale = 1f, bool cutout = false,
            float cutoutSmoothness = 0.2f)
        {
            var m = new Material(Thing) { enableInstancing = true };
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", baseColor);
            m.SetFloat("_Metallic", 0f);
            // Opaque: multiplier on the smoothness in the colour alpha. Cutout: alpha is coverage, so one value.
            m.SetFloat("_Smoothness", cutout ? cutoutSmoothness : 1f);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", bumpScale);
            }
            if (cutout)
            {
                m.SetFloat("_Cutoff", 0.5f);
                m.SetFloat("_Cull", 0f);                // leaves and needles are seen from both sides
            }
            if (cutout) { m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; }
            else m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            Nature(m, path);
            return SaveAsset(m, path);
        }

        // What a thing is made of, by the name of its material: skin and fur let light creep round into the shade, fur
        // glows at the rim, and snow settles on what stands outdoors.
        private static readonly (string names, Color soft, float fuzz)[] Softness =
        {
            ("M_FP_Arms|M_Skin", new Color(0.32f, 0.12f, 0.07f), 0f),
            ("Fur|_fur|M_Hair_|M_Cloak|M_Bear|M_OldBear$|M_Wolf|M_Hare|M_Reindeer|M_Smilodon|Mammoth$|Hide|_hide_", new Color(0.25f, 0.23f, 0.2f), 0.55f),
            ("M_Meat_|M_Item_Fat|M_Fruit_|M_Berries|M_Flower_", new Color(0.18f, 0.14f, 0.12f), 0f),
        };
        private const string Snowy = "M_Cairn|M_PitCover|M_PitHole|M_Rare_Crater|M_Mud$|M_Bark_|M_Charred|M_OldFire|M_Prop_HearthStone|M_Rock_|M_Wood|M_Foliage_";

        public static void Nature(Material m, string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            var kind = System.Array.Find(Softness, k => System.Text.RegularExpressions.Regex.IsMatch(name, k.names));
            m.SetColor("_Soft", new Color(kind.soft.r, kind.soft.g, kind.soft.b, 0f).gamma);
            m.SetFloat("_Fuzz", kind.fuzz);
            m.SetFloat("_SnowHold", System.Text.RegularExpressions.Regex.IsMatch(name, Snowy) ? 1f : 0f);
        }

        /// <summary>Gives every solid thing made with URP Lit the shader of the world.</summary>
        public static void RefreshThings()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader != Lit && m.shader != Thing || m.shader == Lit && m.GetFloat("_Surface") > 0.5f) continue;
                m.shader = Thing;
                if (m.IsKeywordEnabled("_ALPHATEST_ON")) m.renderQueue = (int)RenderQueue.AlphaTest;
                Nature(m, path);
                EditorUtility.SetDirty(m);
            }
        }

        public static Material TransparentMaterial(string path, Shader shader, Color color, bool additive, Texture2D tex = null, float smoothness = 0.5f)
        {
            var m = new Material(shader) { enableInstancing = true };
            m.SetColor("_BaseColor", color);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            MakeTransparent(m, additive);
            return SaveAsset(m, path);
        }

        public static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_ReceiveShadows", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            CallUrpKeywordSetup(m);
        }

        /// <summary>Lets URP's own editor code finish the keyword setup (it reads _Surface/_Blend).</summary>
        private static void CallUrpKeywordSetup(Material m)
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (!asm.GetName().Name.StartsWith("Unity.RenderPipelines.Universal.Editor")) continue;
                    var t = asm.GetType("UnityEditor.BaseShaderGUI");
                    var mi = t?.GetMethod("SetMaterialKeywords", BindingFlags.Public | BindingFlags.Static);
                    if (mi == null) return;
                    var args = new object[mi.GetParameters().Length];
                    args[0] = m;
                    mi.Invoke(null, args);
                    return;
                }
            }
            catch (Exception e) { Debug.LogWarning("[LastEmber] URP keyword setup skipped: " + e.Message); }
        }

        // ---------- Objects ----------

        public static GameObject Child(string name, Transform parent, Vector3 localPos, Quaternion? localRot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            return go;
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material[] mats, Vector3 localPos, Quaternion? rot = null, bool shadows = true)
        {
            var go = Child(name, parent, localPos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }

        public static GameObject SavePrefab(GameObject go, string path)
        {
            ProjectSetup.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>LODGroup from renderers (LOD0 first). Transition heights tuned for a 300 m valley.</summary>
        public static void AddLods(GameObject root, Renderer[][] lods, float[] heights)
        {
            var g = root.AddComponent<LODGroup>();
            var arr = new LOD[lods.Length];
            for (int i = 0; i < lods.Length; i++) arr[i] = new LOD(heights[i], lods[i]);
            g.SetLODs(arr);
            g.fadeMode = LODFadeMode.None;
            g.RecalculateBounds();
        }
    }
}

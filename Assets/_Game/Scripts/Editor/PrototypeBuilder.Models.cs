using LastEmber.AI;
using LastEmber.World;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Prefabs from the Blender models (Blender/tools/le_*.py export them to Art/Models as FBX with
    /// _LOD0/_LOD1/_LOD2 meshes and T_*_BaseColor / T_*_Normal textures).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public const string ModelDir = "Assets/_Game/Art/Models";
        public const string ModelTexDir = "Assets/_Game/Art/Textures/Models";
        public const string ModelMatDir = "Assets/_Game/Art/Materials/Models";

        /// <summary>Grass tuft rendered in Blender (le_grass.py) for the terrain detail grass; null if not rendered yet.</summary>
        private static Texture2D GrassClumpTexture()
        {
            string path = $"{ModelTexDir}/T_GrassClump.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = !ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 512;
                if (dirty)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.mipmapEnabled = true;
                    ti.maxTextureSize = 512;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// 3D grass tuft from Blender (le_grass.py) as a terrain detail mesh, GPU instanced. Null if not exported yet.
        /// The mesh is two-sheeted blades with up-leaning normals, so the plain single-sided Lit shader lights it softly.
        /// </summary>
        private static GameObject BuildGrassTuft()
        {
            const string fbx = "Plants/SM_GrassTuft.fbx";
            if (!HasBlenderModel(fbx)) return null;
            string texPath = $"{ModelTexDir}/T_GrassBlade_BaseColor.png";
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var mat = BuildUtil.BakedMaterial($"{ModelMatDir}/M_GrassTuft.mat", tex, null);
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetFloat("_Smoothness", 0.12f);
            EditorUtility.SetDirty(mat);
            var go = BlenderPart(fbx, "SM_GrassTuft", "PF_GrassTuft", null, new[] { mat }, false);
            return BuildUtil.SavePrefab(go, $"{PrefabDir}/World/PF_GrassTuft.prefab");
        }

        private static bool HasBlenderModel(string relFbx) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{relFbx}") != null;

        /// <summary>Material M_[bake] from T_[bake]_BaseColor (smoothness in alpha) and T_[bake]_Normal.</summary>
        private static Material BlenderMaterial(string bake, float bumpScale = 1f, bool cutout = false)
        {
            var col = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_{bake}_BaseColor.png");
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_{bake}_Normal.png");
            if (col == null) throw new Exception($"[LastEmber] Missing Blender texture T_{bake}_BaseColor.png");
            return BuildUtil.BakedMaterial($"{ModelMatDir}/M_{bake}.mat", col, nor, bumpScale, cutout);
        }

        private static Material HazelnutVertexColorMaterial()
        {
            const string path = MatDir + "/Models/M_Hazelnut_VertexColor.mat";
            var shader = Shader.Find("Last Ember/Hazelnut Vertex Color");
            if (shader == null) throw new Exception("[LastEmber] Missing Hazelnut Vertex Color shader");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) mat = BuildUtil.SaveAsset(new Material(shader), path);
            mat.SetColor("_BaseColor", new Color(0.7f, 0.7f, 0.7f, 1f));
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material HazelnutShellMaterial()
        {
            const string path = ModelMatDir + "/M_Hazelnut_Shell.mat";
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelTexDir + "/T_Hazelnut_BaseColor.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelTexDir + "/T_Hazelnut_Normal.png");
            if (color == null) throw new Exception("[LastEmber] Missing Hazelnut base-colour texture");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) mat = BuildUtil.SaveAsset(new Material(BuildUtil.Lit), path);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", color);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.22f);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 0.7f); mat.EnableKeyword("_NORMALMAP"); }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A child object showing the FBX part whose name ends in suffix (e.g. "_LOD0", "_Berries").</summary>
        private static GameObject BlenderPart(string relFbx, string suffix, string name, Transform parent, Material[] mats, bool shadows)
        {
            string fbxPath = $"{ModelDir}/{relFbx}";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) throw new Exception("[LastEmber] Missing Blender model " + fbxPath);
            var src = model.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name.EndsWith(suffix));
            if (src == null) throw new Exception($"[LastEmber] No '{suffix}' mesh in {fbxPath}");
            var sourceMaterials = mats ?? src.GetComponent<MeshRenderer>().sharedMaterials;
            var go = BuildUtil.MeshObject(name, parent, src.sharedMesh, sourceMaterials, Vector3.zero, src.transform.localRotation, shadows);
            go.transform.localScale = src.transform.localScale;
            return go;
        }

        // Two sticks side by side with two rope lashings, from the stick and rope models already there.
        private static void BuildSplintItem(Build b)
        {
            var item = b.items["splint"];
            var go = new GameObject("PF_Item_splint");
            void Add(string model, string bake, Vector3 pos, Vector3 euler, float scale)
            {
                var pivot = BuildUtil.Child("Part", go.transform, pos);
                pivot.transform.localEulerAngles = euler;
                pivot.transform.localScale = Vector3.one * scale;
                BlenderPart($"Items/{model}.fbx", model, "Mesh", pivot.transform, new[] { BlenderMaterial(bake) }, false);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Add("SM_Item_Stick", "Item_Stick", new Vector3(side * 0.028f, 0f, 0f), new Vector3(0f, 0f, side * 90f), 0.85f);
                Add("SM_Item_Rope", "Item_Rope", new Vector3(0f, 0f, side * 0.14f), new Vector3(90f, 0f, 0f), 0.6f);
            }
            var c = go.AddComponent<CapsuleCollider>();
            c.direction = 2; c.radius = 0.07f; c.height = 0.7f;
            var wi = go.AddComponent<WorldItem>();
            wi.item = item; wi.count = 1;
            item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_splint.prefab");
            EditorUtility.SetDirty(item);
        }

        /// <summary>The Blender clips go into the animator's own list: clips added to an Animation by code are lost when the prefab is saved.</summary>
        public static void SetAnimalClips(AnimalAnimator animator, string fbxPath)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            var so = new SerializedObject(animator);
            var list = so.FindProperty("clips");
            list.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// A rigged Blender animal (#35, Animals/SK_&lt;kind&gt;.fbx): the skinned model under root, its clips on a legacy
        /// Animation and an AnimalAnimator that plays them. Returns a lookup giving a socket on a bone: an empty at the
        /// bone with the root's axes, so offsets written for the old rigid parts still fit.
        /// </summary>
        private static Func<string, Transform> AnimalRig(GameObject root, string kind, Material[] mats, float walkStride, float runStride, float deadHeight)
        {
            string fbxPath = $"{ModelDir}/Animals/SK_{kind}.fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) throw new Exception("[LastEmber] Missing Blender model " + fbxPath);
            var model = UnityEngine.Object.Instantiate(src, root.transform, false);
            model.name = "Model";
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.sharedMaterials = mats;
            var old = model.GetComponent<Animation>();
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var anim = model.AddComponent<Animation>();
            anim.playAutomatically = false;
            anim.cullingType = AnimationCullingType.BasedOnRenderers;
            var animator = root.AddComponent<AnimalAnimator>();
            SetAnimalClips(animator, fbxPath);
            BuildUtil.Set(animator, "anim", anim);
            BuildUtil.Set(animator, "walkStrideMeters", walkStride);
            BuildUtil.Set(animator, "runStrideMeters", runStride);
            BuildUtil.Set(animator, "deadColliderHeight", deadHeight);
            var bones = model.GetComponentsInChildren<Transform>(true);
            return name =>
            {
                var bone = bones.FirstOrDefault(t => t.name == name) ?? throw new Exception($"[LastEmber] No bone {name} in {fbxPath}");
                var socket = bone.Find(name + "_Socket");
                if (socket != null) return socket;
                socket = new GameObject(name + "_Socket").transform;
                socket.SetParent(bone, false);
                socket.rotation = root.transform.rotation;
                return socket;
            };
        }

        /// <summary>
        /// Prefab with a LODGroup from a Blender FBX whose children end in _LOD0, _LOD1, ...
        /// Only the meshes are taken; the prefab sits at the model origin (ground level in Blender).
        /// </summary>
        private static GameObject BlenderLodPrefab(string relFbx, string prefabPath, Material[] mats, float[] heights,
            bool shadowsOnLastLod, Action<GameObject, Bounds> collider) =>
            BlenderLodPrefab(relFbx, prefabPath, _ => mats, heights, shadowsOnLastLod, collider);

        /// <summary>Same, with materials chosen per LOD (a tree's billboard LOD has its own material).</summary>
        private static GameObject BlenderLodPrefab(string relFbx, string prefabPath, Func<int, Material[]> matsForLod, float[] heights,
            bool shadowsOnLastLod, Action<GameObject, Bounds> collider)
        {
            string fbxPath = $"{ModelDir}/{relFbx}";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) throw new Exception("[LastEmber] Missing Blender model " + fbxPath);
            string name = System.IO.Path.GetFileNameWithoutExtension(fbxPath);
            var filters = model.GetComponentsInChildren<MeshFilter>(true);
            var root = new GameObject(name);
            var lods = new List<Renderer[]>();
            Bounds lod0 = default;
            for (int l = 0; l < heights.Length; l++)
            {
                var src = filters.FirstOrDefault(f => f.name.EndsWith("_LOD" + l));
                if (src == null) break;
                bool last = l == heights.Length - 1;
                var go = BuildUtil.MeshObject($"{name}_LOD{l}", root.transform, src.sharedMesh, matsForLod(l), Vector3.zero,
                    src.transform.localRotation, !last || shadowsOnLastLod);
                go.transform.localScale = src.transform.localScale;
                lods.Add(new[] { go.GetComponent<Renderer>() });
                if (l == 0) lod0 = go.GetComponent<Renderer>().localBounds;
            }
            if (lods.Count == 0) throw new Exception("[LastEmber] No _LOD0 mesh in " + fbxPath);
            BuildUtil.AddLods(root, lods.ToArray(), heights.Take(lods.Count).ToArray());
            collider?.Invoke(root, lod0);
            return BuildUtil.SavePrefab(root, prefabPath);
        }
    }
}

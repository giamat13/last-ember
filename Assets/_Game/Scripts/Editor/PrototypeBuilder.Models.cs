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

        /// <summary>Material M_[bake] from T_[bake]_BaseColor (smoothness in alpha) and T_[bake]_Normal.</summary>
        private static Material BlenderMaterial(string bake, float bumpScale = 1f, bool cutout = false)
        {
            var col = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_{bake}_BaseColor.png");
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_{bake}_Normal.png");
            if (col == null) throw new Exception($"[LastEmber] Missing Blender texture T_{bake}_BaseColor.png");
            return BuildUtil.BakedMaterial($"{ModelMatDir}/M_{bake}.mat", col, nor, bumpScale, cutout);
        }

        private static Material HazelnutShellMaterial()
        {
            const string path = ModelMatDir + "/M_Hazelnut_Shell.mat";
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelTexDir + "/T_Hazelnut_BaseColor.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelTexDir + "/T_Hazelnut_Normal.png");
            if (color == null) throw new Exception("[LastEmber] Missing Hazelnut base-colour texture");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) mat = BuildUtil.SaveAsset(new Material(BuildUtil.Thing), path);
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

        /// <summary>Metres one loop of the walk and run clips covers (walk and run "stride" in Blender/tools/le_beasts_data.py).</summary>
        private static readonly Dictionary<string, (float walk, float run)> Strides = new()
        {
            { "Hare", (0.42f, 1.5f) }, { "Wolf", (1f, 2.4f) }, { "Bear", (1.3f, 2.8f) },
            { "Reindeer", (1.35f, 3.3f) }, { "Rhino", (1.6f, 2.9f) }, { "Smilodon", (1.25f, 3.2f) }, { "Mammoth", (2.1f, 3.4f) },
        };

        /// <summary>The wolf's eye from its head bone (WOLF_EYE in le_beasts_data.py): the night glow sits right on it. side: -1 left, 1 right.</summary>
        private static Vector3 WolfEye(float side) => new Vector3(side * 0.0365f, 0.0315f, 0.124f);

        private static void SetStrides(AnimalAnimator animator, string kind)
        {
            BuildUtil.Set(animator, "walkStrideMeters", Strides[kind].walk);
            BuildUtil.Set(animator, "runStrideMeters", Strides[kind].run);
        }

        /// <summary>
        /// A rigged Blender animal (#35, Animals/SK_&lt;kind&gt;.fbx): the skinned model under root, its clips on a legacy
        /// Animation and an AnimalAnimator that plays them. Returns a lookup giving a socket on a bone: an empty at the
        /// bone with the root's axes, so offsets written for the old rigid parts still fit.
        /// </summary>
        private static Func<string, Transform> AnimalRig(GameObject root, string kind, Material[] mats, float deadHeight)
        {
            string fbxPath = $"{ModelDir}/Animals/SK_{kind}.fbx";
            var model = AnimalModel(root.transform, kind, mats);
            var anim = model.GetComponent<Animation>();
            var animator = root.AddComponent<AnimalAnimator>();
            SetAnimalClips(animator, fbxPath);
            BuildUtil.Set(animator, "anim", anim);
            SetStrides(animator, kind);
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

        /// <summary>The loose locks of every animal (Blender/tools/le_beasts.py): grey hair, coloured by the points of the mesh.</summary>
        private static Material FurCards(string name = "Fur_Cards", Color? oneColour = null)
        {
            var m = new Material(BlenderMaterial("Fur_Cards", cutout: true));
            m.SetFloat("_PointTint", oneColour == null ? 1f : 0f);
            m.SetColor("_BaseColor", oneColour ?? Color.white);
            BuildUtil.Nature(m, $"{ModelMatDir}/M_{name}.mat");
            return BuildUtil.SaveAsset(m, $"{ModelMatDir}/M_{name}.mat");
        }

        /// <summary>
        /// The rigged model as "Model" under root, with a still Animation. mats: the coat, and the loose locks when the
        /// model has them. A mesh ending in _LOD1 is shown from farther away.
        /// </summary>
        private static GameObject AnimalModel(Transform root, string kind, Material[] mats)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/Animals/SK_{kind}.fbx");
            if (src == null) throw new Exception($"[LastEmber] Missing Blender model SK_{kind}.fbx");
            var model = UnityEngine.Object.Instantiate(src, root, false);
            model.name = "Model";
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in skins)
                r.sharedMaterials = Enumerable.Range(0, r.sharedMesh.subMeshCount).Select(i => i < mats.Length ? mats[i] : FurCards()).ToArray();
            var far = skins.FirstOrDefault(r => r.name.EndsWith("_LOD1"));
            if (far != null)
            {
                var lod = model.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(AnimalNearHeight, skins.Where(r => r != far).ToArray<Renderer>()), new LOD(AnimalGoneHeight, new Renderer[] { far }) });
                lod.RecalculateBounds();
            }
            var old = model.GetComponent<Animation>();
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var anim = model.AddComponent<Animation>();
            anim.playAutomatically = false;
            anim.cullingType = AnimationCullingType.BasedOnRenderers;
            return model;
        }

        private const float AnimalNearHeight = 0.12f, AnimalGoneHeight = 0.004f; // share of the screen height

        /// <summary>Gives the animals made earlier the models of today. What hangs on their bones (eyes, scars, weak spots) moves along.</summary>
        private static void RefreshAnimals()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir + "/Animals" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<AnimalAnimator>() == null) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                var old = root.transform.Find("Model");
                var skin = old.GetComponentsInChildren<SkinnedMeshRenderer>(true)[0];
                string fbx = AssetDatabase.GetAssetPath(skin.sharedMesh), kind = System.IO.Path.GetFileNameWithoutExtension(fbx).Substring(3);
                var coat = skin.sharedMaterials[0];
                if (coat.name == "M_" + kind) coat = BlenderMaterial(kind);
                var model = AnimalModel(root.transform, kind, coat.name == "M_WhiteMammoth" ? new[] { WhiteMammothFur(), WhiteMammothLocks() } : new[] { coat });
                var bones = model.GetComponentsInChildren<Transform>(true);
                foreach (var socket in old.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("_Socket")).ToArray())
                {
                    var bone = bones.First(t => t.name + "_Socket" == socket.name);
                    socket.SetParent(bone, false);
                    socket.position = bone.position;
                    socket.rotation = root.transform.rotation;
                }
                foreach (var eye in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Eye_L" || t.name == "Eye_R")) eye.localPosition = WolfEye(eye.name == "Eye_L" ? -1f : 1f);
                BuildUtil.SetLayerRecursive(model, old.gameObject.layer);
                model.transform.SetSiblingIndex(old.GetSiblingIndex());
                UnityEngine.Object.DestroyImmediate(old.gameObject);
                var animator = root.GetComponent<AnimalAnimator>();
                BuildUtil.Set(animator, "anim", model.GetComponent<Animation>());
                SetAnimalClips(animator, fbx);
                SetStrides(animator, kind);
                var scars = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Scar_")).ToArray();
                foreach (var scar in scars) UnityEngine.Object.DestroyImmediate(scar.gameObject);
                if (scars.Length > 0) AddScars(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Prefab with a LODGroup from a Blender FBX whose children end in _LOD0, _LOD1, ...
        /// Only the meshes are taken; the prefab sits at the model origin (ground level in Blender).
        /// </summary>
        private static GameObject BlenderLodPrefab(string relFbx, string prefabPath, Material[] mats, float[] heights,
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
                var go = BuildUtil.MeshObject($"{name}_LOD{l}", root.transform, src.sharedMesh, mats, Vector3.zero,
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

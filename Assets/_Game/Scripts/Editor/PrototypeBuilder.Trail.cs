using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>Trail marks: a stone pile (Blender/tools/le_cairn.py) and the quad that carvings in bark are drawn on.</summary>
    public static partial class PrototypeBuilder
    {
        private static void SetUpCairnRecipe(RecipeDefinition r)
        {
            r.drawShape = true;
            r.canTakeApart = true;
            r.tier = 1;
            r.idea = "Stones piled high stand out from far away. A pile could show the way back.";
        }

        private static GameObject BuildCairn() =>
            BlenderLodPrefab("Props/SM_Cairn.fbx", PrefabDir + "/Structures/PF_Cairn.prefab", new[] { BlenderMaterial("Cairn") },
                new[] { 0.12f, 0.04f, 0.008f }, false, (g, bounds) =>
                {
                    var c = g.AddComponent<BoxCollider>();
                    c.center = bounds.center;
                    c.size = Vector3.Scale(bounds.size, new Vector3(0.8f, 1f, 0.8f));
                    g.AddComponent<SurfaceTag>().stone = true;
                });

        /// <summary>The bark's shape near the ground (up to 3 m), from the LOD0 mesh's bark materials, for carvings.</summary>
        public static void AddBarkProfile(GameObject tree, string[] matNames)
        {
            var mf = System.Array.Find(tree.GetComponentsInChildren<MeshFilter>(), f => f.name.EndsWith("_LOD0"));
            if (mf == null) return;
            var mesh = mf.sharedMesh;
            var toTree = tree.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var verts = System.Array.ConvertAll(mesh.vertices, v => toTree.MultiplyPoint3x4(v));
            var bark = new List<int>();
            for (int sm = 0; sm < mesh.subMeshCount && sm < matNames.Length; sm++)
                if (matNames[sm].StartsWith("Bark_")) bark.AddRange(mesh.GetTriangles(sm));
            var p = tree.GetComponent<BarkProfile>() ?? tree.AddComponent<BarkProfile>();
            p.radius = BarkProfile.Bake(verts, bark, p.angles, p.step, 3f, 0.8f);
        }

        /// <summary>For script run: bark profiles onto the existing tree prefabs only.</summary>
        public static string AddBarkProfilesOnly()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var (key, mats, _, _) in TreeModels)
            {
                string path = $"{PrefabDir}/World/PF_Tree_{key}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                AddBarkProfile(root, mats);
                var p = root.GetComponent<BarkProfile>();
                sb.Append($"{key}: r@1.5m={p.RadiusAt(0f, 1.5f):F3}/{p.RadiusAt(Mathf.PI, 1.5f):F3} ");
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            return sb.ToString();
        }

        /// <summary>For -executeMethod / script run: only the trail-mark assets, without rebuilding the whole prototype.</summary>
        public static void BuildTrailMarksOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var stone = db.items.Find(i => i != null && i.id == "stone");
            var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_cairn.asset");
            r.id = "cairn"; r.displayName = "Stone pile"; r.craftSeconds = 0f; r.output = null; r.outputCount = 1;
            r.ingredients = new List<ItemAmount> { new ItemAmount { item = stone, count = 5 } };
            r.tools = new List<ItemDefinition>(); r.prerequisites = new List<string>();
            // certain: stones in the bag bring it within minutes (any stone counts, see IdeaSystem)
            r.certain = true; r.delayMinutes = 3f; r.deadlineHours = 4f; r.sleepFactor = 1f; r.chance = 0.3f;
            r.cues = new List<IdeaCue> { new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true) };
            SetUpCairnRecipe(r);
            r.buildPrefab = BuildCairn();
            EditorUtility.SetDirty(r);
            if (!db.recipes.Contains(r)) db.recipes.Add(r);
            EditorUtility.SetDirty(db);
            db.Progress.carvingPrefab = BuildCarving();
            EditorUtility.SetDirty(db.Progress);
            AssetDatabase.SaveAssets();
        }
    }
}

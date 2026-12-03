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

        /// <summary>For -executeMethod / script run: only the trail-mark assets, without rebuilding the whole prototype.</summary>
        public static void BuildTrailMarksOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var stone = db.items.Find(i => i != null && i.id == "stone");
            var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_cairn.asset");
            r.id = "cairn"; r.displayName = "Stone pile"; r.craftSeconds = 0f; r.output = null; r.outputCount = 1;
            r.ingredients = new List<ItemAmount> { new ItemAmount { item = stone, count = 5 } };
            r.tools = new List<ItemDefinition>(); r.prerequisites = new List<string>();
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

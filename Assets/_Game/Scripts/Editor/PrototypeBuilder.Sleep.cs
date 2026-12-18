using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>Sleep: the fur bed (Blender/tools/le_bed.py) and its recipe (#50).</summary>
    public static partial class PrototypeBuilder
    {
        private static void SetUpFurBedRecipe(RecipeDefinition r, ItemDefinition hide, ItemDefinition grass)
        {
            r.id = "fur_bed"; r.displayName = "Fur bed"; r.craftSeconds = 0f; r.output = null; r.outputCount = 1;
            r.ingredients = new List<ItemAmount> { new ItemAmount(hide, 2, true), new ItemAmount(grass, 8) };
            r.tools = new List<ItemDefinition>(); r.prerequisites = new List<string>();
            r.tier = 2;
            r.canTakeApart = true;
            r.idea = "A heap of dry grass under a hide keeps the cold ground away. You could sleep there.";
            // certain: a cold night with a hide and grass in the bag always brings it
            r.certain = true; r.delayMinutes = 10f; r.deadlineHours = 24f; r.sleepFactor = 1f; r.chance = 0.3f;
            r.cues = new List<IdeaCue>
            {
                new IdeaCue(CueType.ColdNight, true), new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true)
            };
        }

        private static GameObject BuildFurBed() =>
            BlenderLodPrefab("Props/SM_FurBed.fbx", PrefabDir + "/Structures/PF_FurBed.prefab", new[] { BlenderMaterial("FurBed") },
                new[] { 0.1f, 0.03f, 0.006f }, false, (g, bounds) =>
                {
                    var c = g.AddComponent<BoxCollider>();
                    c.center = bounds.center;
                    c.size = Vector3.Scale(bounds.size, new Vector3(0.9f, 1f, 0.9f));
                    g.AddComponent<FurBed>();
                });

        /// <summary>For -executeMethod / script run: only the fur bed assets, without rebuilding the whole prototype.</summary>
        public static void BuildSleepOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_fur_bed.asset");
            SetUpFurBedRecipe(r, db.items.Find(i => i != null && i.id == "hide"), db.items.Find(i => i != null && i.id == "grass"));
            r.buildPrefab = BuildFurBed();
            EditorUtility.SetDirty(r);
            if (!db.recipes.Contains(r)) db.recipes.Add(r);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }
    }
}

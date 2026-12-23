using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>The fire drill (#39): a bow, a spindle and a hearth board.</summary>
    public static partial class PrototypeBuilder
    {
        public static void BuildDrillOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition Get(string id) => db.items.Find(i => i != null && i.id == id);
            var drill = BuildUtil.LoadOrCreate<ItemDefinition>(DataDir + "/Items/Item_fire_drill.asset");
            drill.id = "fire_drill"; drill.displayName = "Fire drill"; drill.category = ItemCategory.Tool;
            drill.weightKg = 0.5f; drill.maxStack = 1; drill.durability = 15; drill.damage = 3f;
            drill.iconColor = new Color(0.55f, 0.4f, 0.25f);
            drill.description = "A bow, a spindle and a dry board. With tinder in the bag, work it at a cold fire.";

            var go = new GameObject("PF_Item_fire_drill");
            var part = BlenderPart("Items/SM_Item_FireDrill.fbx", "SM_Item_FireDrill", "Mesh", go.transform, new[] { BlenderMaterial("Item_FireDrill") }, false);
            var bounds = LocalBounds(part);
            var c = go.AddComponent<BoxCollider>();
            c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var wi = go.AddComponent<WorldItem>();
            wi.item = drill; wi.count = 1;
            drill.worldPrefab = BuildUtil.SavePrefab(go, PrefabDir + "/Items/PF_Item_fire_drill.prefab");
            Debug.Log($"[LastEmber] fire_drill size {bounds.size.ToString("F3")}");
            if (!db.items.Contains(drill)) db.items.Add(drill);

            var recipe = BuildUtil.LoadOrCreate<RecipeDefinition>(DataDir + "/Recipes/Recipe_fire_drill.asset");
            recipe.id = drill.id; recipe.displayName = drill.displayName; recipe.tier = 3; recipe.output = drill; recipe.outputCount = 1;
            recipe.craftSeconds = 12f;
            recipe.ingredients = new List<ItemAmount> { new ItemAmount(Get("stick"), 2), new ItemAmount(Get("rope"), 1) };
            recipe.prerequisites = new List<string> { "rope" };
            recipe.idea = "A cord on a bent stick would spin wood on wood far faster than my palms can.";
            recipe.certain = true; recipe.delayMinutes = 5f; recipe.deadlineHours = 24f;
            recipe.cues = new List<IdeaCue> { new IdeaCue(CueType.RubStick, false), new IdeaCue(CueType.Combine, true) };
            recipe.motion = WorkMotion.Wrap;
            if (!db.recipes.Contains(recipe)) db.recipes.Add(recipe);
            EditorUtility.SetDirty(recipe);
            ItemIconBaker.Bake(drill);
            EditorUtility.SetDirty(drill);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }
    }
}

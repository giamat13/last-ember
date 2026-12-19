using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    public static partial class PrototypeBuilder
    {
        private static void BuildKnifeData(Build b)
        {
            var knife = BuildUtil.LoadOrCreate<ItemDefinition>(DataDir + "/Items/Item_stone_knife.asset");
            knife.id = "stone_knife";
            knife.displayName = "Stone knife";
            knife.category = ItemCategory.Tool;
            knife.weightKg = 0.35f;
            knife.maxStack = 1;
            knife.iconColor = new Color(0.27f, 0.25f, 0.22f);
            knife.toolType = ToolType.Knife;
            knife.damage = 15f;
            knife.reach = 1.25f;
            knife.durability = 65;
            b.items[knife.id] = knife;
            EditorUtility.SetDirty(knife);

            var recipe = BuildUtil.LoadOrCreate<RecipeDefinition>(DataDir + "/Recipes/Recipe_stone_knife.asset");
            recipe.id = knife.id;
            recipe.displayName = knife.displayName;
            recipe.tier = 4;
            recipe.output = knife;
            recipe.outputCount = 1;
            recipe.craftSeconds = 15f;
            recipe.ingredients = new List<ItemAmount> { new ItemAmount(b.items["sharp_stone"], 1), new ItemAmount(b.items["stick"], 1), new ItemAmount(b.items["string"], 1) };
            recipe.prerequisites = new List<string> { "sharp_stone" };
            recipe.idea = "A sharp flint blade bound to a short wooden grip would cut hide cleanly.";
            recipe.chance = 0.4f;
            recipe.delayMinutes = 15f;
            recipe.deadlineHours = 48f;
            recipe.sleepFactor = 0.5f;
            recipe.cues = new List<IdeaCue> { new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true) };
            recipe.motion = WorkMotion.Wrap;
            b.recipes[recipe.id] = recipe;
            EditorUtility.SetDirty(recipe);
        }

        private static void BuildKnifePrefab(ItemDefinition knife)
        {
            var root = new GameObject("PF_Item_stone_knife");
            var mesh = BlenderPart("Items/SM_Item_StoneKnife.fbx", "SM_Item_StoneKnife", "Mesh", root.transform, new[] { BlenderMaterial("Item_StoneKnife") }, false);
            var bounds = LocalBounds(mesh);
            var collider = root.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var item = root.AddComponent<WorldItem>();
            item.item = knife;
            item.count = 1;
            knife.worldPrefab = BuildUtil.SavePrefab(root, PrefabDir + "/Items/PF_Item_stone_knife.prefab");
            EditorUtility.SetDirty(knife);
        }

        public static void BuildKnifeOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var b = new Build { db = db };
            foreach (var item in db.items) if (item != null) b.items[item.id] = item;
            BuildKnifeData(b);
            var knife = b.items["stone_knife"];
            var recipe = b.recipes[knife.id];
            BuildKnifePrefab(knife);
            if (!db.items.Contains(knife)) db.items.Add(knife);
            if (!db.recipes.Contains(recipe)) db.recipes.Add(recipe);
            ItemIconBaker.Bake(knife);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }
    }
}

using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>Flint (#104): a nodule found by water and in the mountains, and the long-lasting blade knapped from it.</summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Adds flint to the built game (items, prefabs, recipe, world) without a full rebuild.</summary>
        public static void BuildFlintOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition Item(string id, string name, ItemCategory cat, float kg, int stack, string model, string bake, Color icon)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = cat; it.weightKg = kg; it.maxStack = stack; it.iconColor = icon; it.damage = 4f;
                var go = new GameObject("PF_Item_" + id);
                var part = BlenderPart($"Items/{model}.fbx", model, "Mesh", go.transform, new[] { BlenderMaterial(bake) }, false);
                var bounds = LocalBounds(part);
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<WorldItem>();
                wi.item = it; wi.count = 1;
                it.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{id}.prefab");
                if (!db.items.Contains(it)) db.items.Add(it);
                Debug.Log($"[LastEmber] {id} size {bounds.size.ToString("F3")}");
                return it;
            }
            var flint = Item("flint", "Flint", ItemCategory.Material, 0.35f, 10, "SM_Item_Flint", "Item_Flint", new Color(0.2f, 0.18f, 0.16f));
            var blade = Item("flint_blade", "Flint blade", ItemCategory.Tool, 0.15f, 1, "SM_Item_FlintBlade", "Item_FlintBlade", new Color(0.24f, 0.2f, 0.17f));
            blade.toolType = ToolType.SharpStone; blade.damage = 10f; blade.reach = 1.4f; blade.durability = 80; blade.knapped = true;

            var sharp = db.items.Find(i => i != null && i.id == "sharp_stone");
            var recipe = BuildUtil.LoadOrCreate<RecipeDefinition>(DataDir + "/Recipes/Recipe_flint_blade.asset");
            recipe.id = blade.id; recipe.displayName = blade.displayName; recipe.tier = 1; recipe.output = blade; recipe.outputCount = 1;
            recipe.craftSeconds = 8f; recipe.ingredients = new List<ItemAmount> { new ItemAmount(flint, 2) };
            recipe.prerequisites = new List<string> { "sharp_stone" };
            recipe.idea = "This dark stone breaks clean. Struck with care it would give a long edge that lasts.";
            recipe.certain = true; recipe.delayMinutes = 5f; recipe.deadlineHours = 24f;
            recipe.cues = new List<IdeaCue> { new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true) };
            recipe.motion = db.recipes.Find(r => r != null && r.id == "sharp_stone").motion;
            recipe.pieces = db.recipes.Find(r => r != null && r.id == "sharp_stone").pieces;
            if (!db.recipes.Contains(recipe)) db.recipes.Add(recipe);
            EditorUtility.SetDirty(recipe);

            // wherever a sharp stone is an ingredient, a flint blade does too
            foreach (var r in db.recipes)
                for (int i = 0; r != null && i < r.ingredients.Count; i++)
                {
                    if (r.ingredients[i].item != sharp) continue;
                    var a = r.ingredients[i]; a.alt = blade; r.ingredients[i] = a;
                    EditorUtility.SetDirty(r);
                }

            var world = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            world.flintPrefab = flint.worldPrefab;
            EditorUtility.SetDirty(world);
            foreach (var it in new[] { flint, blade }) { ItemIconBaker.Bake(it); EditorUtility.SetDirty(it); }
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Clothes (#43, #110): sewn from hide and fur with a bone needle. Insulation: hide +6, fur +12, double fur +16, hat +4 (top 20 °C).
    /// Placeholder look: the hide model in each piece's colour, until real clothes are modelled.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        private struct ClothesSpec
        {
            public string id, name, idea;
            public ClothingSlot slot;
            public float insulation, kg, seconds, scale;
            public Color color;
            public (string item, int count)[] ingredients;
        }

        private static readonly ClothesSpec[] Clothes =
        {
            new ClothesSpec { id = "hide_tunic", name = "Hide tunic", slot = ClothingSlot.Body, insulation = 6f, kg = 1.5f, seconds = 20f, scale = 1.1f, color = new Color(0.5f, 0.4f, 0.28f),
                idea = "Hides pierced with the awl and sewn together with sinew would hang from the shoulders and keep the wind off.",
                ingredients = new[] { ("hide", 3), ("sinew", 2) } },
            new ClothesSpec { id = "fur_coat", name = "Fur coat", slot = ClothingSlot.Body, insulation = 12f, kg = 3f, seconds = 30f, scale = 1.5f, color = new Color(0.4f, 0.28f, 0.18f),
                idea = "The thick fur of a bear, sewn over a hide, would hold the heat of the body against the worst cold.",
                ingredients = new[] { ("bear_fur", 1), ("hide", 2), ("sinew", 3) } },
            new ClothesSpec { id = "double_fur_coat", name = "Double fur coat", slot = ClothingSlot.Body, insulation = 16f, kg = 5f, seconds = 45f, scale = 1.7f, color = new Color(0.3f, 0.2f, 0.13f),
                idea = "Two furs, one turned in and one turned out, would be warmer than any coat so far.",
                ingredients = new[] { ("bear_fur", 2), ("hide", 3), ("sinew", 4) } },
            new ClothesSpec { id = "hide_hat", name = "Hide hat", slot = ClothingSlot.Head, insulation = 4f, kg = 0.4f, seconds = 12f, scale = 0.6f, color = new Color(0.52f, 0.42f, 0.3f),
                idea = "A cap of hide sewn round the head would keep in the heat that leaves through the scalp.",
                ingredients = new[] { ("hide", 1), ("sinew", 1) } },
        };

        /// <summary>Data step: the clothing items (so the item database lists them).</summary>
        private static void BuildClothesItems(Build b)
        {
            foreach (var c in Clothes)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{c.id}.asset");
                it.id = c.id; it.displayName = c.name; it.category = ItemCategory.Clothing;
                it.weightKg = c.kg; it.maxStack = 1; it.iconColor = c.color; it.heldPosition = Vector3.zero;
                it.clothingSlot = c.slot; it.insulationC = c.insulation;
                it.description = "Worn from the bag: it keeps " + c.insulation.ToString("0.#") + " °C of cold off you. Soaked, it keeps only half. One piece for the body, one for the head.";
                EditorUtility.SetDirty(it);
                b.items[c.id] = it;
            }
        }

        /// <summary>Item step: the clothes lying on the ground (the hide model in each colour).</summary>
        private static void BuildClothesItemPrefabs(Build b)
        {
            foreach (var c in Clothes)
            {
                var item = b.items[c.id];
                var go = new GameObject("PF_Item_" + c.id);
                var part = BlenderPart("Items/SM_Item_Hide.fbx", "SM_Item_Hide", "Mesh", go.transform,
                    new[] { Tinted("Item_Hide", "Item_" + c.id, c.color) }, false);
                part.transform.localScale *= c.scale;
                var bounds = LocalBounds(part);
                var col = go.AddComponent<BoxCollider>();
                col.center = bounds.center; col.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<LastEmber.World.WorldItem>();
                wi.item = item; wi.count = 1;
                item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{c.id}.prefab");
                EditorUtility.SetDirty(item);
            }
        }

        /// <summary>Sewn with the bone needle; the idea comes on a cold night with the hides in the bag.</summary>
        private static void ConfigureClothesRecipe(RecipeDefinition r, ClothesSpec c, Dictionary<string, ItemDefinition> items)
        {
            r.id = c.id; r.displayName = c.name; r.craftSeconds = c.seconds; r.output = items[c.id]; r.outputCount = 1;
            r.ingredients = c.ingredients.Select(x => new ItemAmount(items[x.item], x.count)).ToList();
            r.tools = new List<ItemDefinition> { items["bone_needle"] };
            r.prerequisites = new List<string> { "bone_needle" };
            r.tier = 4; r.idea = c.idea;
            r.certain = false; r.chance = 0.4f; r.delayMinutes = 20f; r.deadlineHours = 48f; r.sleepFactor = 0.5f;
            r.cues = new List<IdeaCue> { new IdeaCue(CueType.ColdNight, true), new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true) };
            EditorUtility.SetDirty(r);
        }

        /// <summary>For -executeMethod: only the clothes and the skin flags (#43, #110, #53), without rebuilding the whole prototype.</summary>
        public static void BuildClothesOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var b = new Build { db = db };
            foreach (var it in db.items.Where(i => i != null)) b.items[it.id] = it;
            foreach (var id in new[] { "hide", "bear_fur", "white_hide" })
                if (b.items.TryGetValue(id, out var skin)) { skin.isSkin = true; EditorUtility.SetDirty(skin); }
            BuildClothesItems(b);
            BuildClothesItemPrefabs(b);
            foreach (var c in Clothes)
            {
                var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{c.id}.asset");
                ConfigureClothesRecipe(r, c, b.items);
                if (!db.recipes.Contains(r)) db.recipes.Add(r);
                if (!db.items.Contains(b.items[c.id])) db.items.Add(b.items[c.id]);
                ItemIconBaker.Bake(b.items[c.id]);
            }
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }
    }
}

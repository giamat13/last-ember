using System.Collections.Generic;
using System.Linq;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>Jewellery (#84): shells from the shore, predator teeth, and the necklaces made of them (Blender/tools/le_jewelry.py).</summary>
    public static partial class PrototypeBuilder
    {
        private static ItemDefinition Tooth => AssetDatabase.LoadAssetAtPath<ItemDefinition>(DataDir + "/Items/Item_tooth.asset");

        /// <summary>Adds the jewellery to the built game without a full rebuild.</summary>
        public static void BuildJewelryOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition Item(string id, string name, string model, ItemCategory cat, float kg, int stack, float gift, Color icon)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = cat; it.weightKg = kg; it.maxStack = stack; it.iconColor = icon;
                it.giftTrust = gift; it.clothingSlot = gift > 0f ? ClothingSlot.Neck : ClothingSlot.None; // you can wear one too
                var go = new GameObject("PF_Item_" + id);
                var part = BlenderPart($"Items/SM_Item_{model}.fbx", "SM_Item_" + model, "Mesh", go.transform, new[] { BlenderMaterial("Item_" + model) }, false);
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
            var shell = Item("shell", "Shell", "Shell", ItemCategory.Material, 0.02f, 30, 0f, new Color(0.3f, 0.23f, 0.2f));
            var tooth = Item("tooth", "Predator tooth", "Tooth", ItemCategory.Material, 0.02f, 30, 0f, new Color(0.86f, 0.8f, 0.66f));
            var shells = Item("shell_necklace", "Shell necklace", "ShellNecklace", ItemCategory.Material, 0.12f, 1, 6f, new Color(0.42f, 0.3f, 0.24f));
            var teeth = Item("tooth_necklace", "Tooth necklace", "ToothNecklace", ItemCategory.Material, 0.15f, 1, 12f, new Color(0.9f, 0.85f, 0.7f));

            var sharp = db.recipes.Find(r => r != null && r.id == "sharp_stone");
            var str = db.items.Find(i => i != null && i.id == "string");
            var awl = db.items.Find(i => i != null && i.id == "bone_awl");
            var fang = db.items.Find(i => i != null && i.id == "sabre_fang");
            void Recipe(ItemDefinition output, ItemAmount main, string idea)
            {
                var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{output.id}.asset");
                r.id = output.id; r.displayName = output.displayName; r.tier = 2; r.output = output; r.outputCount = 1;
                r.craftSeconds = 20f; r.ingredients = new List<ItemAmount> { main, new ItemAmount(str, 1) };
                r.tools = new List<ItemDefinition> { awl };
                r.prerequisites = new List<string> { "bone_awl" };
                r.idea = idea;
                r.certain = true; r.delayMinutes = 10f; r.deadlineHours = 48f;
                r.cues = new List<IdeaCue> { new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true) };
                r.motion = sharp.motion; r.pieces = sharp.pieces;
                if (!db.recipes.Contains(r)) db.recipes.Add(r);
                EditorUtility.SetDirty(r);
            }
            Recipe(shells, new ItemAmount(shell, 6), "Holes bored through these shells, and a string: something lovely to wear.");
            var mainTeeth = new ItemAmount(tooth, 5); mainTeeth.alt = fang;
            Recipe(teeth, mainTeeth, "The teeth of hunters on a string. Whoever wears them is someone.");

            foreach (var (animal, count) in new[] { ("Wolf", 2), ("Bear", 3) })
            {
                var d = AssetDatabase.LoadAssetAtPath<AnimalDefinition>($"{DataDir}/Animals/Animal_{animal}.asset");
                d.drops = d.drops.Where(x => x.item != tooth).Append(new ItemAmount { item = tooth, count = count }).ToArray();
                EditorUtility.SetDirty(d);
            }

            var world = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            world.shellPrefab = shell.worldPrefab;
            EditorUtility.SetDirty(world);
            foreach (var it in new[] { shell, tooth, shells, teeth }) { ItemIconBaker.Bake(it); EditorUtility.SetDirty(it); }
            EditorUtility.SetDirty(db);
            TextTable.Export();
            AssetDatabase.SaveAssets();
        }
    }
}

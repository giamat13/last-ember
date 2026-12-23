using UnityEditor;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>The willow of the river banks (#33) and its bark.</summary>
    public static partial class PrototypeBuilder
    {
        private static void BuildWillowBark(Build b)
        {
            var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_willow_bark.asset");
            it.id = "willow_bark"; it.displayName = "Willow bark"; it.category = ItemCategory.Material; it.weightKg = 0.03f; it.maxStack = 20;
            it.iconColor = new Color(0.45f, 0.4f, 0.32f); it.damage = 0f; it.fuelMinutes = 4f;
            b.items[it.id] = it;
            EditorUtility.SetDirty(it);
        }

        private static void BuildWillowBarkPrefab(Build b)
        {
            var it = b.items["willow_bark"];
            it.worldPrefab = BuildCupPrefab(it, "SM_Item_WillowBark");
            EditorUtility.SetDirty(it);
        }

        /// <summary>Adds the willow to the built game without a full rebuild.</summary>
        public static void BuildWillowOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var b = new Build { db = db };
            BuildWillowBark(b);
            BuildWillowBarkPrefab(b);
            var bark = b.items["willow_bark"];
            if (!db.items.Contains(bark)) db.items.Add(bark);
            ItemIconBaker.Bake(bark);
            EditorUtility.SetDirty(bark); EditorUtility.SetDirty(db);
            BuildTeaSettings(id => db.items.Find(i => i != null && i.id == id));
            var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            s.treePrefabs = BuildTrees(b);
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            FarTreeBaker.Bake();
        }
    }
}

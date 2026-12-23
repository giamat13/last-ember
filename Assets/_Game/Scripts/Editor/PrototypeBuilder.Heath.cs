using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;

namespace LastEmber.EditorTools
{
    /// <summary>Adds heather and juniper (#99) to the built game without a full rebuild.</summary>
    public static partial class PrototypeBuilder
    {
        // biome asset, juniper, heather: how many grow there (multiplies the per-chunk counts)
        private static readonly (string biome, float juniper, float heather)[] Heath =
        {
            ("Bog", 0f, 0.8f), ("Forest", 0.3f, 0.3f), ("ForestSteppe", 1f, 0.6f), ("Lake", 0.1f, 0.2f),
            ("Mountains", 0.6f, 0.5f), ("River", 0f, 0f), ("Steppe", 0.5f, 0.3f), ("Tundra", 0.3f, 1.2f),
        };

        public static void BuildHeathOnly()
        {
            foreach (var h in Heath)
            {
                var biome = AssetDatabase.LoadAssetAtPath<BiomeDefinition>($"{DataDir}/World/BIO_{h.biome}.asset");
                biome.juniper = h.juniper; biome.heather = h.heather;
                EditorUtility.SetDirty(biome);
            }
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var b = new Build { db = db };
            foreach (var it in db.items) if (it != null) b.items[it.id] = it;
            BuildFruitItems(b);
            BuildBogItems(b);
            BuildFruitItemPrefabs(b);
            BuildBogItemPrefabs(b);
            foreach (var id in new[] { "heather", "juniper_berries" })
            {
                if (!db.items.Contains(b.items[id])) db.items.Add(b.items[id]);
                ItemIconBaker.Bake(b.items[id]);
                EditorUtility.SetDirty(b.items[id]);
            }
            EditorUtility.SetDirty(db);
            var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            BuildFruitPlants(b, s);
            BuildBogPlants(b, s);
            EditorUtility.SetDirty(s);
            BuildTeaSettings(id => db.items.Find(i => i != null && i.id == id));
            AssetDatabase.SaveAssets();
        }
    }
}

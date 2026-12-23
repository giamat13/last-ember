using UnityEditor;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Bog and meadow plants from Blender (Blender/tools/le_bog.py): cattail (roots are food) and three flowers to pick,
    /// all plants that grew at the end of the Ice Age.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        private static readonly (string kind, string id, string name, Color icon)[] Flowers =
        {
            ("Yarrow", "yarrow", "Yarrow", new Color(0.88f, 0.86f, 0.78f)),
            ("Dryas", "mountain_avens", "Mountain avens", new Color(0.93f, 0.92f, 0.86f)),
            ("Marigold", "marsh_marigold", "Marsh marigold", new Color(0.95f, 0.72f, 0.05f)),
        };

        /// <summary>Data step: the cattail root and the picked flowers.</summary>
        private static void BuildBogItems(Build b)
        {
            ItemDefinition Item(string id, string name, ItemCategory cat, float kg, int stack, Color icon)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = cat; it.weightKg = kg; it.maxStack = stack; it.iconColor = icon;
                it.heldPosition = Vector3.zero; it.damage = 1f;
                b.items[id] = it;
                return it;
            }
            // starchy rhizome, eaten raw or roasted; keeps a few days
            var root = Item("cattail_root", "Cattail root", ItemCategory.Food, 0.15f, 20, new Color(0.62f, 0.55f, 0.4f));
            root.hungerRestore = 7f; root.thirstRestore = 1f; root.spoilDays = 4f;
            // dug out of open ground (#106)
            var wild = Item("wild_root", "Wild root", ItemCategory.Food, 0.15f, 20, new Color(0.5f, 0.36f, 0.24f));
            wild.hungerRestore = 8f; wild.spoilDays = 10f; EditorUtility.SetDirty(wild);
            // yarrow was chewed for wounds: a little health, no food
            var yarrow = Item("yarrow", "Yarrow", ItemCategory.Food, 0.02f, 30, Flowers[0].icon);
            yarrow.healthChange = 5f; yarrow.spoilDays = 3f; yarrow.treatsWounds = yarrow.curesInfection = true;
            // broad-leaved plantain: crushed leaves on a fresh wound, too weak for an infection
            var plantain = Item("plantain", "Plantain", ItemCategory.Food, 0.02f, 30, new Color(0.3f, 0.48f, 0.18f));
            plantain.healthChange = 2f; plantain.spoilDays = 3f; plantain.treatsWounds = true;
            // heather keeps well once picked; for tea (#99)
            Item("heather", "Heather", ItemCategory.Material, 0.02f, 30, new Color(0.56f, 0.3f, 0.52f)).spoilDays = 10f;
            Item("mountain_avens", "Mountain avens", ItemCategory.Material, 0.01f, 30, Flowers[1].icon).spoilDays = 3f;
            // marsh marigold is poisonous raw: not food
            Item("marsh_marigold", "Marsh marigold", ItemCategory.Material, 0.02f, 30, Flowers[2].icon).spoilDays = 3f;
            BuildMushroomItems(b);
        }

        /// <summary>Item step: the root and the flower bunches lying on the ground.</summary>
        private static void BuildBogItemPrefabs(Build b)
        {
            void Make(string id, string model, string bake)
            {
                var item = b.items[id];
                var go = new GameObject("PF_Item_" + id);
                var part = BlenderPart($"Items/{model}.fbx", model, "Mesh", go.transform, new[] { BlenderMaterial(bake) }, false);
                var bounds = LocalBounds(part);
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<WorldItem>();
                wi.item = item; wi.count = 1;
                item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{id}.prefab");
                EditorUtility.SetDirty(item);
            }
            Make("cattail_root", "SM_Item_CattailRoot", "Cattail");
            Make("wild_root", "SM_Item_WildRoot", "WildRoot");
            foreach (var f in Flowers) Make(f.id, "SM_Item_Flower_" + f.kind, "Flower_" + f.kind);
            Make("plantain", "SM_Item_Flower_Plantain", "Flower_Plantain");
            Make("heather", "SM_Item_Flower_Heather", "Flower_Heather");
            BuildMushroomItemPrefabs(b);
        }

        /// <summary>Adds the wild root to the built game without a full rebuild.</summary>
        public static void BuildWildRootOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var item = BuildUtil.LoadOrCreate<ItemDefinition>(DataDir + "/Items/Item_wild_root.asset");
            item.id = "wild_root"; item.displayName = "Wild root"; item.category = ItemCategory.Food; item.weightKg = 0.15f; item.maxStack = 20;
            item.iconColor = new Color(0.5f, 0.36f, 0.24f); item.damage = 1f; item.hungerRestore = 8f; item.spoilDays = 10f;
            var go = new GameObject("PF_Item_wild_root");
            var part = BlenderPart("Items/SM_Item_WildRoot.fbx", "SM_Item_WildRoot", "Mesh", go.transform, new[] { BlenderMaterial("WildRoot") }, false);
            var bounds = LocalBounds(part);
            var c = go.AddComponent<BoxCollider>();
            c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var wi = go.AddComponent<WorldItem>();
            wi.item = item; wi.count = 1;
            item.worldPrefab = BuildUtil.SavePrefab(go, PrefabDir + "/Items/PF_Item_wild_root.prefab");
            if (!db.items.Contains(item)) db.items.Add(item);
            ItemIconBaker.Bake(item);
            EditorUtility.SetDirty(item);
            EditorUtility.SetDirty(db);
            BuildTeaOnly();
        }

        /// <summary>World step: cattail and flower prefabs into the world settings.</summary>
        private static void BuildBogPlants(Build b, WorldGenSettings s)
        {
            s.cattailPrefab = Cattail(b);
            // flowers first, then the mushrooms: the order is the variant number saved in the world (never reorder)
            int n = Flowers.Length + Mushrooms.Length + 2; // plantain, then heather, came after the mushrooms
            s.flowerPrefabs = new GameObject[n];
            s.flowerHabitats = new FlowerHabitat[n];
            for (int i = 0; i < Flowers.Length; i++)
            {
                s.flowerPrefabs[i] = Flower(b, Flowers[i].kind, Flowers[i].id, Flowers[i].name);
                s.flowerHabitats[i] = i == 2 ? FlowerHabitat.Wet : FlowerHabitat.Dry;
            }
            for (int i = 0; i < Mushrooms.Length; i++)
            {
                var m = Mushrooms[i];
                s.flowerPrefabs[Flowers.Length + i] = Flower(b, m.kind, m.id, m.unknown, 1, 3);
                s.flowerHabitats[Flowers.Length + i] = m.meadow ? FlowerHabitat.Meadow : FlowerHabitat.UnderTrees;
            }
            var plantain = Flower(b, "Plantain", "plantain", "Plantain", 1, 3);
            plantain.GetComponent<Harvestable>().onlySummerAutumn = false;
            s.flowerPrefabs[n - 2] = PrefabUtility.SavePrefabAsset(plantain);
            s.flowerHabitats[n - 2] = FlowerHabitat.Meadow;
            s.flowerPrefabs[n - 1] = Flower(b, "Heather", "heather", "Heather");
            s.flowerHabitats[n - 1] = FlowerHabitat.Heath;
            EditorUtility.SetDirty(s);
        }

        /// <summary>Walk-through cattail clump; dig up roots with E. Roots grow back slowly.</summary>
        private static GameObject Cattail(Build b)
        {
            const string fbx = "Plants/SM_Cattail.fbx";
            var root = new GameObject("PF_Cattail");
            var mats = new[] { WildMaterial("Cattail", 0.25f) };
            var lods = new Renderer[3][];
            for (int l = 0; l < 3; l++)
                lods[l] = new[] { BlenderPart(fbx, $"_LOD{l}", $"SM_Cattail_LOD{l}", root.transform, mats, l == 0).GetComponent<Renderer>() };
            BuildUtil.AddLods(root, lods, new[] { 0.12f, 0.04f, 0.01f });
            var col = root.AddComponent<CapsuleCollider>();
            col.isTrigger = true; col.center = new Vector3(0f, 0.8f, 0f); col.radius = 0.5f; col.height = 1.6f;
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = "Cattail"; hv.gives = b.items["cattail_root"]; hv.minAmount = 1; hv.maxAmount = 3;
            hv.harvestsBeforeEmpty = 2; hv.regrowDays = 5f; hv.onlySummerAutumn = false; hv.holdSeconds = 1.6f;
            hv.digTool = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_digging_stick.asset");
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_Cattail.prefab");
        }

        /// <summary>A flower clump: the plant stays, the blooms go when picked and come back after some days (summer and autumn).</summary>
        private static GameObject Flower(Build b, string kind, string itemId, string name, int min = 2, int max = 4)
        {
            string fbx = $"Plants/SM_Flower_{kind}.fbx";
            var root = new GameObject("PF_Flower_" + kind);
            // mushrooms do not bend in the wind and are not leaves
            bool mushroom = System.Array.Exists(Mushrooms, m => m.kind == kind);
            var mats = new[] { mushroom ? BlenderMaterial("Flower_" + kind) : WildMaterial("Flower_" + kind, 0.05f) };
            var bloom = BuildUtil.Child("Bloom", root.transform, Vector3.zero);
            var lods = new Renderer[3][];
            for (int l = 0; l < 3; l++)
                lods[l] = new[]
                {
                    BlenderPart(fbx, $"{kind}_LOD{l}", $"SM_Flower_{kind}_LOD{l}", root.transform, mats, false).GetComponent<Renderer>(),
                    BlenderPart(fbx, $"_Bloom_LOD{l}", $"SM_Flower_{kind}_Bloom_LOD{l}", bloom.transform, mats, false).GetComponent<Renderer>(),
                };
            // small: gone from view sooner than shrubs
            BuildUtil.AddLods(root, lods, new[] { 0.06f, 0.025f, 0.012f });
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true; col.center = new Vector3(0f, 0.15f, 0f); col.radius = 0.3f;
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = name; hv.gives = b.items[itemId]; hv.minAmount = min; hv.maxAmount = max;
            hv.harvestsBeforeEmpty = 1; hv.regrowDays = 4f; hv.onlySummerAutumn = true; hv.fruitVisual = bloom; hv.holdSeconds = 0.5f;
            if (hv.gives.Poisonous && !string.IsNullOrEmpty(hv.gives.unknownName))
            {
                var tint = root.AddComponent<KnownPoisonTint>();
                tint.item = hv.gives; tint.target = bloom.transform;
            }
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_Flower_" + kind + ".prefab");
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Wild fruit from Blender (Blender/tools/le_fruit.py): apple, pear, cherry and rowan trees; sloe, raspberry,
    /// blackberry shrubs and wild strawberry. Each plant shows its fruit only in season and regrows it after picking.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        private struct FruitSpec
        {
            public int kind;
            public string item, model, plantName;
            public int min, max;
            public Season[] seasons;
        }

        // Order follows FruitKinds. Seasons are short (a few days each), so spoil times are in game days, not real weeks.
        private static readonly FruitSpec[] FruitPlants =
        {
            new FruitSpec { kind = FruitKinds.Apple, item = "wild_apple", model = "Apple", plantName = "Wild apple tree", min = 2, max = 4, seasons = new[] { Season.Autumn } },
            new FruitSpec { kind = FruitKinds.Pear, item = "wild_pear", model = "Pear", plantName = "Wild pear tree", min = 2, max = 4, seasons = new[] { Season.Summer, Season.Autumn } },
            new FruitSpec { kind = FruitKinds.Cherry, item = "wild_cherries", model = "Cherries", plantName = "Wild cherry tree", min = 2, max = 4, seasons = new[] { Season.Summer } },
            new FruitSpec { kind = FruitKinds.Rowan, item = "rowan_berries", model = "Rowan", plantName = "Rowan tree", min = 2, max = 5, seasons = new[] { Season.Summer, Season.Autumn } },
            // sloes hang on into the frost
            new FruitSpec { kind = FruitKinds.Sloe, item = "sloes", model = "Sloes", plantName = "Blackthorn", min = 2, max = 4, seasons = new[] { Season.Autumn, Season.Winter } },
            new FruitSpec { kind = FruitKinds.Raspberry, item = "raspberries", model = "Raspberries", plantName = "Raspberry canes", min = 2, max = 4, seasons = new[] { Season.Summer } },
            new FruitSpec { kind = FruitKinds.Blackberry, item = "blackberries", model = "Blackberries", plantName = "Bramble", min = 2, max = 4, seasons = new[] { Season.Summer, Season.Autumn } },
            new FruitSpec { kind = FruitKinds.Strawberry, item = "wild_strawberries", model = "Strawberries", plantName = "Wild strawberry", min = 1, max = 3, seasons = new[] { Season.Spring, Season.Summer } },
            new FruitSpec { kind = FruitKinds.Juniper, item = "juniper_berries", model = "JuniperBerries", plantName = "Juniper", min = 2, max = 4, seasons = new[] { Season.Autumn, Season.Winter } },
        };

        /// <summary>Data step: the fruit items (food values from the fruit plan in DECISIONS.md).</summary>
        private static void BuildFruitItems(Build b)
        {
            ItemDefinition Food(string id, string name, float kg, int stack, Color icon, float hunger, float thirst, float spoil, bool big)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = ItemCategory.Food; it.weightKg = kg; it.maxStack = stack; it.iconColor = icon;
                it.damage = 1f; it.hungerRestore = hunger; it.thirstRestore = thirst; it.spoilDays = spoil;
                // small fruit pinched in front of the fingers like berries; apples and pears sit in the hand
                it.heldPosition = big ? Vector3.zero : new Vector3(0f, -0.012f, 0.1f); it.heldScale = big ? 1f : 1.4f;
                b.items[id] = it;
                EditorUtility.SetDirty(it);
                return it;
            }
            Food("wild_apple", "Wild apple", 0.04f, 20, new Color(0.72f, 0.62f, 0.2f), 8f, 3f, 12f, true);
            Food("wild_pear", "Wild pear", 0.04f, 20, new Color(0.62f, 0.6f, 0.25f), 8f, 3f, 8f, true);
            Food("wild_cherries", "Wild cherries", 0.03f, 30, new Color(0.55f, 0.05f, 0.08f), 4f, 3f, 3f, false);
            // raw rowan is bitter and upsets the stomach; cooking makes it safe and more filling
            var rowan = Food("rowan_berries", "Rowan berries", 0.03f, 30, new Color(0.85f, 0.3f, 0.05f), 3f, 0f, 10f, false);
            rowan.healthChange = -2f; rowan.poisonChance = 0.15f;
            var rowanCooked = Food("rowan_cooked", "Cooked rowan berries", 0.03f, 30, new Color(0.55f, 0.18f, 0.05f), 6f, 0f, 4f, false);
            rowan.cookedResult = rowanCooked;
            Food("sloes", "Sloes", 0.03f, 30, new Color(0.2f, 0.22f, 0.4f), 4f, 2f, 6f, false);
            Food("raspberries", "Raspberries", 0.03f, 30, new Color(0.8f, 0.15f, 0.25f), 4f, 2f, 2f, false);
            Food("blackberries", "Blackberries", 0.03f, 30, new Color(0.12f, 0.06f, 0.12f), 5f, 2f, 2f, false);
            // resinous: hardly food, but they keep, and make a warming tea (#99)
            Food("juniper_berries", "Juniper berries", 0.02f, 30, new Color(0.16f, 0.18f, 0.3f), 1f, 0f, 20f, false);
            Food("wild_strawberries", "Wild strawberries", 0.02f, 30, new Color(0.85f, 0.12f, 0.1f), 2f, 1f, 1f, false);
        }

        /// <summary>Item step: the fruit lying in the world.</summary>
        private static void BuildFruitItemPrefabs(Build b)
        {
            void Make(string id, string model, string bake)
            {
                var item = b.items[id];
                var go = new GameObject("PF_Item_" + id);
                var part = BlenderPart($"Items/SM_Item_{model}.fbx", "SM_Item_" + model, "Mesh", go.transform, new[] { BlenderMaterial("Fruit_" + bake) }, false);
                var bounds = LocalBounds(part);
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<WorldItem>();
                wi.item = item; wi.count = 1;
                item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{id}.prefab");
                EditorUtility.SetDirty(item);
            }
            foreach (var f in FruitPlants) Make(f.item, f.model, FruitKinds.Keys[f.kind]);
            Make("rowan_cooked", "RowanCooked", "RowanCooked");
        }

        /// <summary>World step: one prefab per fruit kind into the world settings.</summary>
        private static void BuildFruitPlants(Build b, WorldGenSettings s)
        {
            s.fruitPrefabs = new GameObject[FruitKinds.Count];
            foreach (var f in FruitPlants) s.fruitPrefabs[f.kind] = FruitPlant(b, f);
        }

        private static GameObject FruitPlant(Build b, FruitSpec f)
        {
            string key = FruitKinds.Keys[f.kind];
            bool tree = FruitKinds.IsTree(f.kind), ground = f.kind == FruitKinds.Strawberry;
            string model = tree ? "SM_FruitTree_" + key : "SM_Shrub_" + key;
            string fbx = $"Plants/Fruit/{model}.fbx";
            var root = new GameObject("PF_Fruit_" + key);
            // bark, leaves and fruit bend alike, or the twigs leave the branches in the wind
            float give = tree ? 0.35f : ground ? 0.03f : f.kind == FruitKinds.Sloe ? 0.15f : 0.12f;
            var mats = new[] { WildMaterial("Bark_" + key, give), WildMaterial("Foliage_" + key, give, true) };
            // trees: LOD3 = crossed billboards; shrubs three mesh LODs; strawberry fades out early
            float[] h = tree ? new[] { 0.3f, 0.12f, 0.05f, 0.006f } : f.kind == FruitKinds.Sloe || f.kind == FruitKinds.Juniper ? new[] { 0.18f, 0.06f, 0.012f }
                : ground ? new[] { 0.06f, 0.02f } : new[] { 0.14f, 0.05f, 0.012f };
            var lods = new List<Renderer[]>();
            for (int l = 0; l < h.Length; l++)
            {
                var m = mats;
                if (tree && l == 3)
                {
                    var bbTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_FruitTree_{key}_Billboard_BaseColor.png");
                    m = new[] { BuildUtil.BakedMaterial($"{ModelMatDir}/M_FruitTree_{key}_Billboard.mat", bbTex, null, 1f, true, 0.05f) };
                }
                lods.Add(new[] { BlenderPart(fbx, $"_LOD{l}", $"{model}_LOD{l}", root.transform, m, l == 0 && !ground).GetComponent<Renderer>() });
            }
            var fruit = BlenderPart(fbx, "_Fruit", "Fruit", root.transform, new[] { WildMaterial("Fruit_" + key, give) }, false);
            var fr = fruit.GetComponent<Renderer>();
            lods[0] = lods[0].Append(fr).ToArray();
            if (tree) lods[1] = lods[1].Append(fr).ToArray(); // fruit still seen from a little way off
            BuildUtil.AddLods(root, lods.ToArray(), h);

            var bounds = lods[0][0].localBounds;
            if (tree)
            {
                // solid trunk, plus a reach zone under the crown so the fruit can be picked from the low branches
                var trunk = root.AddComponent<CapsuleCollider>();
                trunk.radius = 0.2f; trunk.height = 3f; trunk.center = new Vector3(0f, 1.5f, 0f);
                var reach = root.AddComponent<CapsuleCollider>();
                reach.isTrigger = true; reach.radius = 1.4f; reach.height = 3.2f; reach.center = new Vector3(0f, 1.6f, 0f);
            }
            else
            {
                var col = root.AddComponent<BoxCollider>();
                col.isTrigger = true; col.center = bounds.center;
                col.size = Vector3.Max(Vector3.Scale(bounds.size, new Vector3(0.8f, 1f, 0.8f)), Vector3.one * 0.35f);
            }
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = f.plantName; hv.gives = b.items[f.item]; hv.minAmount = f.min; hv.maxAmount = f.max;
            hv.harvestsBeforeEmpty = 2; hv.regrowDays = tree ? 3f : 2f; hv.seasons = f.seasons; hv.fruitVisual = fruit; hv.holdSeconds = 0.8f; hv.fruitFalls = tree;
            return BuildUtil.SavePrefab(root, $"{PrefabDir}/World/PF_Fruit_{key}.prefab");
        }
    }
}

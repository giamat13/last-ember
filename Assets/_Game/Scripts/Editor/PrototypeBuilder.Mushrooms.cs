using UnityEditor;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Wild mushrooms from Blender (Blender/tools/le_agaric.py, le_mushrooms.py). Until you have eaten one you only know
    /// what it looks like ("red mushroom"); look-alikes are the gamble. Effects follow the real species: good food,
    /// sickness (vomiting), deadly with a delay of hours, or visions. They sit in the flower prefab list after the flowers.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        private enum Shroom { Food, Sick, Deadly, Vision }

        private static readonly (string kind, string id, string name, string unknown, Shroom effect, float amount, bool meadow, Color icon)[] Mushrooms =
        {
            // amount: hunger for food; poison chance for sick and vision; poison strength (x normal food poisoning) for deadly
            ("FlyAgaric", "fly_agaric", "Fly agaric", "Red mushroom with white spots", Shroom.Vision, 0.35f, false, new Color(0.78f, 0.08f, 0.04f)),
            ("Porcini", "porcini", "Porcini", "Fat brown mushroom", Shroom.Food, 12f, false, new Color(0.45f, 0.3f, 0.15f)),
            ("BirchBolete", "birch_bolete", "Birch bolete", "Brown mushroom with a speckled stem", Shroom.Food, 9f, false, new Color(0.42f, 0.33f, 0.22f)),
            ("Chanterelle", "chanterelle", "Chanterelle", "Yellow funnel mushroom", Shroom.Food, 7f, false, new Color(0.9f, 0.62f, 0.12f)),
            ("Hedgehog", "hedgehog_mushroom", "Hedgehog mushroom", "Pale orange mushroom", Shroom.Food, 8f, false, new Color(0.82f, 0.62f, 0.42f)),
            ("SaffronMilkcap", "saffron_milkcap", "Saffron milkcap", "Orange ringed funnel", Shroom.Food, 8f, false, new Color(0.84f, 0.46f, 0.15f)),
            ("Parasol", "parasol", "Parasol mushroom", "Tall scaly mushroom", Shroom.Food, 14f, true, new Color(0.84f, 0.78f, 0.68f)),
            ("Puffball", "puffball", "Puffball", "White ball", Shroom.Food, 12f, true, new Color(0.9f, 0.88f, 0.82f)),
            ("Sickener", "sickener", "Sickener", "Red mushroom", Shroom.Sick, 0.9f, false, new Color(0.78f, 0.06f, 0.06f)),
            ("WoollyMilkcap", "woolly_milkcap", "Woolly milkcap", "Pink ringed funnel", Shroom.Sick, 0.8f, false, new Color(0.88f, 0.64f, 0.56f)),
            ("DeathCap", "death_cap", "Death cap", "Pale green mushroom", Shroom.Deadly, 4f, false, new Color(0.56f, 0.58f, 0.36f)),
            ("DestroyingAngel", "destroying_angel", "Destroying angel", "White mushroom with a skirt", Shroom.Deadly, 4f, false, new Color(0.93f, 0.93f, 0.9f)),
            ("DeadlyWebcap", "deadly_webcap", "Deadly webcap", "Orange-brown pointed mushroom", Shroom.Deadly, 3f, false, new Color(0.6f, 0.32f, 0.1f)),
            ("LibertyCap", "liberty_cap", "Liberty cap", "Tiny pointed mushrooms", Shroom.Vision, 0.1f, true, new Color(0.6f, 0.5f, 0.32f)),
            ("FieldMushroom", "field_mushroom", "Field mushroom", "White mushroom with pink gills", Shroom.Food, 8f, true, new Color(0.9f, 0.88f, 0.84f)),
            ("YellowStainer", "yellow_stainer", "Yellow stainer", "White mushroom", Shroom.Sick, 0.8f, true, new Color(0.9f, 0.88f, 0.78f)),
            ("ShaggyInkCap", "shaggy_ink_cap", "Shaggy ink cap", "Shaggy white mushroom", Shroom.Food, 6f, true, new Color(0.9f, 0.89f, 0.86f)),
            ("Morel", "morel", "Morel", "Pitted brown cone", Shroom.Food, 8f, false, new Color(0.5f, 0.4f, 0.27f)),
            ("OrangeBirchBolete", "orange_birch_bolete", "Orange birch bolete", "Orange mushroom with a speckled stem", Shroom.Food, 10f, false, new Color(0.8f, 0.4f, 0.12f)),
            ("SlipperyJack", "slippery_jack", "Slippery jack", "Slimy brown mushroom", Shroom.Food, 7f, false, new Color(0.38f, 0.26f, 0.13f)),
            ("WoodBlewit", "wood_blewit", "Wood blewit", "Lilac mushroom", Shroom.Food, 8f, false, new Color(0.52f, 0.42f, 0.56f)),
            ("BitterBolete", "bitter_bolete", "Bitter bolete", "Brown mushroom with pink pores", Shroom.Sick, 0.3f, false, new Color(0.5f, 0.37f, 0.23f)),
            ("DevilsBolete", "devils_bolete", "Devil's bolete", "Pale mushroom with red pores", Shroom.Sick, 1f, false, new Color(0.78f, 0.78f, 0.72f)),
            ("PantherCap", "panther_cap", "Panther cap", "Brown mushroom with white spots", Shroom.Vision, 0.7f, false, new Color(0.38f, 0.26f, 0.16f)),
            ("Blusher", "blusher", "Blusher", "Pinkish mushroom with spots", Shroom.Sick, 0.6f, false, new Color(0.6f, 0.42f, 0.34f)),
            ("HoneyFungus", "honey_fungus", "Honey fungus", "Honey-coloured cluster", Shroom.Sick, 0.5f, false, new Color(0.7f, 0.52f, 0.22f)),
            ("SulphurTuft", "sulphur_tuft", "Sulphur tuft", "Yellow cluster", Shroom.Sick, 0.9f, false, new Color(0.86f, 0.78f, 0.2f)),
            ("FuneralBell", "funeral_bell", "Funeral bell", "Small brown cluster", Shroom.Deadly, 3f, false, new Color(0.55f, 0.35f, 0.14f)),
            ("AmethystDeceiver", "amethyst_deceiver", "Amethyst deceiver", "Little purple mushrooms", Shroom.Food, 3f, false, new Color(0.45f, 0.22f, 0.58f)),
            ("FoolsFunnel", "fools_funnel", "Fool's funnel", "Small white funnels", Shroom.Sick, 0.9f, true, new Color(0.87f, 0.85f, 0.82f)),
            ("BrownRollrim", "brown_rollrim", "Brown roll-rim", "Brown funnel", Shroom.Sick, 0.7f, false, new Color(0.48f, 0.35f, 0.2f)),
            ("CharcoalBurner", "charcoal_burner", "Charcoal burner", "Purple-grey mushroom", Shroom.Food, 7f, false, new Color(0.42f, 0.4f, 0.44f)),
        };

        /// <summary>Data step: one item per mushroom.</summary>
        private static void BuildMushroomItems(Build b)
        {
            foreach (var m in Mushrooms)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{m.id}.asset");
                it.id = m.id; it.displayName = m.name; it.unknownName = m.unknown;
                it.category = ItemCategory.Food; it.weightKg = 0.06f; it.maxStack = 10; it.iconColor = m.icon;
                it.heldPosition = Vector3.zero; it.damage = 1f; it.spoilDays = 4f;
                it.hungerRestore = 1f; it.healthChange = 0f; it.poisonChance = 0f; it.vision = false;
                it.poisonDelayHours = 0f; it.poisonStrength = 1f;
                switch (m.effect)
                {
                    case Shroom.Food: it.hungerRestore = m.amount; break;
                    case Shroom.Sick: it.poisonChance = m.amount; it.healthChange = -2f; break;
                    // real death caps: hours of nothing, then the poisoning, much worse than bad meat
                    case Shroom.Deadly: it.hungerRestore = 5f; it.poisonDelayHours = 6f; it.poisonStrength = m.amount; break;
                    case Shroom.Vision: it.vision = true; it.poisonChance = m.amount; it.healthChange = -5f; break;
                }
                b.items[m.id] = it;
                EditorUtility.SetDirty(it);
            }
        }

        /// <summary>Item step: the picked mushroom lying on the ground.</summary>
        private static void BuildMushroomItemPrefabs(Build b)
        {
            foreach (var m in Mushrooms)
            {
                var item = b.items[m.id];
                string model = "SM_Item_Flower_" + m.kind;
                var go = new GameObject("PF_Item_" + m.id);
                var part = BlenderPart($"Items/{model}.fbx", model, "Mesh", go.transform, new[] { BlenderMaterial("Flower_" + m.kind) }, false);
                var bounds = LocalBounds(part);
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<WorldItem>();
                wi.item = item; wi.count = 1;
                if (item.Poisonous) go.AddComponent<KnownPoisonTint>().item = item;
                item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{m.id}.prefab");
                EditorUtility.SetDirty(item);
            }
        }
    }
}

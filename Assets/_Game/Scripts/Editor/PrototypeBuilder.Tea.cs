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
    /// Tea (#28): the bark cup, the mud cup (wet, dried, fired), their recipes, the tea ingredient list with effects
    /// (keep it in step with the "Tea" table in docs/DESIGN.md) and the brewing materials. Models: Blender/tools/le_cup.py.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public static void BuildTeaOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition Get(string id) => db.items.Find(i => i != null && i.id == id);

            ItemDefinition Cup(string id, string name, string model, float kg, Color icon)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = ItemCategory.Tool; it.weightKg = kg; it.maxStack = 1;
                it.iconColor = icon; it.damage = 1f; it.durability = 0;
                it.heldPosition = new Vector3(0f, 0.01f, 0.02f); it.heldEuler = new Vector3(45f, 0f, 0f); // upright in the fist, like the ember carrier it.heldScale = 1f;
                it.isCup = false; it.cupOnFire = false; it.cupSoftensMinutes = 0f; it.cupCoolMinutes = 300f;
                it.cupInnerRadius = 0.033f; it.cupInnerBottom = 0.011f; it.cupInnerTop = 0.068f;
                it.driesInto = null; it.dryMinutes = 0f; it.burstsInFire = false; it.firesInto = null; it.fireMinutes = 0f; it.fireCrackChance = 0f;
                if (!db.items.Contains(it)) db.items.Add(it);
                it.worldPrefab = null;
                EditorUtility.SetDirty(it);
                cupModels[it] = model;
                return it;
            }
            cupModels.Clear();

            var bark = Cup("bark_cup", "Bark cup", "SM_Item_BarkCup", 0.05f, new Color(0.85f, 0.83f, 0.78f));
            bark.isCup = true; bark.durability = 20; bark.cupCoolMinutes = 300f;
            bark.cupInnerRadius = 0.037f; bark.cupInnerBottom = 0.004f; bark.cupInnerTop = 0.07f;
            bark.description = "Birch bark folded into a cone and sewn with string. Fill it at water; hot stones wear it out.";

            var clay = Cup("clay_cup", "Clay cup", "SM_Item_ClayCup", 0.35f, new Color(0.45f, 0.22f, 0.1f));
            clay.isCup = true; clay.cupOnFire = true; clay.cupCoolMinutes = 480f;
            clay.description = "Fired clay. It can sit right on the fire and keeps a drink warm for long.";

            var dry = Cup("mud_cup", "Dried mud cup", "SM_Item_ClayCupDry", 0.32f, new Color(0.36f, 0.3f, 0.23f));
            dry.isCup = true; dry.cupSoftensMinutes = 120f; dry.cupCoolMinutes = 420f;
            dry.firesInto = clay; dry.fireMinutes = 60f; dry.fireCrackChance = 0.25f;
            dry.description = "Sun-dried mud. Water softens it in a while; put it in the embers of a fire to harden it for good.";

            var wet = Cup("mud_cup_wet", "Wet mud cup", "SM_Item_ClayCupWet", 0.45f, new Color(0.12f, 0.09f, 0.06f));
            wet.driesInto = dry; wet.dryMinutes = 1440f; wet.burstsInFire = true;
            wet.description = "Freshly pinched mud. It must dry for about a day before it holds water, faster by a fire.";

            foreach (var it in new[] { bark, clay, dry, wet })
            {
                it.worldPrefab = BuildCupPrefab(it, cupModels[it]);
                ItemIconBaker.Bake(it);
                EditorUtility.SetDirty(it);
            }

            RecipeDefinition Recipe(string id, string name, int tier, float seconds, ItemDefinition output, string idea,
                CueType extra, params (ItemDefinition item, int count)[] parts)
            {
                var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{id}.asset");
                r.id = id; r.displayName = name; r.tier = tier; r.craftSeconds = seconds; r.output = output; r.outputCount = 1;
                r.ingredients = parts.Select(p => new ItemAmount(p.item, p.count)).ToList();
                r.tools = new List<ItemDefinition>(); r.prerequisites = new List<string>();
                r.idea = idea; r.certain = false; r.chance = 0.45f; r.delayMinutes = 15f; r.deadlineHours = 48f;
                r.cues = new List<IdeaCue> { new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(extra, true) };
                EditorUtility.SetDirty(r);
                if (!db.recipes.Contains(r)) db.recipes.Add(r);
                return r;
            }
            Recipe("bark_cup", "Bark cup", 2, 10f, bark,
                "Bark folded into a cone and sewn tight would hold water - and water warmed with hot stones would warm me from inside.",
                CueType.ColdNight, (Get("birch_bark"), 2), (Get("string"), 1));
            Recipe("mud_cup_wet", "Mud cup", 3, 15f, wet,
                "Mud pressed into a cup and left by the fire goes hard. Hard enough, it could even sit in the flames.",
                CueType.SeeFire, (Get("mud"), 3), (Get("grass"), 1));

            var tea = BuildTeaSettings(Get);
            BuildUtil.Set(db, "tea", tea);
            SetWarmSpring();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log("[LastEmber] Tea built.");
        }

        private static readonly Dictionary<ItemDefinition, string> cupModels = new Dictionary<ItemDefinition, string>();

        private static GameObject BuildCupPrefab(ItemDefinition item, string model)
        {
            var go = new GameObject("PF_Item_" + item.id);
            string bake = model.Replace("SM_", "");
            var part = BlenderPart($"Items/{model}.fbx", model, "Mesh", go.transform, new[] { BlenderMaterial(bake) }, false);
            var bounds = LocalBounds(part);
            var c = go.AddComponent<BoxCollider>();
            c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.02f, Vector3.one * 0.08f);
            var wi = go.AddComponent<WorldItem>();
            wi.item = item; wi.count = 1;
            if (item.isCup) BuildUtil.Set(go.AddComponent<CupVisual>(), "item", item);
            return BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{item.id}.prefab");
        }

        private static TeaSettings BuildTeaSettings(System.Func<string, ItemDefinition> Get)
        {
            var s = BuildUtil.LoadOrCreate<TeaSettings>($"{DataDir}/TeaSettings.asset");
            s.ingredients = new List<TeaIngredient>();
            TeaIngredient Add(string id, TeaFall fall, Color tint, Color bits)
            {
                var item = Get(id);
                if (item == null) { Debug.LogWarning("[LastEmber] Tea: no item " + id); return new TeaIngredient(); }
                var t = new TeaIngredient { item = item, fall = fall, tint = tint, bits = bits };
                s.ingredients.Add(t);
                return t;
            }

            // herbs and flowers
            var yarrow = Add("yarrow", TeaFall.Flower, new Color(0.62f, 0.55f, 0.24f), new Color(0.9f, 0.88f, 0.8f));
            yarrow.treatsWounds = true; yarrow.curesInfection = true; yarrow.health = 4f; yarrow.bitterAfterMinutes = 10f;
            var plantain = Add("plantain", TeaFall.Leaf, new Color(0.5f, 0.52f, 0.22f), new Color(0.24f, 0.4f, 0.14f));
            plantain.health = 6f;
            foreach (var id in new[] { "nettle_raw", "nettle_cooked", "dry_nettle" })
            {
                var n = Add(id, TeaFall.Leaf, new Color(0.36f, 0.48f, 0.16f), id == "dry_nettle" ? new Color(0.34f, 0.36f, 0.18f) : new Color(0.16f, 0.36f, 0.1f));
                n.hunger = 4f; n.health = 3f;
            }
            var avens = Add("mountain_avens", TeaFall.Flower, new Color(0.68f, 0.58f, 0.24f), new Color(0.95f, 0.94f, 0.86f));
            avens.stomachHours = 6f;
            var heather = Add("heather", TeaFall.Flower, new Color(0.62f, 0.42f, 0.3f), new Color(0.62f, 0.36f, 0.58f));
            heather.rest = 8f; heather.health = 2f;
            var juniper = Add("juniper_berries", TeaFall.Berry, new Color(0.5f, 0.46f, 0.24f), new Color(0.16f, 0.18f, 0.3f));
            juniper.warmth = 6f; juniper.stomachHours = 3f; juniper.bitterAfterMinutes = 12f;
            var marigold = Add("marsh_marigold", TeaFall.Flower, new Color(0.72f, 0.62f, 0.1f), new Color(0.95f, 0.78f, 0.1f));
            marigold.keepsPoison = true;
            var barkTea = Add("birch_bark", TeaFall.Bark, new Color(0.66f, 0.42f, 0.22f), new Color(0.85f, 0.83f, 0.78f));
            barkTea.health = 2f; barkTea.warmth = 4f; barkTea.bitterAfterMinutes = 15f;
            // salicin, the painkiller of the old world: bitter, but it helps
            var willow = Add("willow_bark", TeaFall.Bark, new Color(0.6f, 0.36f, 0.2f), new Color(0.46f, 0.4f, 0.32f));
            willow.health = 8f; willow.rest = 4f; willow.bitterAfterMinutes = 8f;
            var root = Add("cattail_root", TeaFall.Root, new Color(0.6f, 0.52f, 0.36f), new Color(0.85f, 0.8f, 0.68f));
            root.hunger = 5f;
            var wildRoot = Add("wild_root", TeaFall.Root, new Color(0.56f, 0.42f, 0.28f), new Color(0.72f, 0.58f, 0.42f));
            wildRoot.hunger = 5f;

            // berries and fruit
            (string id, Color tint, Color bits)[] berries =
            {
                ("berries", new Color(0.5f, 0.12f, 0.22f), new Color(0.3f, 0.05f, 0.2f)),
                ("blackberries", new Color(0.38f, 0.08f, 0.2f), new Color(0.12f, 0.04f, 0.1f)),
                ("raspberries", new Color(0.7f, 0.18f, 0.24f), new Color(0.75f, 0.12f, 0.2f)),
                ("wild_strawberries", new Color(0.74f, 0.24f, 0.2f), new Color(0.85f, 0.12f, 0.1f)),
                ("rowan_berries", new Color(0.78f, 0.36f, 0.12f), new Color(0.9f, 0.3f, 0.06f)),
                ("rowan_cooked", new Color(0.7f, 0.34f, 0.14f), new Color(0.7f, 0.25f, 0.08f)),
                ("sloes", new Color(0.36f, 0.14f, 0.3f), new Color(0.2f, 0.16f, 0.32f)),
                ("wild_cherries", new Color(0.56f, 0.08f, 0.12f), new Color(0.45f, 0.03f, 0.06f)),
            };
            foreach (var b in berries)
            {
                var t = Add(b.id, TeaFall.Berry, b.tint, b.bits);
                t.thirst = 8f; t.stamina = 15f;
                if (b.id.StartsWith("rowan") || b.id == "sloes") t.bitterAfterMinutes = 12f;
            }
            foreach (var id in new[] { "wild_apple", "wild_pear" })
            {
                var t = Add(id, TeaFall.Slice, new Color(0.72f, 0.6f, 0.32f), new Color(0.9f, 0.85f, 0.6f));
                t.thirst = 8f; t.hunger = 3f;
            }

            // mushrooms: food ones make a broth, the poisonous ones keep their poison, the vision ones their visions
            foreach (var m in Mushrooms)
            {
                var t = Add(m.id, TeaFall.Slice, Color.Lerp(m.icon, new Color(0.45f, 0.32f, 0.16f), 0.6f), m.icon);
                if (m.effect == Shroom.Food) t.hunger = m.amount * 0.5f;
                else t.keepsPoison = true;
            }

            // blends: the two together do more than either alone
            s.blends = new List<TeaBlend>
            {
                new TeaBlend { nameKey = "tea.blend.wound", a = Get("yarrow"), b = Get("plantain"), health = 10f, treatsWounds = true, curesInfection = true },
            };
            foreach (var n in new[] { "nettle_raw", "nettle_cooked", "dry_nettle" })
                foreach (var b in new[] { "berries", "blackberries", "raspberries", "wild_strawberries" })
                    s.blends.Add(new TeaBlend { nameKey = "tea.blend.evening", a = Get(n), b = Get(b), rest = 15f, warmth = 6f });

            // brewing look
            s.liquidMaterial = BuildUtil.TransparentMaterial(MatDir + "/M_TeaLiquid.mat", BuildUtil.Lit, s.waterColor, false, null, 0.92f);
            s.iceMaterial = BuildUtil.TransparentMaterial(MatDir + "/M_TeaIce.mat", BuildUtil.Lit, new Color(0.78f, 0.86f, 0.92f, 0.85f), false, null, 0.8f);
            s.bitsMaterial = BuildUtil.LitMaterial(MatDir + "/M_TeaBits.mat", Color.white, null, 0.3f);
            s.hotStoneMaterial = BuildUtil.LitMaterial(MatDir + "/M_HotStone.mat", new Color(0.22f, 0.2f, 0.18f), null, 0.25f, new Color(1.6f, 0.45f, 0.08f));
            s.steamMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Smoke.mat");
            s.twigMaterial = BuildUtil.LitMaterial(MatDir + "/M_TeaTwig.mat", new Color(0.33f, 0.24f, 0.15f), null, 0.15f);
            EditorUtility.SetDirty(s);
            return s;
        }

        private static void SetWarmSpring()
        {
            const string path = PrefabDir + "/World/PF_HotSpring.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var w in root.GetComponentsInChildren<RiverWater>(true)) BuildUtil.Set(w, "warmSpring", true);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

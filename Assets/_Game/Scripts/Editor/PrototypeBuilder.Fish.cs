using UnityEditor;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// River fish: one raw and one cooked item per species, the swimming prefab and its FishDefinition.
    /// Models and textures come from Blender/tools/le_fish.py (Animals/SM_Fish_*.fbx, T_Fish_*[_Cooked]_BaseColor).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        private struct FishSpec
        {
            public string key, name;
            public Season season; public bool allYear; public float abundance; public Vector2Int school;
            public float health, minDepth, swim, dart, flee, home;
            public float kg; public int stack; public float cookedHunger;
            public Color icon;
        }

        // Seasons follow each species' real spawning run in the rivers of Late Glacial Europe.
        private static readonly FishSpec[] FishSpecs =
        {
            new FishSpec { key = "Salmon", name = "Salmon", season = Season.Autumn, abundance = 3f, school = new Vector2Int(2, 4),
                health = 16f, minDepth = 0.6f, swim = 0.7f, dart = 5f, flee = 3.5f, home = 10f, kg = 3.5f, stack = 2, cookedHunger = 60f,
                icon = new Color(0.55f, 0.58f, 0.62f) },
            new FishSpec { key = "Grayling", name = "Grayling", season = Season.Spring, abundance = 3f, school = new Vector2Int(3, 6),
                health = 6f, minDepth = 0.3f, swim = 0.5f, dart = 4f, flee = 3.5f, home = 6f, kg = 0.5f, stack = 5, cookedHunger = 20f,
                icon = new Color(0.45f, 0.44f, 0.5f) },
            new FishSpec { key = "Pike", name = "Pike", season = Season.Summer, abundance = 2f, school = new Vector2Int(1, 1),
                health = 14f, minDepth = 0.5f, swim = 0.25f, dart = 6f, flee = 2.5f, home = 4f, kg = 3f, stack = 2, cookedHunger = 50f,
                icon = new Color(0.25f, 0.32f, 0.12f) },
            new FishSpec { key = "Burbot", name = "Burbot", season = Season.Winter, abundance = 2f, school = new Vector2Int(1, 2),
                health = 9f, minDepth = 0.6f, swim = 0.3f, dart = 3f, flee = 3f, home = 5f, kg = 1f, stack = 3, cookedHunger = 30f,
                icon = new Color(0.3f, 0.26f, 0.12f) },
            new FishSpec { key = "Trout", name = "Brown trout", allYear = true, abundance = 1f, school = new Vector2Int(1, 2),
                health = 7f, minDepth = 0.3f, swim = 0.5f, dart = 4.5f, flee = 3.5f, home = 6f, kg = 0.6f, stack = 5, cookedHunger = 22f,
                icon = new Color(0.55f, 0.42f, 0.18f) },
        };

        private static string FishItemId(FishSpec s, bool cooked) => "fish_" + s.key.ToLowerInvariant() + (cooked ? "_cooked" : "");

        /// <summary>Data step: the fish items (so the item database lists them).</summary>
        private static void BuildFishItems(Build b)
        {
            foreach (var s in FishSpecs)
            {
                ItemDefinition Make(bool cooked)
                {
                    string id = FishItemId(s, cooked);
                    var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                    it.id = id; it.displayName = cooked ? "Cooked " + s.name.ToLowerInvariant() : "Raw " + s.name.ToLowerInvariant();
                    it.category = ItemCategory.Food; it.weightKg = s.kg; it.maxStack = s.stack;
                    it.iconColor = cooked ? s.icon * 0.6f : s.icon;
                    it.damage = 2f + s.kg;
                    // raw fish fills less and can make you sick; fish spoils faster than meat
                    it.hungerRestore = cooked ? s.cookedHunger : s.cookedHunger * 0.4f;
                    it.poisonChance = cooked ? 0f : 0.2f;
                    it.spoilDays = cooked ? 2f : 1f;
                    it.heldPosition = new Vector3(0f, 0.03f, 0.08f);
                    it.heldEuler = new Vector3(0f, 90f, 0f);
                    // a big fish is carried smaller in the hand view
                    it.heldScale = Mathf.Clamp(0.35f / Mathf.Max(0.3f, s.kg * 0.25f + 0.3f), 0.35f, 1f);
                    b.items[id] = it;
                    return it;
                }
                var cookedItem = Make(true);
                var raw = Make(false);
                raw.cookedResult = cookedItem;
            }
        }

        private static GameObject FishMesh(FishSpec s, bool cooked, Transform parent, bool shadows)
        {
            var mat = BlenderMaterial("Fish_" + s.key + (cooked ? "_Cooked" : ""));
            return BlenderPart($"Animals/SM_Fish_{s.key}.fbx", "SM_Fish_" + s.key, "Mesh", parent, new[] { mat }, shadows);
        }

        /// <summary>Item step: the fish lying in the world (raw and cooked). Called before the icons are baked.</summary>
        private static void BuildFishItemPrefabs(Build b)
        {
            foreach (var s in FishSpecs)
                foreach (bool cooked in new[] { false, true })
                {
                    var item = b.items[FishItemId(s, cooked)];
                    var go = new GameObject("PF_Item_" + item.id);
                    var part = FishMesh(s, cooked, go.transform, false);
                    // lying on its side
                    part.transform.localRotation = Quaternion.Euler(0f, 0f, 90f) * part.transform.localRotation;
                    var bounds = LocalBounds(part);
                    var c = go.AddComponent<BoxCollider>();
                    c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.02f, Vector3.one * 0.06f);
                    var wi = go.AddComponent<WorldItem>();
                    wi.item = item; wi.count = 1;
                    item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{item.id}.prefab");
                    EditorUtility.SetDirty(item);
                }
        }

        /// <summary>Prefab step: swimming fish and their definitions.</summary>
        private static FishDefinition[] BuildFish(Build b)
        {
            var defs = new FishDefinition[FishSpecs.Length];
            for (int i = 0; i < FishSpecs.Length; i++)
            {
                var s = FishSpecs[i];
                var root = new GameObject("PF_Fish_" + s.key);
                var part = FishMesh(s, false, root.transform, true);
                var bounds = LocalBounds(part);
                // a slightly fat capsule: a fish under moving water must be possible to hit
                var col = root.AddComponent<CapsuleCollider>();
                col.direction = 2; col.center = bounds.center;
                col.radius = Mathf.Max(bounds.size.x, bounds.size.y) * 0.6f; col.height = bounds.size.z;
                root.AddComponent<Fish>();
                BuildUtil.SetLayerRecursive(root, LayerAnimal);
                var prefab = BuildUtil.SavePrefab(root, $"{PrefabDir}/Animals/PF_Fish_{s.key}.prefab");

                var d = defs[i] = BuildUtil.LoadOrCreate<FishDefinition>($"{DataDir}/Animals/Fish_{s.key}.asset");
                d.id = s.key.ToLowerInvariant(); d.displayName = s.name.ToLowerInvariant();
                d.prefab = prefab.GetComponent<Fish>();
                d.item = b.items[FishItemId(s, false)];
                d.season = s.season; d.allYear = s.allYear; d.abundance = s.abundance; d.schoolSize = s.school;
                d.health = s.health; d.minDepth = s.minDepth;
                d.swimSpeed = s.swim; d.dartSpeed = s.dart; d.fleeRange = s.flee; d.homeRadius = s.home;
                EditorUtility.SetDirty(d);
            }
            return defs;
        }
    }
}

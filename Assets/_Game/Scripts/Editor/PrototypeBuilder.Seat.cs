using UnityEditor;
using UnityEngine;
using LastEmber.Building;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>Stone seat by the fire (#187): the slab rock made seat-sized, nothing new from Blender.</summary>
    public static partial class PrototypeBuilder
    {
        private const float SeatHeight = 0.42f, SeatWidth = 0.7f;

        private static void SetUpSeatRecipe(RecipeDefinition r)
        {
            r.tier = 1;
            r.canTakeApart = true;
            r.idea = "A flat stone by the fire would be good to sit on and warm up, instead of crouching in the cold.";
        }

        private static GameObject BuildStoneSeat()
        {
            var root = new GameObject("PF_StoneSeat");
            var rock = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/World/PF_Rock_Slab_A.prefab"));
            rock.transform.SetParent(root.transform, false);
            Bounds b = default;
            bool first = true;
            foreach (var r in rock.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            float flat = SeatWidth / Mathf.Max(b.size.x, b.size.z);
            rock.transform.localScale = new Vector3(flat, SeatHeight / b.size.y, flat);
            rock.transform.localPosition = new Vector3(-b.center.x * flat, -b.min.y * SeatHeight / b.size.y, -b.center.z * flat);
            root.AddComponent<Seat>().seatHeight = SeatHeight;
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_StoneSeat.prefab");
        }

        /// <summary>For script run: only the seat assets, without rebuilding the whole prototype.</summary>
        public static void BuildSeatOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_stone_seat.asset");
            r.id = "stone_seat"; r.displayName = "Stone seat"; r.craftSeconds = 0f; r.output = null; r.outputCount = 1;
            r.ingredients = new System.Collections.Generic.List<ItemAmount> { new ItemAmount(db.items.Find(i => i != null && i.id == "stone"), 4) };
            r.tools = new System.Collections.Generic.List<ItemDefinition>(); r.prerequisites = new System.Collections.Generic.List<string>();
            SetUpSeatRecipe(r);
            SetUpSeatCues(r);
            r.buildPrefab = BuildStoneSeat();
            EditorUtility.SetDirty(r);
            if (!db.recipes.Contains(r)) db.recipes.Add(r);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }

        // certain: sitting cold by a fire with stones in the bag always brings it
        private static void SetUpSeatCues(RecipeDefinition r)
        {
            r.certain = true; r.delayMinutes = 5f; r.deadlineHours = 6f;
            r.cues = new System.Collections.Generic.List<IdeaCue> { new IdeaCue(Core.CueType.SeeFire, true), new IdeaCue(Core.CueType.HoldMaterials, true) };
        }

        /// <summary>Meat and fish leave a bone with scraps on it (#191); fish bones make hooks too.</summary>
        private static void SetUpLeftover(ItemDefinition it, ItemDefinition bone)
        {
            if (it == null || it.category != ItemCategory.Food) return;
            bool meat = it.id.Contains("meat") || it.id.StartsWith("fish_");
            it.leftover = meat ? bone : null;
            it.leftoverChance = meat ? 0.6f : 0f;
            EditorUtility.SetDirty(it);
        }

        public static void SetUpLeftoversOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var bone = db.items.Find(i => i != null && i.id == "bone");
            foreach (var it in db.items) SetUpLeftover(it, bone);
            AssetDatabase.SaveAssets();
        }
    }
}

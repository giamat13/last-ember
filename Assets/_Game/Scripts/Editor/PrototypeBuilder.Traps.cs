using System.Collections.Generic;
using System.Linq;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace LastEmber.EditorTools
{
    /// <summary>Hare snare, covered pit and the digging stick (#69). Models: Blender/tools/le_trap.py.</summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Adds or refreshes only the trap assets; also the last step of BuildAll.</summary>
        public static void BuildTrapsOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition Get(string id) => db.items.Find(i => i != null && i.id == id);
            var stick = Get("stick"); var sharp = Get("sharp_stone"); var rope = Get("rope"); var leaves = Get("leaves");

            var digger = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_digging_stick.asset");
            digger.id = "digging_stick"; digger.displayName = "Digging stick"; digger.category = ItemCategory.Tool;
            digger.weightKg = 0.8f; digger.maxStack = 1; digger.iconColor = new Color(0.5f, 0.38f, 0.24f);
            digger.damage = 9f; digger.fuelMinutes = 100f;
            digger.heldPosition = new Vector3(0f, 0.035f, 0.1f); digger.heldEuler = new Vector3(-8f, 0f, 0f);
            digger.worldPrefab = BuildDiggingStick(digger);
            ItemIconBaker.Bake(digger);
            EditorUtility.SetDirty(digger);
            if (!db.items.Contains(digger)) db.items.Add(digger);

            RecipeDefinition Recipe(string id, string name, int tier, float seconds, float chance, string idea, params (ItemDefinition item, int count)[] parts)
            {
                var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{id}.asset");
                r.id = id; r.displayName = name; r.tier = tier; r.craftSeconds = seconds; r.output = null; r.outputCount = 1;
                r.ingredients = parts.Select(p => new ItemAmount(p.item, p.count)).ToList();
                r.tools = new List<ItemDefinition>(); r.prerequisites = new List<string>();
                r.idea = idea; r.certain = false; r.chance = chance; r.delayMinutes = 20f; r.deadlineHours = 48f;
                r.cues = new List<IdeaCue> { new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true), new IdeaCue(CueType.Hunger, true) };
                EditorUtility.SetDirty(r);
                if (!db.recipes.Contains(r)) db.recipes.Add(r);
                return r;
            }

            var dig = Recipe("digging_stick", "Digging stick", 2, 8f, 0.45f,
                "A stout stick scraped to a flat point would break the earth where fingers cannot.", (stick, 1));
            dig.tools.Add(sharp); dig.output = digger;

            var snare = Recipe("snare", "Snare", 3, 0f, 0.4f,
                "A loop of rope held open on a hare path would close round whatever runs through it.", (stick, 1), (rope, 1));
            snare.canTakeApart = true;
            var snareTrap = TrapAsset("snare");
            snareTrap.catches = new[] { "hare" }; snareTrap.holdsAlive = false; snareTrap.triggerRadius = 0.8f;
            snareTrap.catchChance = 0.5f; snareTrap.breakChance = 0.25f;
            snareTrap.awayAnimal = "hare"; snareTrap.awayPerHour = 0.05f; snareTrap.baitIds = new[] { "berries", "hazelnuts" };
            snareTrap.digSeconds = 0f; snareTrap.digTool = null; snareTrap.playerHurt = 0f;
            snareTrap.resetCost = new List<ItemAmount>();
            snareTrap.repairCost = new List<ItemAmount> { new ItemAmount(rope, 1) };
            snare.buildPrefab = BuildSnare(snareTrap);

            var pit = Recipe("pit_trap", "Pit trap", 5, 0f, 0.35f,
                "A deep hole under thin branches and grass would swallow a beast too big to fight.", (stick, 8), (leaves, 10));
            pit.tools.Add(digger); pit.prerequisites.Add("digging_stick"); pit.canTakeApart = true;
            var pitTrap = TrapAsset("pit_trap");
            pitTrap.catches = new[] { "reindeer", "wolf", "bear", "smilodon", "mammoth" }; pitTrap.holdsAlive = true;
            pitTrap.triggerRadius = 1.7f; pitTrap.catchChance = 0.9f; pitTrap.breakChance = 0f;
            pitTrap.awayAnimal = "reindeer"; pitTrap.awayPerHour = 0.015f; pitTrap.baitIds = new[] { "fly_agaric" };
            pitTrap.spoilHours = 48f; pitTrap.digSeconds = 15f; pitTrap.digTool = digger; pitTrap.digStamina = 60f;
            pitTrap.sinkDepth = 2.1f; pitTrap.animalHurt = 0.35f; pitTrap.playerHurt = 30f;
            pitTrap.resetCost = new List<ItemAmount> { new ItemAmount(stick, 3), new ItemAmount(leaves, 6) };
            pitTrap.repairCost = new List<ItemAmount>();
            pit.buildPrefab = BuildPitTrap(pitTrap);

            foreach (var r in new[] { snare, pit }) ItemIconBaker.BakeRecipe(r);
            EditorUtility.SetDirty(snareTrap); EditorUtility.SetDirty(pitTrap);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }

        private static TrapDefinition TrapAsset(string id) => BuildUtil.LoadOrCreate<TrapDefinition>($"{DataDir}/Trap_{id}.asset");

        private static GameObject BuildDiggingStick(ItemDefinition item)
        {
            var go = new GameObject("PF_Item_digging_stick");
            var part = BlenderPart("Items/SM_Item_DiggingStick.fbx", "SM_Item_DiggingStick", "Mesh", go.transform,
                new[] { BlenderMaterial("Item_DiggingStick") }, false);
            var bounds = LocalBounds(part);
            var size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var c = go.AddComponent<CapsuleCollider>();
            c.direction = 2; c.center = bounds.center; c.radius = Mathf.Max(size.x, size.y) * 0.5f; c.height = size.z;
            var wi = go.AddComponent<WorldItem>();
            wi.item = item; wi.count = 1;
            return BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_digging_stick.prefab");
        }

        private static GameObject TrapPart(Transform root, string model, string bake, bool shadows) =>
            BlenderPart($"Props/{model}.fbx", model, model.Substring(3), root, new[] { BlenderMaterial(bake) }, shadows);

        /// <summary>The parts stand in holders, so the script may turn and scale them without losing the import rotation.</summary>
        private static GameObject Holder(Transform root, string name, string model, string bake, bool shadows)
        {
            var holder = BuildUtil.Child(name, root, Vector3.zero);
            TrapPart(holder.transform, model, bake, shadows);
            return holder;
        }

        private static void Wire(Trap trap, TrapDefinition definition, GameObject set, GameObject open, GameObject caught)
        {
            var so = new SerializedObject(trap);
            so.FindProperty("definition").objectReferenceValue = definition;
            so.FindProperty("setView").objectReferenceValue = set;
            so.FindProperty("openView").objectReferenceValue = open;
            so.FindProperty("catchView").objectReferenceValue = caught;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BuildSnare(TrapDefinition definition)
        {
            var root = new GameObject("PF_Snare");
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0.06f, 0.14f, 0f); box.size = new Vector3(0.5f, 0.28f, 0.12f);
            var noose = Holder(root.transform, "Noose", "SM_Snare", "Snare", true);
            var dead = BuildUtil.Child("Catch", root.transform, Vector3.zero);
            // the hare itself, lying in the noose: its looks only
            var spawner = AssetDatabase.FindAssets("t:Prefab PF_Hare").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).First(g => g.GetComponent<AI.HareBrain>() != null);
            var hare = Object.Instantiate(spawner, dead.transform);
            foreach (var mb in hare.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var c in hare.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var a in hare.GetComponentsInChildren<NavMeshAgent>(true)) Object.DestroyImmediate(a);
            foreach (var ps in hare.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(ps.gameObject);
            hare.transform.localPosition = new Vector3(0f, 0.08f, 0.1f);
            hare.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Wire(root.AddComponent<Trap>(), definition, noose, null, dead);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_Snare.prefab");
        }

        private static GameObject BuildPitTrap(TrapDefinition definition)
        {
            var root = new GameObject("PF_PitTrap");
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.05f, 0f); box.size = new Vector3(2.8f, 0.1f, 2.8f);
            var cover = Holder(root.transform, "Cover", "SM_PitCover", "PitCover", true);
            var hole = Holder(root.transform, "Hole", "SM_PitHole", "PitHole", false);
            Wire(root.AddComponent<Trap>(), definition, cover, hole, null);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_PitTrap.prefab");
        }
    }
}

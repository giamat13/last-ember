using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>Branch shelter (#49): the leaves item, the lean-to (Blender/tools/le_shelter.py) and its recipe.</summary>
    public static partial class PrototypeBuilder
    {
        private static Material ModelMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{ModelMatDir}/M_{name}.mat");

        private static void SetUpLeavesItem(ItemDefinition it)
        {
            it.id = "leaves"; it.displayName = "Leaves"; it.category = ItemCategory.Material; it.weightKg = 0.03f; it.maxStack = 40;
            it.iconColor = new Color(0.42f, 0.55f, 0.22f); it.damage = 1f; it.fuelMinutes = 4f; it.smokeMinutes = 3f; // green leaves on a fire: thick signal smoke (#97)
            it.heldPosition = Vector3.zero; it.heldEuler = new Vector3(-35f, 0f, 0f);
        }

        private static void SetUpLeanToRecipe(RecipeDefinition r, ItemDefinition stick, ItemDefinition leaves)
        {
            r.id = "lean_to"; r.displayName = "Branch shelter"; r.craftSeconds = 0f; r.output = null; r.outputCount = 1;
            r.ingredients = new List<ItemAmount> { new ItemAmount(stick, 10), new ItemAmount(leaves, 15) };
            r.tools = new List<ItemDefinition>(); r.prerequisites = new List<string>();
            r.tier = 1;
            r.canTakeApart = true;
            r.idea = "Branches leaned on a pole and covered with leaves would keep the wind and the cold off at night.";
            // certain: a cold night with the branches and leaves in the bag always brings it
            r.certain = true; r.delayMinutes = 10f; r.deadlineHours = 24f; r.sleepFactor = 1f; r.chance = 0.3f;
            r.cues = new List<IdeaCue>
            {
                new IdeaCue(CueType.ColdNight, true), new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true)
            };
        }

        private static void SetUpBerryBushLeaves(Harvestable hv, ItemDefinition leaves)
        {
            hv.bonus = leaves; hv.bonusChance = 0.4f; hv.bonusMax = 2;
        }

        /// <summary>Lean-to: the ridge stands over the origin, the roof runs down to the ground behind (sign of bounds.z).
        /// Posts block, the roof is a sloped box on Ignore Raycast so you can still aim at a bed under it.</summary>
        private static GameObject BuildLeanTo() =>
            BlenderLodPrefab("Structures/SM_LeanTo.fbx", PrefabDir + "/Structures/PF_LeanTo.prefab",
                new[] { ModelMat("Bark_Spruce"), ModelMat("Foliage_Spruce"), ModelMat("Foliage_Birch") },
                new[] { 0.15f, 0.05f, 0.01f }, false, (g, bounds) =>
                {
                    const float ridgeH = 1.8f, depth = 2.4f, width = 3.2f, postX = width / 2f - 0.3f; // le_shelter.py LT_H, LT_D, LT_W
                    float back = Mathf.Sign(bounds.center.z);
                    foreach (float x in new[] { -postX, postX })
                    {
                        var post = g.AddComponent<BoxCollider>();
                        post.center = new Vector3(x, ridgeH * 0.5f, 0f);
                        post.size = new Vector3(0.12f, ridgeH, 0.12f);
                    }
                    var roof = new GameObject("Roof") { layer = LayerIgnoreRaycast };
                    roof.transform.SetParent(g.transform, false);
                    roof.transform.localPosition = new Vector3(0f, ridgeH * 0.5f, back * depth * 0.5f);
                    roof.transform.localRotation = Quaternion.Euler(back * Mathf.Atan2(ridgeH, depth) * Mathf.Rad2Deg, 0f, 0f);
                    roof.AddComponent<BoxCollider>().size = new Vector3(width, 0.1f, Mathf.Sqrt(ridgeH * ridgeH + depth * depth));
                    var shelter = g.AddComponent<Shelter>();
                    shelter.insideCenter = new Vector3(0f, ridgeH * 0.45f, back * depth * 0.42f);
                    shelter.insideSize = new Vector3(width - 0.3f, ridgeH * 0.9f, depth * 0.8f);
                });

        private static GameObject BuildLeavesPrefab(ItemDefinition item)
        {
            var go = new GameObject("PF_Item_leaves");
            var part = BlenderPart("Items/SM_Item_Leaves.fbx", "SM_Item_Leaves", "Mesh", go.transform, new[] { ModelMat("Foliage_Birch") }, false);
            var bounds = LocalBounds(part);
            var c = go.AddComponent<BoxCollider>();
            c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var wi = go.AddComponent<WorldItem>();
            wi.item = item; wi.count = 1;
            item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_leaves.prefab");
            EditorUtility.SetDirty(item);
            return item.worldPrefab;
        }

        private static void SetUpHideTentRecipe(RecipeDefinition r, ItemDefinition hide, ItemDefinition stick)
        {
            r.id = "hide_tent"; r.displayName = "Hide tent"; r.craftSeconds = 0f; r.output = null; r.outputCount = 1;
            r.ingredients = new List<ItemAmount> { new ItemAmount(hide, 4), new ItemAmount(stick, 6) };
            r.tools = new List<ItemDefinition>(); r.prerequisites = new List<string> { "lean_to" };
            r.tier = 5;
            r.canTakeApart = true;
            r.idea = "Hides stretched round leaning poles would make a home that holds the warmth, and it could be moved.";
            r.certain = true; r.delayMinutes = 10f; r.deadlineHours = 24f; r.sleepFactor = 1f; r.chance = 0.3f;
            r.cues = new List<IdeaCue>
            {
                new IdeaCue(CueType.ColdNight, true), new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true)
            };
        }

        /// <summary>Hide tent: round, its middle at the origin, the door towards -Z of the model (le_shelter.py).
        /// Walls are boxes on Ignore Raycast, so you can still aim at a bed inside.</summary>
        private static GameObject BuildHideTent() =>
            BlenderLodPrefab("Structures/SM_HideTent.fbx", PrefabDir + "/Structures/PF_HideTent.prefab",
                new[] { ModelMat("Bark_Spruce"), BuiltMaterial("Item_Hide") },
                new[] { 0.15f, 0.05f, 0.01f }, false, (g, bounds) =>
                {
                    const float radius = 2f, top = 3f, wall = 2.65f; // le_shelter.py hide_tent_mesh
                    // the door is the wall with no hide at knee height: ask the model, not the FBX axis rules
                    var filter = g.GetComponentInChildren<MeshFilter>();
                    var vertices = filter.sharedMesh.vertices.Select(v => filter.transform.localRotation * v)
                        .Where(v => v.y > 0.2f && v.y < 1.2f).ToList();
                    float door = Enumerable.Range(0, 12).Select(k => k * 30f)
                        .OrderBy(yaw => vertices.Count(v => Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, yaw)) < 20f)).First();
                    float slope = Mathf.Atan2(radius, top) * Mathf.Rad2Deg;
                    for (int i = 1; i < 6; i++) // 0 is the door
                        foreach (var (from, to) in new[] { (0f, 1.2f), (1.2f, wall) }) // two boxes, so the walls narrow like the cone
                        {
                            var turn = Quaternion.Euler(0f, door + 60f * i, 0f);
                            var go = new GameObject("Wall") { layer = LayerIgnoreRaycast };
                            go.transform.SetParent(g.transform, false);
                            float mid = (from + to) * 0.5f, width = radius * (1f - mid / top);
                            go.transform.localPosition = turn * new Vector3(0f, mid, width * Mathf.Cos(Mathf.PI / 6f));
                            go.transform.localRotation = turn * Quaternion.Euler(-slope, 0f, 0f);
                            go.AddComponent<BoxCollider>().size = new Vector3(width, (to - from) / Mathf.Cos(slope * Mathf.Deg2Rad), 0.06f);
                        }
                    var shelter = g.AddComponent<Shelter>();
                    shelter.hide = true;
                    shelter.insideCenter = new Vector3(0f, 1f, 0f);
                    shelter.insideSize = new Vector3(2.8f, 2f, 2.8f);
                });

        /// <summary>For -executeMethod: only the hide tent (#72), without rebuilding the whole prototype.</summary>
        public static void BuildHideTentOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_hide_tent.asset");
            SetUpHideTentRecipe(r, db.items.Find(i => i != null && i.id == "hide"), db.items.Find(i => i != null && i.id == "stick"));
            r.buildPrefab = BuildHideTent();
            EditorUtility.SetDirty(r);
            if (!db.recipes.Contains(r)) db.recipes.Add(r);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }

        /// <summary>For -executeMethod / script run: only the shelter assets, without rebuilding the whole prototype.</summary>
        public static void BuildShelterOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var leaves = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_leaves.asset");
            SetUpLeavesItem(leaves);
            BuildLeavesPrefab(leaves);
            ItemIconBaker.Bake(leaves);
            if (!db.items.Contains(leaves)) db.items.Add(leaves);

            var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_lean_to.asset");
            SetUpLeanToRecipe(r, db.items.Find(i => i != null && i.id == "stick"), leaves);
            r.buildPrefab = BuildLeanTo();
            EditorUtility.SetDirty(r);
            if (!db.recipes.Contains(r)) db.recipes.Add(r);
            EditorUtility.SetDirty(db);

            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabDir + "/World/PF_BerryBush.prefab"))
                SetUpBerryBushLeaves(scope.prefabContentsRoot.GetComponent<Harvestable>(), leaves);
            AssetDatabase.SaveAssets();
        }
    }
}

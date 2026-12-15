using UnityEditor;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Brown bear (#63): the item it gives, its definition and prefab. Model: Blender/tools/le_creatures.py (bear_parts).
    /// A brown bear, not a cave bear: cave bears were gone ~24,000 years ago and lived mostly on plants.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Data step: the thick fur (so the item database lists it).</summary>
        private static void BuildBearItems(Build b)
        {
            var fur = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_bear_fur.asset");
            fur.id = "bear_fur"; fur.displayName = "Thick bear fur"; fur.category = ItemCategory.Material;
            fur.weightKg = 7f; fur.maxStack = 1; fur.iconColor = new Color(0.32f, 0.22f, 0.14f); fur.damage = 2f; fur.isSkin = true;
            fur.heldPosition = Vector3.zero;
            b.items[fur.id] = fur;
        }

        /// <summary>Item step: the fur lying on the ground (the hide model in the bear's dark brown).</summary>
        private static void BuildBearItemPrefab(Build b)
        {
            var item = b.items["bear_fur"];
            var go = new GameObject("PF_Item_bear_fur");
            var part = BlenderPart("Items/SM_Item_Hide.fbx", "SM_Item_Hide", "Mesh", go.transform,
                new[] { Tinted("Item_Hide", "Item_BearFur", new Color(0.42f, 0.3f, 0.2f)) }, false);
            part.transform.localScale *= 1.5f;
            var bounds = LocalBounds(part);
            var c = go.AddComponent<BoxCollider>();
            c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var wi = go.AddComponent<LastEmber.World.WorldItem>();
            wi.item = item; wi.count = 1;
            item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_bear_fur.prefab");
            EditorUtility.SetDirty(item);
        }

        private static AnimalDefinition BuildBearDefinition(Build b)
        {
            var d = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_Bear.asset");
            d.id = "bear"; d.displayName = "Brown bear"; d.health = 160f;
            d.bleedSecondsPerDamage = 1.5f; d.bloodScale = 1.4f;
            d.walkSpeed = 1.3f; d.runSpeed = 8.5f; d.turnSpeed = 200f;
            d.sprintSeconds = 0f;
            d.sightRange = 20f; d.sightAngle = 200f; d.nightSightMultiplier = 0.5f; d.fogSightFactor = 0.6f; d.hearing = 1f; d.smellRange = 40f; d.suspicionSeconds = 1f;
            d.wanderRadius = 30f; d.fleeDistance = 50f; d.fleeHealthFraction = 0.25f; d.preyIds = new[] { "reindeer" }; d.foodIds = new[] { "wild_apple", "wild_pear", "wild_cherries", "rowan_berries" };
            d.predator = true; d.attackDamage = 35f; d.attackRange = 2.1f; d.attackCooldown = 1.8f; d.circleRadius = 8f; d.fearsFire = true;
            d.drops = new[]
            {
                new ItemAmount { item = b.items["raw_meat"], count = 12 },
                new ItemAmount { item = b.items["bear_fur"], count = 1 },
                new ItemAmount { item = b.items["sinew"], count = 3 },

                new ItemAmount { item = b.items["fat"], count = 6 },
                new ItemAmount { item = b.items["bone"], count = 3 },
            };
            d.butcherSeconds = 12f;
            EditorUtility.SetDirty(d);
            return d;
        }

        private static GameObject BuildBear(Build b)
        {
            b.bear = BuildBearDefinition(b);
            var root = new GameObject("PF_Bear");
            AnimalRoot(root, 0.6f, 1.2f, 12f, 200f, 1.6f);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.45f; col.height = 2.1f; col.center = new Vector3(0, 0.8f, 0.05f);

            // Blender model (le_creatures.py): rigid parts, each mesh's origin at its pivot.
            const string fbx = "Animals/SM_Bear.fbx";
            var mats = new[] { BlenderMaterial("Bear") };
            Transform P(string n, Transform parent, Vector3 pos) => AnimalPart(fbx, n, parent, pos, mats, true);
            var body = P("SK_Bear_Body", root.transform, new Vector3(0, 0.85f, 0));
            var head = P("SK_Bear_Head", body, new Vector3(0, 0.01f, 0.93f));
            VitalSpot(head, new Vector3(0, 0.02f, 0.08f), 0.2f);
            var fl = new[] { P("Leg_FL", root.transform, new Vector3(-0.21f, 0.6f, 0.45f)), P("Leg_FR", root.transform, new Vector3(0.21f, 0.6f, 0.45f)) };
            var bl = new[] { P("Leg_BL", root.transform, new Vector3(-0.2f, 0.62f, -0.55f)), P("Leg_BR", root.transform, new Vector3(0.2f, 0.62f, -0.55f)) };
            P("SK_Bear_Tail", body, new Vector3(0, 0.01f, -0.78f));

            var brain = root.AddComponent<BearBrain>();
            BuildUtil.Set(brain, "bloodPrefab", BloodPrefab());
            BuildUtil.Set(brain, "definition", b.bear);
            BuildUtil.Set(brain, "onFire", OnFireFx(b, root.transform, 0.9f));
            BuildUtil.Set(brain, "fishLeftover", b.items["fish_salmon"]);
            var gait = root.AddComponent<AnimalGait>();
            BuildUtil.Set(gait, "body", body);
            BuildUtil.Set(gait, "head", head);
            BuildUtil.Set(gait, "frontLegs", fl);
            BuildUtil.Set(gait, "backLegs", bl);
            BuildUtil.Set(gait, "hop", false);
            BuildUtil.Set(gait, "strideMeters", 1.9f);
            BuildUtil.Set(gait, "legSwingDegrees", 28f);
            BuildUtil.Set(gait, "bobMeters", 0.04f);
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Bear.prefab");
        }
    }
}

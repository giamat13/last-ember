using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.AI;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Reindeer (#202, #34) and the bone and antler tools (#82, #137). Model: Blender/tools/le_creatures.py
    /// (reindeer_parts); tools: Blender/tools/le_antler.py. Hunted with spears; a fly agaric draws them in (#203).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Data step: the antler and the three new tools.</summary>
        private static void BuildReindeerItems(Build b)
        {
            ItemDefinition I(string id, string name, ItemCategory cat, float kg, int stack, Color c)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = cat; it.weightKg = kg; it.maxStack = stack; it.iconColor = c;
                it.heldPosition = Vector3.zero;
                b.items[id] = it;
                return it;
            }
            var antler = I("antler", "Reindeer antler", ItemCategory.Material, 1.2f, 4, new Color(0.62f, 0.52f, 0.38f));
            antler.damage = 9f;
            var awl = I("bone_awl", "Bone awl", ItemCategory.Tool, 0.05f, 1, new Color(0.84f, 0.78f, 0.62f));
            awl.damage = 6f; awl.reach = 1.3f; awl.durability = 60;
            var needle = I("bone_needle", "Bone needle", ItemCategory.Tool, 0.01f, 5, new Color(0.86f, 0.8f, 0.66f));
            needle.damage = 1f; needle.heldScale = 1.6f;
            // heavy tine on a handle: a strong blow, and it bites into ice far better than a fist or a stick
            var pick = I("antler_pick", "Antler pick", ItemCategory.Tool, 1.6f, 1, new Color(0.55f, 0.45f, 0.32f));
            pick.damage = 14f; pick.reach = 1.8f; pick.durability = 80; pick.iceDamageFactor = 2.5f;
            pick.heldPosition = new Vector3(0f, 0.12f, 0f);
        }

        private static AnimalDefinition BuildReindeerDefinition(Build b)
        {
            var d = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_Reindeer.asset");
            d.id = "reindeer"; d.displayName = "Reindeer"; d.health = 90f; d.hurtSound = "snort";
            d.bleedSecondsPerDamage = 3f;
            d.walkSpeed = 1.4f; d.runSpeed = 12f; d.turnSpeed = 280f;
            d.sprintSeconds = 6f; d.recoverySeconds = 40f; d.recoveredFraction = 0.5f; d.tiredRunSpeed = 6f;
            d.foodIds = new[] { "wild_apple", "wild_pear", "wild_cherries", "rowan_berries" };
            d.sightRange = 35f; d.sightAngle = 300f; d.nightSightMultiplier = 0.6f; d.fogSightFactor = 0.5f;
            d.hearing = 1.4f; d.smellRange = 45f; d.suspicionSeconds = 0.5f;
            d.wanderRadius = 18f; d.fleeDistance = 90f; d.fleeHealthFraction = 1f;
            d.predator = false; d.attackDamage = 0f; d.fearsFire = true;
            d.drops = new[]
            {
                new ItemAmount { item = b.items["raw_meat"], count = 8 },
                new ItemAmount { item = b.items["hide"], count = 2 },
                new ItemAmount { item = b.items["bone"], count = 2 },
                new ItemAmount { item = b.items["sinew"], count = 2 },
                new ItemAmount { item = b.items["fat"], count = 2 },
            };
            d.coldSeasonDrops = new[] { new ItemAmount { item = b.items["antler"], count = 2 } };
            d.butcherSeconds = 12f;
            EditorUtility.SetDirty(d);
            return d;
        }

        /// <summary>A drop of blood: a flat, dark red blob (pooled by BloodDrop).</summary>
        private static BloodDrop bloodDrop;
        private static BloodDrop BloodPrefab() => bloodDrop != null ? bloodDrop : bloodDrop = BuildBloodDrop();

        private static BloodDrop BuildBloodDrop()
        {
            var mat = BuildUtil.LitMaterial(MatDir + "/M_Blood.mat", new Color(0.22f, 0.02f, 0.02f), null, 0.75f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "PF_BloodDrop";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(0.05f, 0.004f, 0.035f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<BloodDrop>();
            return BuildUtil.SavePrefab(go, $"{PrefabDir}/World/PF_BloodDrop.prefab").GetComponent<BloodDrop>();
        }

        private static GameObject BuildReindeer(Build b)
        {
            var def = BuildReindeerDefinition(b);
            var root = new GameObject("PF_Reindeer");
            AnimalRoot(root, 0.45f, 1.5f, 30f, 280f, 1f);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.32f; col.height = 1.7f; col.center = new Vector3(0, 1.0f, 0f);

            // Blender model (le_creatures.py reindeer_parts): rigid parts, each mesh's origin at its pivot.
            const string fbx = "Animals/SM_Reindeer.fbx";
            var mats = new[] { BlenderMaterial("Reindeer") };
            Transform P(string n, Transform parent, Vector3 pos) => AnimalPart(fbx, n, parent, pos, mats, true);
            var body = P("SK_Reindeer_Body", root.transform, new Vector3(0, 1.0f, 0));
            VitalSpot(body, new Vector3(0, -0.02f, 0.3f), 0.17f); // heart and lungs behind the shoulder
            var head = P("SK_Reindeer_Head", body, new Vector3(0, 0.45f, 0.82f));
            var fl = new[] { P("Leg_FL", root.transform, new Vector3(-0.14f, 0.82f, 0.42f)), P("Leg_FR", root.transform, new Vector3(0.14f, 0.82f, 0.42f)) };
            var bl = new[] { P("Leg_BL", root.transform, new Vector3(-0.14f, 0.82f, -0.55f)), P("Leg_BR", root.transform, new Vector3(0.14f, 0.82f, -0.55f)) };
            P("SK_Reindeer_Tail", body, new Vector3(0, -0.02f, -0.74f));

            var brain = root.AddComponent<ReindeerBrain>();
            BuildUtil.Set(brain, "definition", def);
            BuildUtil.Set(brain, "onFire", OnFireFx(b, root.transform, 1.2f));
            BuildUtil.Set(brain, "bloodPrefab", BloodPrefab());
            BuildUtil.Set(brain, "antler", b.items["antler"]);
            var gait = root.AddComponent<AnimalGait>();
            BuildUtil.Set(gait, "body", body);
            BuildUtil.Set(gait, "head", head);
            BuildUtil.Set(gait, "frontLegs", fl);
            BuildUtil.Set(gait, "backLegs", bl);
            BuildUtil.Set(gait, "hop", false);
            BuildUtil.Set(gait, "strideMeters", 1.5f);
            BuildUtil.Set(gait, "legSwingDegrees", 26f);
            BuildUtil.Set(gait, "bobMeters", 0.04f);
            BuildUtil.Set(gait, "grazeDipDegrees", 60f);
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Reindeer.prefab");
        }
    }
}

using UnityEditor;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Woolly mammoth: ivory, its definition and prefab. Model: Blender/tools/le_creatures.py (mammoth_parts).
    /// Herds of the steppe; a lone hunter can hardly bring one down (many hits, it charges when hurt).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Data step: ivory (so the item database lists it). Only a material for now.</summary>
        private static void BuildMammothItems(Build b)
        {
            var ivory = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_ivory.asset");
            ivory.id = "ivory"; ivory.displayName = "Mammoth ivory"; ivory.category = ItemCategory.Material;
            ivory.weightKg = 3f; ivory.maxStack = 4; ivory.iconColor = new Color(0.86f, 0.8f, 0.64f); ivory.damage = 6f;
            ivory.heldPosition = Vector3.zero;
            b.items[ivory.id] = ivory;
        }

        /// <summary>Item step: a piece of tusk lying on the ground (shortcut: the bone model, larger and ivory tinted; a tusk model later).</summary>
        private static void BuildMammothItemPrefab(Build b)
        {
            var item = b.items["ivory"];
            var go = new GameObject("PF_Item_ivory");
            var part = BlenderPart("Items/SM_Item_Bone.fbx", "SM_Item_Bone", "Mesh", go.transform,
                new[] { Tinted("Item_Bone", "Item_Ivory", new Color(1.05f, 0.98f, 0.82f)) }, false);
            part.transform.localScale *= 2.5f;
            var bounds = LocalBounds(part);
            var c = go.AddComponent<BoxCollider>();
            c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var wi = go.AddComponent<LastEmber.World.WorldItem>();
            wi.item = item; wi.count = 1;
            item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_ivory.prefab");
            EditorUtility.SetDirty(item);
        }

        private static AnimalDefinition BuildMammothDefinition(Build b)
        {
            var d = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_Mammoth.asset");
            d.id = "mammoth"; d.displayName = "Woolly mammoth"; d.health = 1500f; d.hurtSound = "trumpet";
            d.bleedSecondsPerDamage = 0.3f; d.bloodScale = 2f;
            d.walkSpeed = 1.1f; d.runSpeed = 7f; d.turnSpeed = 70f;
            d.sprintSeconds = 25f; d.recoverySeconds = 60f; d.recoveredFraction = 0.5f; d.tiredRunSpeed = 3.5f;
            d.sightRange = 18f; d.sightAngle = 240f; d.nightSightMultiplier = 0.5f; d.fogSightFactor = 0.4f;
            d.hearing = 1.6f; d.smellRange = 60f; d.suspicionSeconds = 1.5f;
            d.wanderRadius = 25f; d.fleeDistance = 80f; d.fleeHealthFraction = 0.2f;
            d.predator = false; d.attackDamage = 60f; d.attackRange = 3.5f; d.attackCooldown = 2.2f; d.fearsFire = true;
            d.drops = new[]
            {
                new ItemAmount { item = b.items["raw_meat"], count = 30 },
                new ItemAmount { item = b.items["hide"], count = 4 },
                new ItemAmount { item = b.items["bone"], count = 8 },
                new ItemAmount { item = b.items["ivory"], count = 2 },
                new ItemAmount { item = b.items["sinew"], count = 4 },
                new ItemAmount { item = b.items["fat"], count = 12 },
            };
            d.butcherSeconds = 40f;
            EditorUtility.SetDirty(d);
            return d;
        }

        private const string MammothHead = "SK_Mammoth_Head";

        /// <summary>The skull (#51).</summary>
        private static void MammothVitalSpot(Transform head) => VitalSpot(head, new Vector3(0f, 0.05f, 0.1f), 0.45f);

        private static GameObject BuildMammoth(Build b)
        {
            var def = BuildMammothDefinition(b);
            var root = new GameObject("PF_Mammoth");
            AnimalRoot(root, 1.3f, 3.3f, 4f, 70f, 3f);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 1.0f; col.height = 4.2f; col.center = new Vector3(0, 2.1f, 0f);

            // Blender model and clips (le_creatures.py + le_anim.py, #35).
            var bone = AnimalRig(root, "Mammoth", new[] { BlenderMaterial("Mammoth") }, 0.9f);
            MammothVitalSpot(bone(MammothHead));

            var brain = root.AddComponent<MammothBrain>();
            BuildUtil.Set(brain, "bloodPrefab", BloodPrefab());
            BuildUtil.Set(brain, "definition", def);
            BuildUtil.Set(brain, "onFire", OnFireFx(b, root.transform, 2.5f));
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Mammoth.prefab");
        }
    }
}

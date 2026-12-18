using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Sabre-tooth cat (#65): its two trophies (fur, fang), its definition and prefab. Model: Blender/tools/le_creatures.py
    /// (smilodon_parts). Smilodon fatalis lived in the Americas until about 10,000 years ago, so it fits an Ice Age world there.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Data step: the pelt and the sabre fang (so the item database lists them).</summary>
        private static void BuildSmilodonItems(Build b)
        {
            var fur = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_sabre_fur.asset");
            fur.id = "sabre_fur"; fur.displayName = "Sabre-tooth pelt"; fur.category = ItemCategory.Material;
            fur.weightKg = 5f; fur.maxStack = 1; fur.iconColor = new Color(0.45f, 0.3f, 0.15f); fur.damage = 2f; fur.isSkin = true;
            fur.heldPosition = Vector3.zero;
            b.items[fur.id] = fur;

            var fang = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_sabre_fang.asset");
            fang.id = "sabre_fang"; fang.displayName = "Sabre fang"; fang.category = ItemCategory.Material;
            fang.weightKg = 0.2f; fang.maxStack = 4; fang.iconColor = new Color(0.9f, 0.84f, 0.68f); fang.damage = 12f;
            fang.heldPosition = Vector3.zero;
            b.items[fang.id] = fang;
        }

        /// <summary>Item step: the pelt (the hide model in tawny) and the fang (the bone model, ivory tinted) on the ground.</summary>
        private static void BuildSmilodonItemPrefabs(Build b)
        {
            void Make(string id, string model, string bake, Color tint, float scale)
            {
                var item = b.items[id];
                var go = new GameObject("PF_Item_" + id);
                var part = BlenderPart($"Items/{model}.fbx", model, "Mesh", go.transform, new[] { Tinted(bake, "Item_" + id, tint) }, false);
                part.transform.localScale *= scale;
                var bounds = LocalBounds(part);
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<LastEmber.World.WorldItem>();
                wi.item = item; wi.count = 1;
                item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{id}.prefab");
                EditorUtility.SetDirty(item);
            }
            Make("sabre_fur", "SM_Item_Hide", "Item_Hide", new Color(0.55f, 0.38f, 0.2f), 1.3f);
            Make("sabre_fang", "SM_Item_Bone", "Item_Bone", new Color(1.05f, 0.98f, 0.82f), 0.7f);
        }

        private static AnimalDefinition BuildSmilodonDefinition(Build b)
        {
            var d = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_Smilodon.asset");
            d.id = "smilodon"; d.displayName = "Sabre-tooth cat"; d.health = 200f;
            d.trackKind = TrackKind.Paw;
            d.bleedSecondsPerDamage = 1.4f; d.bloodScale = 1.3f;
            d.walkSpeed = 1.5f; d.runSpeed = 11f; d.turnSpeed = 280f;
            d.sprintSeconds = 8f; d.recoverySeconds = 30f; d.tiredRunSpeed = 4f;
            d.sightRange = 45f; d.sightAngle = 130f; d.nightSightMultiplier = 0.85f; d.fogSightFactor = 0.5f; d.hearing = 1.1f; d.smellRange = 25f; d.suspicionSeconds = 0.8f;
            d.wanderRadius = 40f; d.fleeDistance = 55f; d.fleeHealthFraction = 0.3f;
            d.preyIds = new[] { "reindeer", "hare" }; d.foodIds = new string[0];
            d.predator = true; d.attackDamage = 40f; d.attackRange = 2.2f; d.attackCooldown = 1.6f; d.circleRadius = 8f; d.fearsFire = true;
            d.drops = new[]
            {
                new ItemAmount { item = b.items["raw_meat"], count = 10 },
                new ItemAmount { item = b.items["sabre_fur"], count = 1 },
                new ItemAmount { item = b.items["sabre_fang"], count = 2 },
                new ItemAmount { item = b.items["sinew"], count = 3 },
                new ItemAmount { item = b.items["fat"], count = 4 },
                new ItemAmount { item = b.items["bone"], count = 3 },
            };
            d.butcherSeconds = 11f;
            EditorUtility.SetDirty(d);
            return d;
        }

        private static GameObject BuildSmilodon(Build b)
        {
            var def = BuildSmilodonDefinition(b);
            var root = new GameObject("PF_Smilodon");
            AnimalRoot(root, 0.5f, 1.1f, 14f, 260f, 1.6f);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.4f; col.height = 1.9f; col.center = new Vector3(0, 0.7f, 0.05f);

            var bone = AnimalRig(root, "Smilodon", new[] { BlenderMaterial("Smilodon") }, 1.5f, 4.5f, 0.35f);
            VitalSpot(bone("SK_Smilodon_Head"), new Vector3(0, 0.02f, 0.08f), 0.18f);

            var brain = root.AddComponent<SmilodonBrain>();
            BuildUtil.Set(brain, "bloodPrefab", BloodPrefab());
            BuildUtil.Set(brain, "definition", def);
            BuildUtil.Set(brain, "onFire", OnFireFx(b, root.transform, 0.8f));
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Smilodon.prefab");
        }

        /// <summary>For -executeMethod without -nographics: the bag icons of the two trophies.</summary>
        [MenuItem("Last Ember/Bake Sabre Icons")]
        public static void BakeSabreIcons()
        {
            foreach (var id in new[] { "sabre_fur", "sabre_fang" })
                ItemIconBaker.Bake(AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset"));
            AssetDatabase.SaveAssets();
        }

        /// <summary>For -executeMethod: only the sabre-tooth cat, its items and its slot in the world scene, without rebuilding the whole prototype.</summary>
        [MenuItem("Last Ember/Build Sabre-tooth")]
        public static void BuildSmilodonOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var b = new Build { db = db };
            foreach (var it in db.items.Where(i => i != null)) b.items[it.id] = it;
            b.mats["FlameSheet"] = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_FlameSheet.mat");
            BuildSmilodonItems(b);
            BuildSmilodonItemPrefabs(b);
            foreach (var id in new[] { "sabre_fur", "sabre_fang" })
            {
                if (!db.items.Contains(b.items[id])) db.items.Add(b.items[id]);
                ItemIconBaker.Bake(b.items[id]);
            }
            EditorUtility.SetDirty(db);
            var prefab = BuildSmilodon(b);

            // the pit trap now catches it too (the asset the builder fills in BuildTraps)
            foreach (var guid in AssetDatabase.FindAssets("t:TrapDefinition"))
            {
                var trap = AssetDatabase.LoadAssetAtPath<TrapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (trap != null && trap.catches != null && trap.catches.Contains("bear") && !trap.catches.Contains("smilodon"))
                {
                    trap.catches = trap.catches.Concat(new[] { "smilodon" }).ToArray();
                    EditorUtility.SetDirty(trap);
                }
            }
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(SceneDir + "/World.unity", OpenSceneMode.Single);
            var spawner = Object.FindFirstObjectByType<AnimalSpawner>();
            if (spawner != null)
            {
                BuildUtil.Set(spawner, "smilodonPrefab", prefab.GetComponent<AnimalBrain>());
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            else Debug.LogError("[LastEmber] No AnimalSpawner in the world scene");
            AssetDatabase.SaveAssets();
        }
    }
}

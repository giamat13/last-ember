using System.Collections.Generic;
using System.Linq;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>Hidden valleys (#87): obsidian, its knife and spear, and the woolly rhinoceros (Blender/tools/le_beasts.py).</summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>For -executeMethod: adds the valley content to the built game without a full rebuild.</summary>
        [MenuItem("Last Ember/Build Valley")]
        public static void BuildValleyOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var b = new Build { db = db };
            foreach (var it in db.items.Where(i => i != null)) b.items[it.id] = it;
            b.mats["FlameSheet"] = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_FlameSheet.mat");

            // Copies of an existing item (grip, hand pose, sounds) with a black, glassy look.
            ItemDefinition Copy(string id, string name, string from, float damage, int durability, Color icon)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                var source = b.items[from];
                EditorUtility.CopySerialized(source, it);
                it.name = "Item_" + id; it.id = id; it.displayName = name; it.iconColor = icon; it.damage = damage; it.durability = durability;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(source.worldPrefab);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = "PF_Item_" + id;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = r.sharedMaterials.Select((m, n) => Glass(m, $"{id}_{n}")).ToArray();
                go.GetComponent<WorldItem>().item = it;
                it.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{id}.prefab");
                if (!db.items.Contains(it)) db.items.Add(it);
                b.items[id] = it;
                EditorUtility.SetDirty(it);
                return it;
            }
            var obsidian = Copy("obsidian", "Obsidian", "flint", 4f, 0, new Color(0.07f, 0.06f, 0.09f));
            var knife = Copy("obsidian_knife", "Obsidian knife", "stone_knife", 24f, 35, new Color(0.1f, 0.09f, 0.12f));
            var spear = Copy("obsidian_spear", "Obsidian spear", "stone_spear", 48f, 35, new Color(0.14f, 0.12f, 0.15f));

            void Recipe(ItemDefinition output, string from, string idea, params (string id, int n)[] ingredients)
            {
                var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{output.id}.asset");
                EditorUtility.CopySerialized(db.recipes.Find(x => x != null && x.id == from), r);
                r.name = "Recipe_" + output.id; r.id = output.id; r.displayName = output.displayName; r.output = output; r.idea = idea;
                r.ingredients = ingredients.Select(i => new ItemAmount(b.items[i.id], i.n)).ToList();
                r.prerequisites = new List<string> { from };
                if (!db.recipes.Contains(r)) db.recipes.Add(r);
                EditorUtility.SetDirty(r);
            }
            Recipe(knife, "stone_knife", "This black glass breaks to an edge sharper than any flint. It would be a fine, brittle knife.",
                ("obsidian", 1), ("stick", 1), ("string", 1));
            Recipe(spear, "stone_spear", "A point of black glass on a shaft would go through the thickest hide.",
                ("obsidian", 2), ("stick", 1), ("rope", 1));

            var world = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            world.obsidianPrefab = obsidian.worldPrefab;
            EditorUtility.SetDirty(world);
            foreach (var it in new[] { obsidian, knife, spear }) ItemIconBaker.Bake(it);
            EditorUtility.SetDirty(db);

            var prefab = BuildRhino(b);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(SceneDir + "/World.unity", OpenSceneMode.Single);
            var spawner = Object.FindFirstObjectByType<AnimalSpawner>();
            if (spawner != null)
            {
                BuildUtil.Set(spawner, "rhinoPrefab", prefab.GetComponent<AnimalBrain>());
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            else Debug.LogError("[LastEmber] No AnimalSpawner in the world scene");
            AssetDatabase.SaveAssets();
        }

        private static Material Glass(Material source, string name)
        {
            var m = new Material(source);
            m.SetColor("_BaseColor", new Color(0.16f, 0.14f, 0.19f));
            m.SetFloat("_Smoothness", 0.85f);
            return BuildUtil.SaveAsset(m, $"{ModelMatDir}/M_{name}.mat");
        }

        private static GameObject BuildRhino(Build b)
        {
            var d = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_Rhino.asset");
            d.id = "rhino"; d.displayName = "Woolly rhinoceros"; d.health = 900f; d.hurtSound = "trumpet";
            d.bleedSecondsPerDamage = 0.3f; d.bloodScale = 1.6f;
            d.walkSpeed = 1.2f; d.runSpeed = 8f; d.turnSpeed = 100f;
            d.sprintSeconds = 18f; d.recoverySeconds = 50f; d.recoveredFraction = 0.5f; d.tiredRunSpeed = 3.5f;
            d.sightRange = 14f; d.sightAngle = 220f; d.nightSightMultiplier = 0.6f; d.fogSightFactor = 0.4f;
            d.hearing = 1.5f; d.smellRange = 50f; d.suspicionSeconds = 1f;
            d.wanderRadius = 30f; d.fleeDistance = 60f; d.fleeHealthFraction = 0.15f;
            d.predator = false; d.attackDamage = 55f; d.attackRange = 3f; d.attackCooldown = 2f; d.fearsFire = true;
            d.drops = new[]
            {
                new ItemAmount { item = b.items["raw_meat"], count = 18 },
                new ItemAmount { item = b.items["hide"], count = 3 },
                new ItemAmount { item = b.items["bone"], count = 5 },
                new ItemAmount { item = b.items["sinew"], count = 3 },
                new ItemAmount { item = b.items["fat"], count = 7 },
            };
            d.butcherSeconds = 30f;
            EditorUtility.SetDirty(d);

            var root = new GameObject("PF_Rhino");
            AnimalRoot(root, 1f, 2.2f, 5f, 100f, 2.4f);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.8f; col.height = 3.6f; col.center = new Vector3(0f, 1.2f, 0f);
            var bone = AnimalRig(root, "Rhino", new[] { BlenderMaterial("Rhino") }, 0.8f);
            VitalSpot(bone("SK_Rhino_Head"), new Vector3(0f, 0.05f, 0.15f), 0.35f);
            var brain = root.AddComponent<MammothBrain>();
            BuildUtil.Set(brain, "bloodPrefab", BloodPrefab());
            BuildUtil.Set(brain, "definition", d);
            BuildUtil.Set(brain, "onFire", OnFireFx(b, root.transform, 1.8f));
            BuildUtil.Set(brain, "personalSpace", 30f);
            BuildUtil.Set(brain, "chargeDistance", 15f);
            BuildUtil.Set(brain, "walkAwayDistance", 0f);
            BuildUtil.Set(brain, "herdAlarmRadius", 25f);
            BuildUtil.Set(brain, "strikesPerCharge", 2);
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Rhino.prefab");
        }
    }
}

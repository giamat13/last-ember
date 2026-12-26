using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    public static partial class PrototypeBuilder
    {
        /// <summary>The tribe fire and the tribe store, without rebuilding the whole prototype.</summary>
        [MenuItem("Tools/Last Ember/Build Tribe Camp")]
        public static void BuildTribeOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition Get(string id) => db.items.Find(i => i != null && i.id == id);

            var store = TribeRecipe(db, TribeStore.RecipeId, "Tribe store",
                "Posts, a roof of hides, and one place for everything the camp brings in.",
                new ItemAmount(Get("stick"), 10), new ItemAmount(Get("rope"), 2), new ItemAmount(Get("hide"), 2));
            store.buildPrefab = BuildTribeStore(db);

            var fire = TribeRecipe(db, TribeFire.RecipeId, "Tribe fire",
                "One great fire, ringed with stones and places to sit: where a tribe gathers.",
                new ItemAmount(Get("stick"), 6), new ItemAmount(Get("stone"), 10));
            fire.buildPrefab = BuildTribeFire(db);

            EditorUtility.SetDirty(store);
            EditorUtility.SetDirty(fire);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }

        private static RecipeDefinition TribeRecipe(ItemDatabase db, string id, string name, string idea, params ItemAmount[] needs)
        {
            var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{id}.asset");
            r.id = id; r.displayName = name; r.craftSeconds = 0f; r.output = null; r.outputCount = 1;
            r.ingredients = new List<ItemAmount>(needs);
            r.tools = new List<ItemDefinition>();
            r.prerequisites = new List<string> { "campfire" };
            r.tier = 2; r.canTakeApart = true; r.idea = idea;
            // certain: by a fire with the wood in the bag, it comes
            r.certain = true; r.delayMinutes = 5f; r.deadlineHours = 6f;
            r.cues = new List<IdeaCue> { new IdeaCue(CueType.SeeFire, true), new IdeaCue(CueType.HoldMaterials, true) };
            if (!db.recipes.Contains(r)) db.recipes.Add(r);
            return r;
        }

        // Four posts under a roof of hides, with baskets standing beneath.
        private static GameObject BuildTribeStore(ItemDatabase db)
        {
            var root = new GameObject("PF_TribeStore");
            foreach (float x in new[] { -0.9f, 0.9f })
                foreach (float z in new[] { -0.55f, 0.55f })
                    Pole(root.transform, new Vector3(x, 0f, z), new Vector3(x, z < 0f ? 1.55f : 1.25f, z));
            var roof = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Structures/PF_Basket.prefab"));
            var basketLook = roof.transform.Find("Mesh").gameObject;
            foreach (var at in new[] { new Vector3(-0.5f, 0f, 0.1f), new Vector3(0f, 0f, -0.15f), new Vector3(0.52f, 0f, 0.12f) })
            {
                var basket = Object.Instantiate(basketLook, root.transform);
                basket.transform.localPosition = basketLook.transform.localPosition + at;
                basket.transform.localScale = basketLook.transform.localScale * 1.3f;
            }
            Object.DestroyImmediate(roof);
            // the roof: hides laid side by side over two rails, overlapping, sloping to the back
            foreach (float z in new[] { -0.55f, 0.55f })
                Pole(root.transform, new Vector3(-1.05f, z < 0f ? 1.55f : 1.25f, z), new Vector3(1.05f, z < 0f ? 1.55f : 1.25f, z));
            var hide = db.items.Find(i => i != null && i.id == "hide").worldPrefab;
            var slope = Quaternion.Euler(15f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                var skin = Object.Instantiate(hide);
                foreach (var c in skin.GetComponentsInChildren<Component>(true))
                    if (c is MonoBehaviour || c is Collider || c is Rigidbody) Object.DestroyImmediate(c);
                skin.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var all = skin.GetComponentsInChildren<Renderer>();
                var b = all[0].bounds;
                foreach (var r in all) b.Encapsulate(r.bounds);
                var scale = new Vector3(0.68f / b.size.x, 1f, 1.4f / b.size.z);
                var sheet = new GameObject("Hide").transform;
                sheet.SetParent(root.transform, false);
                skin.transform.SetParent(sheet, false);
                skin.transform.localScale = Vector3.Scale(skin.transform.localScale, scale);
                skin.transform.localPosition = -Vector3.Scale(b.center, scale);
                sheet.localPosition = new Vector3(-0.78f + i * 0.52f, 1.43f + (i % 2) * 0.025f, 0f);
                sheet.localRotation = slope;
            }
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.8f, 0f); col.size = new Vector3(1.9f, 1.6f, 1.2f);
            root.AddComponent<TribeStore>();
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_TribeStore.prefab");
        }

        // The campfire, as a TribeFire, ringed with stones and three logs to sit on.
        private static GameObject BuildTribeFire(ItemDatabase db)
        {
            var campfire = db.recipes.Find(r => r != null && r.id == "campfire").buildPrefab;
            var root = Object.Instantiate(campfire);
            root.name = "PF_TribeFire";
            // same component with the same settings, under the tribe's script
            var probe = new GameObject("probe");
            var script = MonoScript.FromMonoBehaviour(probe.AddComponent<TribeFire>());
            var so = new SerializedObject(root.GetComponent<Campfire>());
            so.FindProperty("m_Script").objectReferenceValue = script;
            so.ApplyModifiedPropertiesWithoutUndo();
            Object.DestroyImmediate(probe);

            var stone = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(db.items.Find(i => i != null && i.id == "stone").worldPrefab));
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                var s = Object.Instantiate(stone, root.transform);
                foreach (var c in s.GetComponentsInChildren<Component>(true))
                    if (c is MonoBehaviour || c is Collider || c is Rigidbody) Object.DestroyImmediate(c);
                s.transform.localPosition = new Vector3(Mathf.Cos(a), 0.02f, Mathf.Sin(a)) * 0.85f;
                s.transform.localRotation = Quaternion.Euler(0f, i * 67f, 0f);
                s.transform.localScale *= 1.6f + (i % 3) * 0.25f;
            }
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 30f) * Mathf.Deg2Rad;
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.7f + Vector3.up * 0.18f;
                var side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.6f;
                Pole(root.transform, at - side, at + side);
                var log = root.transform.GetChild(root.transform.childCount - 1);
                log.localScale = new Vector3(8f, 8f, 1f); // a stick fattened into a log
            }
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_TribeFire.prefab");
        }
    }
}

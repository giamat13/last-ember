using System.Collections.Generic;
using System.Linq;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>Bow, arrows and the feathers for them (#68).</summary>
    public static partial class PrototypeBuilder
    {
        public static void BuildBowOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition Get(string id) => db.items.Find(i => i != null && i.id == id);

            ItemDefinition Item(string id, string title, string description, ItemCategory category, float kg, int stack, Color color)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = title; it.description = description; it.category = category;
                it.weightKg = kg; it.maxStack = stack; it.iconColor = color;
                if (!db.items.Contains(it)) db.items.Add(it);
                return it;
            }
            void Prefab(ItemDefinition it, GameObject go, Bounds bounds)
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.02f, Vector3.one * 0.06f);
                var wi = go.AddComponent<WorldItem>();
                wi.item = it; wi.count = 1;
                it.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{it.id}.prefab");
                ItemIconBaker.Bake(it);
                EditorUtility.SetDirty(it);
                Debug.Log($"[LastEmber] {it.id} centre {bounds.center.ToString("F3")} size {bounds.size.ToString("F3")}");
            }

            var feather = Item("feather", "Feather", "Light and stiff. It keeps an arrow flying straight.", Get("string").category, 0.005f, 20, new Color(0.6f, 0.55f, 0.5f));
            var featherGo = new GameObject("PF_Item_feather");
            Prefab(feather, featherGo, LocalBounds(BlenderPart("Items/SM_Item_Feather.fbx", "SM_Item_Feather", "Mesh", featherGo.transform, new[] { BlenderMaterial("Item_Feather", 1f, true) }, false)));

            var arrow = Item("arrow", "Arrow", "A straight shaft with a stone point and feathers. It needs a bow.", ItemCategory.Weapon, 0.05f, 12, new Color(0.6f, 0.5f, 0.35f));
            arrow.damage = 5f; arrow.throwSpeed = 48f; arrow.arrowDamage = 40f;
            arrow.breakInGround = 0.05f; arrow.breakOnStone = 0.35f; arrow.breakInAnimal = 0.15f;
            var arrowGo = new GameObject("PF_Item_arrow");
            Prefab(arrow, arrowGo, LocalBounds(BlenderPart("Items/SM_Item_Arrow.fbx", "SM_Item_Arrow", "Mesh", arrowGo.transform, new[] { BlenderMaterial("Item_Arrow") }, false)));

            var bow = Item("bow", "Bow", "A bent branch and a sinew string. With arrows in the bag it kills from afar.", ItemCategory.Weapon, 0.8f, 1, new Color(0.5f, 0.36f, 0.22f));
            bow.shoots = arrow; bow.durability = 80; bow.damage = 4f; bow.grip = HandGrip.Bow;
            var bowGo = new GameObject("PF_Item_bow");
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/Items/SK_Item_Bow.fbx").GetComponentInChildren<SkinnedMeshRenderer>(true);
            var part = BuildUtil.Child("Mesh", bowGo.transform, src.transform.localPosition, src.transform.localRotation);
            part.transform.localScale = src.transform.localScale;
            var sk = part.AddComponent<SkinnedMeshRenderer>();
            sk.sharedMesh = src.sharedMesh; sk.sharedMaterials = new[] { BlenderMaterial("Item_Bow") };
            sk.updateWhenOffscreen = true;
            var toBow = Matrix4x4.TRS(part.transform.localPosition, part.transform.localRotation, part.transform.localScale);
            var verts = src.sharedMesh.vertices;
            var delta = new Vector3[verts.Length];
            src.sharedMesh.GetBlendShapeFrameVertices(0, 0, delta, null, null);
            // the middle of the string: the vertices the full draw moves most
            float far = delta.Max(d => d.magnitude) * 0.98f;
            var nock = Enumerable.Range(0, verts.Length).Where(i => delta[i].magnitude >= far).ToArray();
            bow.stringRest = nock.Aggregate(Vector3.zero, (s, i) => s + toBow.MultiplyPoint3x4(verts[i])) / nock.Length;
            bow.stringDrawn = nock.Aggregate(Vector3.zero, (s, i) => s + toBow.MultiplyPoint3x4(verts[i] + delta[i])) / nock.Length;
            Debug.Log($"[LastEmber] bow string {bow.stringRest.ToString("F3")} -> {bow.stringDrawn.ToString("F3")}");
            // the bow stands upright with its string to the archer, while the forearm comes from the side and below
            var forearm = new Vector3(0.42f, -0.2f, -0.88f);
            var arm = Quaternion.LookRotation(-forearm, Vector3.Cross(forearm, Vector3.up));
            bow.heldEuler = (Quaternion.Inverse(arm) * Quaternion.LookRotation(Vector3.up, bow.stringRest.x > 0f ? Vector3.left : Vector3.right)).eulerAngles;
            var bb = new Bounds(toBow.MultiplyPoint3x4(verts[0]), Vector3.zero);
            foreach (var v in verts) bb.Encapsulate(toBow.MultiplyPoint3x4(v));
            Prefab(bow, bowGo, bb);

            var stick = Get("stick"); var sinew = Get("sinew"); var stone = Get("sharp_stone");
            CraftPiece Piece(ItemDefinition it, CraftHand hand, float from, float to) => new CraftPiece
            {
                model = it.worldPrefab, hand = hand, shown = new Vector2(from, to),
                position = hand == CraftHand.Left ? new Vector3(0f, 0.01f, 0f) : it.heldPosition + new Vector3(-0.03f, 0.01f, 0f),
                euler = hand == CraftHand.Left ? new Vector3(0f, 90f, 0f) : it.heldEuler, scale = hand == CraftHand.Left ? 1f : it.heldScale,
            };
            void Recipe(ItemDefinition it, int count, float seconds, string after, string idea, List<ItemAmount> parts, List<ItemDefinition> tools, params IdeaCue[] cues)
            {
                var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{it.id}.asset");
                r.id = it.id; r.displayName = it.displayName; r.tier = 4; r.output = it; r.outputCount = count; r.craftSeconds = seconds;
                r.ingredients = parts; r.tools = tools; r.prerequisites = new List<string> { after }; r.idea = idea;
                r.certain = true; r.delayMinutes = 10f; r.deadlineHours = 24f;
                r.cues = new List<IdeaCue>(cues);
                r.motion = WorkMotion.Carve;
                r.pieces = new List<CraftPiece> { Piece(stick, CraftHand.Left, 0f, 0.6f), Piece(stone, CraftHand.Right, 0f, 0.6f), Piece(it, CraftHand.Left, 0.6f, 1f), Piece(sinew, CraftHand.Right, 0.6f, 1f) };
                if (!db.recipes.Contains(r)) db.recipes.Add(r);
                EditorUtility.SetDirty(r);
            }
            Recipe(bow, 1, 20f, "string", "A bent branch wants to spring back. A cord across it could throw a small spear farther than my arm.",
                new List<ItemAmount> { new ItemAmount(stick, 2), new ItemAmount(sinew, 2), new ItemAmount(Get("string"), 1) }, new List<ItemDefinition> { stone },
                new IdeaCue(CueType.HoldMaterials, true), new IdeaCue(CueType.Combine, true));
            Recipe(arrow, 4, 14f, "bow", "Feathers at the tail would keep a thin shaft flying straight.",
                new List<ItemAmount> { new ItemAmount(stick, 2), new ItemAmount(sinew, 1), new ItemAmount(stone, 1) { alt = Get("flint_blade") }, new ItemAmount(feather, 2) }, new List<ItemDefinition>(),
                new IdeaCue(CueType.HoldMaterials, false), new IdeaCue(CueType.Combine, false));

            foreach (var guid in AssetDatabase.FindAssets("PF_Bird t:Prefab", new[] { PrefabDir + "/Animals" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                var bird = root.GetComponent<Bird>();
                if (bird != null)
                {
                    var so = new SerializedObject(bird);
                    so.FindProperty("feather").objectReferenceValue = feather;
                    so.FindProperty("featherCount").intValue = 3;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                PrefabUtility.UnloadPrefabContents(root);
            }
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Making an item shows it being made (#164). The finished item models are split into their loose parts
    /// (handle, head, lashing...) so the parts can come together in the hands; carved items get a rough "Blank"
    /// blend shape (blunt, thicker) that the carving takes away; the flint core comes from Blender
    /// (Blender/tools/le_craft.py). Then every hand-made recipe gets its pieces and its work motion.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        private const string CraftPrefabDir = PrefabDir + "/Craft";
        private const string CraftMeshDir = MeshDir + "/Craft";

        [MenuItem("Tools/Last Ember/Build Craft Visuals")]
        public static void BuildCraftVisualsOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            ItemDefinition I(string id) => db.items.Find(i => i != null && i.id == id) ?? throw new Exception("[LastEmber] No item " + id);
            RecipeDefinition R(string id) => AssetDatabase.LoadAssetAtPath<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{id}.asset");
            AddCraftHands();
            BuildCraftRecipes(I, R);
            AssetDatabase.SaveAssets();
            Debug.Log("[LastEmber] Craft visuals built.");
        }

        // ------------------------------------------------------------------ player

        /// <summary>The left fist gets an anchor like the right one, and the hands get the craft visual.</summary>
        private static void AddCraftHands()
        {
            const string path = PrefabDir + "/Player/PF_Player.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var hands = root.GetComponentInChildren<FirstPersonHands>(true);
                var left = hands.transform.Find("LeftArm");
                var right = hands.transform.Find("RightArm");
                var leftAnchor = left.Find("LeftHandAnchor");
                if (leftAnchor == null) leftAnchor = BuildUtil.Child("LeftHandAnchor", left, LeftHandAnchorPos).transform;
                leftAnchor.localPosition = LeftHandAnchorPos;
                leftAnchor.gameObject.layer = LayerFP;
                WireCraftVisual(hands.gameObject, right.Find("HandAnchor"), leftAnchor);
                // the work motions as tuned in code (the prefab keeps its own copy otherwise)
                var fresh = new GameObject("tmp").AddComponent<FirstPersonHands>();
                var field = typeof(FirstPersonHands).GetField("workShapes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                field.SetValue(hands, field.GetValue(fresh));
                UnityEngine.Object.DestroyImmediate(fresh.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>The hollow of the left fist: the arm mesh is the right one mirrored, so the same point.</summary>
        private static readonly Vector3 LeftHandAnchorPos = new Vector3(0f, -0.034f, 0.084f);

        private static void WireCraftVisual(GameObject handsGo, Transform rightAnchor, Transform leftAnchor)
        {
            var visual = handsGo.GetComponent<CraftVisual>() ?? handsGo.AddComponent<CraftVisual>();
            BuildUtil.Set(visual, "rightAnchor", rightAnchor);
            BuildUtil.Set(visual, "leftAnchor", leftAnchor);
        }

        // ------------------------------------------------------------------ models

        /// <summary>Triangle groups of a mesh that do not share a vertex position (the loose parts).</summary>
        public static List<List<int>> LooseParts(Mesh m)
        {
            var v = m.vertices; var t = m.triangles;
            var parent = Enumerable.Range(0, v.Length).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 20000f);
                if (weld.TryGetValue(key, out int j)) parent[Find(i)] = Find(j); else weld[key] = i;
            }
            for (int i = 0; i < t.Length; i += 3) { parent[Find(t[i + 1])] = Find(t[i]); parent[Find(t[i + 2])] = Find(t[i]); }
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < t.Length; i += 3)
            {
                int r = Find(t[i]);
                if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>();
                g.Add(i / 3);
            }
            return groups.Values.ToList();
        }

        /// <summary>A copy of the mesh with only the given triangles (and the vertices they use).</summary>
        private static Mesh SubsetMesh(Mesh src, IEnumerable<int> tris, string name)
        {
            var t = src.triangles; var v = src.vertices; var n = src.normals; var tan = src.tangents; var uv = src.uv;
            var map = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>(); var nu = new List<Vector2>();
            var idx = new List<int>();
            foreach (int f in tris)
                for (int k = 0; k < 3; k++)
                {
                    int o = t[f * 3 + k];
                    if (!map.TryGetValue(o, out int i))
                    {
                        map[o] = i = nv.Count;
                        nv.Add(v[o]); nn.Add(n[o]);
                        if (tan.Length > 0) nt.Add(tan[o]);
                        if (uv.Length > 0) nu.Add(uv[o]);
                    }
                    idx.Add(i);
                }
            var m = new Mesh { name = name };
            m.SetVertices(nv); m.SetNormals(nn);
            if (nt.Count > 0) m.SetTangents(nt);
            if (nu.Count > 0) m.SetUVs(0, nu);
            m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh SaveCraftMesh(Mesh m)
        {
            string path = $"{CraftMeshDir}/{m.name}.asset";
            ProjectSetup.EnsureFolder(CraftMeshDir);
            // blend shapes do not survive copying into an existing asset: replace it (its prefab is rebuilt with it)
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>The item's mesh and how its world model places it.</summary>
        private static (MeshFilter filter, Material[] mats) ItemMesh(ItemDefinition item)
        {
            var mf = item.worldPrefab.GetComponentsInChildren<MeshFilter>(true).First();
            return (mf, mf.GetComponent<MeshRenderer>().sharedMaterials);
        }

        /// <summary>The item's model split into named parts (children), each its own mesh with the item's material.</summary>
        private static GameObject SplitModel(ItemDefinition item, Func<Bounds, int, string> group)
        {
            var (src, mats) = ItemMesh(item);
            var mesh = src.sharedMesh;
            var v = mesh.vertices; var t = mesh.triangles;
            var byName = new Dictionary<string, List<int>>();
            foreach (var part in LooseParts(mesh))
            {
                var b = new Bounds(v[t[part[0] * 3]], Vector3.zero);
                foreach (int f in part) for (int k = 0; k < 3; k++) b.Encapsulate(v[t[f * 3 + k]]);
                string name = group(b, part.Count);
                if (!byName.TryGetValue(name, out var list)) byName[name] = list = new List<int>();
                list.AddRange(part);
            }
            var root = new GameObject("PF_Craft_" + item.id);
            foreach (var kv in byName.OrderBy(k => k.Key))
            {
                var m = SaveCraftMesh(SubsetMesh(mesh, kv.Value, $"SM_Craft_{item.id}_{kv.Key}"));
                var go = BuildUtil.MeshObject(kv.Key, root.transform, m, mats, src.transform.localPosition, src.transform.localRotation, false);
                go.transform.localScale = src.transform.localScale;
            }
            return BuildUtil.SavePrefab(root, $"{CraftPrefabDir}/PF_Craft_{item.id}.prefab");
        }

        /// <summary>
        /// The finished item with a "Blank" blend shape: the rough piece it was carved from - a little thicker all
        /// over and blunt where the point will be (the thinner end of its longest axis, from tipFrom of its length).
        /// </summary>
        private static GameObject CarvedModel(ItemDefinition item, float tipFrom, float rough)
        {
            var (src, mats) = ItemMesh(item);
            var mesh = UnityEngine.Object.Instantiate(src.sharedMesh);
            mesh.name = $"SM_Craft_{item.id}_Carve";
            mesh.ClearBlendShapes();
            var v = mesh.vertices; var n = mesh.normals;
            var b = mesh.bounds;
            int ax = b.size.x > b.size.y ? (b.size.x > b.size.z ? 0 : 2) : (b.size.y > b.size.z ? 1 : 2);
            float lo = b.min[ax], len = b.size[ax];
            Vector3 Radial(Vector3 p) { var r = p - b.center; r[ax] = 0f; return r; }
            // the point is at the end whose last tenth is thinner
            float Thick(bool high) => v.Where(p => ((p[ax] - lo) / len > 0.9f) == high && ((p[ax] - lo) / len < 0.1f) != high)
                .Select(p => Radial(p).magnitude).DefaultIfEmpty(0f).Average();
            bool tipHigh = Thick(true) < Thick(false);
            float A(Vector3 p) { float a = (p[ax] - lo) / len; return tipHigh ? a : 1f - a; }
            // radius of the piece where the point starts, and the last place that is still that thick
            float r0 = v.Where(p => Mathf.Abs(A(p) - tipFrom) < 0.04f).Select(p => Radial(p).magnitude).DefaultIfEmpty(0.01f).Max();
            float cap = v.Where(p => Radial(p).magnitude >= r0 * 0.55f).Select(A).DefaultIfEmpty(1f).Max();
            var delta = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var p = v[i];
                float a = A(p);
                var q = p;
                if (a > tipFrom)
                {
                    var r = Radial(p);
                    float k = Mathf.InverseLerp(tipFrom, 1f, a);
                    if (r.magnitude > 1e-5f) q += r.normalized * Mathf.Max(0f, Mathf.Lerp(r.magnitude, r0, k) - r.magnitude);
                    float aq = Mathf.Min(a, cap);
                    q[ax] = lo + (tipHigh ? aq : 1f - aq) * len;
                }
                q += n[i] * rough;
                delta[i] = q - p;
            }
            mesh.AddBlendShapeFrame("Blank", 100f, delta, null, null);
            mesh.RecalculateBounds();
            SaveCraftMesh(mesh);
            var root = new GameObject("PF_Craft_" + item.id + "_Carve");
            var go = BuildUtil.Child("Mesh", root.transform, src.transform.localPosition, src.transform.localRotation);
            go.transform.localScale = src.transform.localScale;
            var sk = go.AddComponent<SkinnedMeshRenderer>();
            sk.sharedMesh = mesh; sk.sharedMaterials = mats;
            sk.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sk.updateWhenOffscreen = true;
            sk.SetBlendShapeWeight(0, 100f);
            return BuildUtil.SavePrefab(root, $"{CraftPrefabDir}/PF_Craft_{item.id}_Carve.prefab");
        }

        /// <summary>The splint's sticks and cords, named so they can come one by one.</summary>
        private static GameObject SplintParts(ItemDefinition splint)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(splint.worldPrefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "PF_Craft_splint";
            int sticks = 0, cords = 0;
            foreach (Transform part in go.transform)
            {
                bool stick = part.GetComponentInChildren<MeshFilter>().sharedMesh.name.Contains("Stick");
                part.name = stick ? (sticks++ == 0 ? "StickA" : "StickB") : (cords++ == 0 ? "CordA" : "CordB");
            }
            foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>()) UnityEngine.Object.DestroyImmediate(mb);
            return BuildUtil.SavePrefab(go, $"{CraftPrefabDir}/PF_Craft_splint.prefab");
        }

        /// <summary>A stone flint core after the first flakes are struck off (Blender/tools/le_craft.py).</summary>
        private static GameObject FlintCore()
        {
            var root = new GameObject("PF_Craft_FlintCore");
            BlenderPart("Items/SM_Craft_FlintCore.fbx", "SM_Craft_FlintCore", "Mesh", root.transform,
                new[] { BuiltMaterial("Item_Stone"), BuiltMaterial("Item_SharpStone") }, false);
            return BuildUtil.SavePrefab(root, $"{CraftPrefabDir}/PF_Craft_FlintCore.prefab");
        }

        // ------------------------------------------------------------------ recipes

        private static void BuildCraftRecipes(Func<string, ItemDefinition> I, Func<string, RecipeDefinition> R)
        {
            var stick = I("stick"); var stone = I("stone"); var sharp = I("sharp_stone"); var rope = I("rope");
            var stringItem = I("string"); var grass = I("grass"); var bone = I("bone"); var sinew = I("sinew");
            var antler = I("antler"); var bark = I("birch_bark"); var fungus = I("tinder_fungus"); var awl = I("bone_awl");

            var axe = SplitModel(I("stone_axe"), (b, n) => b.size.z > 0.5f ? "Shaft" : b.size.y > 0.15f ? "Head" : b.center.z > 0.1f ? "Grip" : "Lash");
            var stoneSpear = SplitModel(I("stone_spear"), (b, n) => b.center.z > 0.5f ? "Head" : "Shaft");
            var pick = SplitModel(I("antler_pick"), (b, n) => b.size.z > 0.4f ? "Shaft" : b.size.y > 0.2f ? "Head" : "Lash");
            var torch = SplitModel(I("torch"), (b, n) => b.size.z > 0.5f ? "Shaft" : n == 300 ? (b.center.z < 0.2f ? "BindLow" : "BindHigh") : "Grass");
            var rod = SplitModel(I("fishing_rod"), (b, n) => b.size.z > 1f ? "Rod" : "Hook");
            var carrier = SplitModel(I("ember_carrier"), (b, n) => n > 500 ? "Body" : b.size.x > 0.09f ? "Rim" : "Stitches");
            var ropeParts = SplitModel(I("rope"), (b, n) => n == 994 ? "Knot" : "Cord");
            var stringParts = SplitModel(I("string"), (b, n) => n == 994 ? "Knot" : "Cord");
            var basket = SplitModel(I("basket"), (b, n) => b.size.z < 0.05f ? "Handle" : "Body");
            var splint = SplintParts(I("splint"));
            var spearCarve = CarvedModel(I("spear"), 0.82f, 0.0015f);
            var diggerCarve = CarvedModel(I("digging_stick"), 0.8f, 0.002f);
            var awlCarve = CarvedModel(awl, 0.55f, 0.0015f);
            var hookCarve = CarvedModel(I("bone_hook"), 0.7f, 0.0012f);
            var needleCarve = CarvedModel(I("bone_needle"), 0.6f, 0.0008f);
            var core = FlintCore();

            // Poses: the work piece lies across the left fist; the right hand holds the tool or material as it
            // would hold that item (its own held pose), so they meet in front of the chest.
            var across = new Vector3(0f, 90f, 0f);     // model +Z through the fist toward the right hand
            var acrossBack = new Vector3(0f, -90f, 0f); // model -Z toward the right hand
            var list = new List<CraftPiece>();
            CraftPiece Add(GameObject model, CraftHand hand, Vector3 pos, Vector3 euler, float from, float to, string part = null, float scale = 1f)
            {
                var p = new CraftPiece { model = model, part = part, hand = hand, position = pos, euler = euler, scale = scale, shown = new Vector2(from, to) };
                list.Add(p);
                return p;
            }
            // the tool sticks out of the fist toward the work
            var toolOut = new Vector3(-0.03f, 0.01f, 0f);
            CraftPiece Tool(ItemDefinition item, float from = 0f, float to = 1f) =>
                Add(item.worldPrefab, CraftHand.Right, item.heldPosition + toolOut, item.heldEuler, from, to, null, item.heldScale);
            // material in the right hand that gets used up as it goes into the work
            CraftPiece UsedUp(ItemDefinition item, Vector3 axis, float from, float to)
            {
                var p = Tool(item, from, to);
                p.reveal = true; p.revealAxis = axis; p.revealRange = new Vector2(1f, 0.05f);
                return p;
            }
            // a part that grows into place between from and until, then stays whole
            void Grow(GameObject model, string part, Vector3 pos, Vector3 euler, Vector3 axis, float from, float until, float scale = 1f, float start = 0f)
            {
                var p = Add(model, CraftHand.Left, pos, euler, from, until, part, scale);
                p.reveal = true; p.revealAxis = axis; p.revealRange = new Vector2(start, 1f);
                if (until < 1f) Add(model, CraftHand.Left, pos, euler, until, 1f, part, scale);
            }
            void Set(string id, WorkMotion motion)
            {
                var r = R(id);
                r.motion = motion;
                r.pieces = new List<CraftPiece>(list);
                EditorUtility.SetDirty(r);
                list.Clear();
            }

            var palm = new Vector3(0.04f, 0.015f, 0f);     // a small piece held out of the fist, between the hands
            var lowPalm = new Vector3(0f, -0.1f, 0.06f); // below the hands, on the lap
            var fwd = Vector3.forward; var up = Vector3.up; var right = Vector3.right;

            // Knapping: a stone struck against a stone; the core shows its scars, then the flake comes off.
            Add(stone.worldPrefab, CraftHand.Left, palm, Vector3.zero, 0f, 0.35f);
            Add(core, CraftHand.Left, palm, Vector3.zero, 0.35f, 0.95f);
            Add(sharp.worldPrefab, CraftHand.Left, palm + new Vector3(0f, 0.025f, 0f), Vector3.zero, 0.9f, 1f).comeFrom = new Vector3(0f, -0.02f, 0f);
            Tool(stone);
            Set("sharp_stone", WorkMotion.Knap);

            // Carving: the point appears under the sharp stone.
            var shaftPose = new Vector3(0f, 0.01f, 0f);
            // the point by the right hand, the shaft reaching down and forward to the ground (not hidden behind the forearm)
            // (anchor-local turn measured at the work pose: the point toward the right hand and the eye)
            var tipRot = Quaternion.Euler(332.5f, 107f, 36.8f);
            var tipDir = tipRot * Vector3.forward;
            Add(spearCarve, CraftHand.Left, shaftPose - tipDir * 0.66f, tipRot.eulerAngles, 0f, 1f).carve = true;
            Tool(sharp);
            Set("spear", WorkMotion.Carve);
            Add(diggerCarve, CraftHand.Left, shaftPose - tipDir * 0.3f, (tipRot * Quaternion.Euler(0f, 180f, 0f)).eulerAngles, 0f, 1f).carve = true;
            Tool(sharp);
            Set("digging_stick", WorkMotion.Carve);
            foreach (var (id, carved, scale) in new[] { ("bone_awl", awlCarve, 1f), ("bone_hook", hookCarve, 1.6f), ("bone_needle", needleCarve, 1.6f) })
            {
                Add(bone.worldPrefab, CraftHand.Left, palm, across, 0f, 0.2f);
                Add(carved, CraftHand.Left, palm + new Vector3(0.02f, 0.01f, 0f), across, 0.2f, 1f, null, scale).carve = true;
                if (id == "bone_needle") { Tool(sharp, 0f, 0.75f); Tool(awl, 0.75f, 1f); } // the eye is bored with the awl
                else Tool(sharp);
                Set(id, WorkMotion.Carve);
            }

            // Twisting: the fibres are used up as the cord grows out of the hands.
            UsedUp(grass, fwd, 0f, 0.95f);
            Grow(stringParts, "Cord", palm, across, fwd, 0f, 0.95f, 1f, 0.05f);
            Add(stringParts, CraftHand.Left, palm, across, 0.85f, 1f, "Knot");
            Set("string", WorkMotion.Twist);
            for (int i = 0; i < 4; i++) UsedUp(stringItem, fwd, i * 0.24f, (i + 1) * 0.24f);
            Grow(ropeParts, "Cord", palm, Vector3.zero, right, 0f, 0.96f, 1f, 0.05f);
            Add(ropeParts, CraftHand.Left, palm, Vector3.zero, 0.9f, 1f, "Knot");
            Set("rope", WorkMotion.Twist);

            // Weaving: the basket rises round by round from the cord, then gets its handle.
            for (int i = 0; i < 3; i++) UsedUp(rope, right, i * 0.28f, (i + 1) * 0.28f);
            Grow(basket, "Body", lowPalm, Vector3.zero, up, 0f, 0.85f, 0.8f, 0.04f);
            Grow(basket, "Handle", lowPalm, Vector3.zero, right, 0.85f, 1f, 0.8f);
            Set("basket", WorkMotion.Weave);

            // Lashing: the parts come together and the binding winds on.
            var handle = new Vector3(-0.15f, 0.01f, 0f);    // the working end just past the fist, by the right hand
            Add(torch, CraftHand.Left, handle, across, 0f, 1f, "Shaft");
            UsedUp(grass, fwd, 0f, 0.45f);
            Grow(torch, "Grass", handle, across, fwd, 0.05f, 0.5f);
            UsedUp(rope, right, 0.5f, 1f);
            Grow(torch, "BindLow", handle, across, up, 0.5f, 0.75f);
            Grow(torch, "BindHigh", handle, across, up, 0.75f, 1f);
            Set("torch", WorkMotion.Wrap);

            var headFrom = new Vector3(0.12f, 0.03f, 0f);
            var axeAt = new Vector3(-0.17f, 0.01f, 0f);
            Add(axe, CraftHand.Left, axeAt, acrossBack, 0f, 1f, "Shaft");
            Tool(sharp, 0f, 0.12f);
            Add(axe, CraftHand.Left, axeAt, acrossBack, 0.12f, 1f, "Head").comeFrom = headFrom;
            UsedUp(sinew, fwd, 0.25f, 0.8f);
            Grow(axe, "Lash", axeAt, acrossBack, -fwd, 0.25f, 0.8f);
            Grow(axe, "Grip", axeAt, acrossBack, fwd, 0.8f, 1f);
            Set("stone_axe", WorkMotion.Wrap);

            var spearAt = new Vector3(-0.86f, 0.01f, 0f);
            Add(stoneSpear, CraftHand.Left, spearAt, across, 0f, 1f, "Shaft");
            Tool(sharp, 0f, 0.15f);
            Add(stoneSpear, CraftHand.Left, spearAt, across, 0.15f, 1f, "Head").comeFrom = headFrom;
            UsedUp(rope, right, 0.3f, 1f);
            Set("stone_spear", WorkMotion.Wrap);

            var pickAt = new Vector3(-0.15f, 0.01f, 0f);
            Add(pick, CraftHand.Left, pickAt, acrossBack, 0f, 1f, "Shaft");
            Tool(antler, 0f, 0.15f);
            Add(pick, CraftHand.Left, pickAt, acrossBack, 0.15f, 1f, "Head").comeFrom = headFrom;
            UsedUp(rope, right, 0.3f, 1f);
            Grow(pick, "Lash", pickAt, acrossBack, -fwd, 0.3f, 1f);
            Set("antler_pick", WorkMotion.Wrap);

            var rodAt = new Vector3(0.8f, 0.01f, 0f);       // held near the butt, the rod reaching out to the right
            Add(rod, CraftHand.Left, rodAt, acrossBack, 0f, 1f, "Rod");
            UsedUp(stringItem, fwd, 0f, 0.6f);
            Add(rod, CraftHand.Left, rodAt, acrossBack, 0.6f, 1f, "Hook").comeFrom = new Vector3(0.1f, 0.05f, 0f);
            Set("fishing_rod", WorkMotion.Wrap);

            var splintAt = new Vector3(-0.05f, 0.01f, 0f);
            Add(splint, CraftHand.Left, splintAt, across, 0f, 1f, "StickA", 1f);
            Add(splint, CraftHand.Left, splintAt, across, 0.05f, 1f, "StickB", 1f).comeFrom = new Vector3(0.1f, 0.04f, 0f);
            UsedUp(rope, right, 0.25f, 1f);
            Grow(splint, "CordA", splintAt, across, up, 0.3f, 0.65f);
            Grow(splint, "CordB", splintAt, across, up, 0.65f, 1f);
            Set("splint", WorkMotion.Wrap);

            // Ember carrier: bark is rolled round the tinder fungus and stitched, then capped.
            var onFist = new Vector3(0.03f, 0.07f, 0f);       // standing on top of the fist
            Add(fungus.worldPrefab, CraftHand.Left, palm, Vector3.zero, 0f, 0.2f, null, 0.6f);
            UsedUp(bark, right, 0f, 0.6f);
            Grow(carrier, "Body", onFist, Vector3.zero, up, 0.15f, 0.6f);
            Grow(carrier, "Stitches", onFist, Vector3.zero, up, 0.6f, 0.9f);
            Add(carrier, CraftHand.Left, onFist, Vector3.zero, 0.85f, 1f, "Rim").comeFrom = new Vector3(0f, 0.06f, 0f);
            Set("ember_carrier", WorkMotion.Wrap);

            // Bark cup (#28): a strip of bark is folded into a cone in the left fist, then sewn up the seam.
            var barkCup = I("bark_cup").worldPrefab;
            UsedUp(bark, right, 0f, 0.6f);
            Grow(barkCup, null, onFist, Vector3.zero, up, 0.1f, 0.65f);
            UsedUp(stringItem, right, 0.6f, 1f);
            Set("bark_cup", WorkMotion.Wrap);

            // Mud cup: a clod of mud is pinched up into a cup, then grass is pressed into the wall to bind it.
            var mudCup = I("mud_cup_wet").worldPrefab;
            UsedUp(I("mud"), right, 0f, 0.7f);
            Grow(mudCup, null, onFist, Vector3.zero, up, 0.05f, 0.75f);
            UsedUp(grass, right, 0.7f, 1f);
            Set("mud_cup_wet", WorkMotion.Twist);
        }
    }
}

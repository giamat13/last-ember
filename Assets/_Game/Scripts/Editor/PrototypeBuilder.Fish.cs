using UnityEditor;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// River fish: one raw and one cooked item per species, the swimming prefab and its FishDefinition.
    /// Models and textures come from Blender/tools/le_fish.py (Animals/SM_Fish_*.fbx, T_Fish_*[_Cooked]_BaseColor).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        private struct FishSpec
        {
            public string key, name;
            public Season season; public bool allYear; public float abundance; public Vector2Int school;
            public float health, minDepth, swim, dart, flee, home;
            public float kg; public int stack; public float cookedHunger;
            public Color icon;
            public float jump;
        }

        // Seasons follow each species' real spawning run in the rivers of Late Glacial Europe.
        private static readonly FishSpec[] FishSpecs =
        {
            new FishSpec { key = "Salmon", jump = 0.45f, name = "Salmon", season = Season.Autumn, abundance = 3f, school = new Vector2Int(2, 4),
                health = 16f, minDepth = 0.6f, swim = 0.7f, dart = 5f, flee = 3.5f, home = 10f, kg = 3.5f, stack = 2, cookedHunger = 60f,
                icon = new Color(0.55f, 0.58f, 0.62f) },
            new FishSpec { key = "Grayling", jump = 0.15f, name = "Grayling", season = Season.Spring, abundance = 3f, school = new Vector2Int(3, 6),
                health = 6f, minDepth = 0.3f, swim = 0.5f, dart = 4f, flee = 3.5f, home = 6f, kg = 0.5f, stack = 5, cookedHunger = 20f,
                icon = new Color(0.45f, 0.44f, 0.5f) },
            new FishSpec { key = "Pike", jump = 0.05f, name = "Pike", season = Season.Summer, abundance = 2f, school = new Vector2Int(1, 1),
                health = 14f, minDepth = 0.5f, swim = 0.25f, dart = 6f, flee = 2.5f, home = 4f, kg = 3f, stack = 2, cookedHunger = 50f,
                icon = new Color(0.25f, 0.32f, 0.12f) },
            new FishSpec { key = "Burbot", jump = 0f, name = "Burbot", season = Season.Winter, abundance = 2f, school = new Vector2Int(1, 2),
                health = 9f, minDepth = 0.6f, swim = 0.3f, dart = 3f, flee = 3f, home = 5f, kg = 1f, stack = 3, cookedHunger = 30f,
                icon = new Color(0.3f, 0.26f, 0.12f) },
            new FishSpec { key = "Trout", jump = 0.3f, name = "Brown trout", allYear = true, abundance = 1f, school = new Vector2Int(1, 2),
                health = 7f, minDepth = 0.3f, swim = 0.5f, dart = 4.5f, flee = 3.5f, home = 6f, kg = 0.6f, stack = 5, cookedHunger = 22f,
                icon = new Color(0.55f, 0.42f, 0.18f) },
        };

        private static string FishItemId(FishSpec s, bool cooked) => "fish_" + s.key.ToLowerInvariant() + (cooked ? "_cooked" : "");
        private static string SmokedFishId(FishSpec s) => "fish_" + s.key.ToLowerInvariant() + "_smoked";
        private static readonly Color SmokedTint = new Color(0.62f, 0.48f, 0.36f);

        /// <summary>Data step: the fish items (so the item database lists them).</summary>
        private static void BuildFishItems(Build b)
        {
            foreach (var s in FishSpecs)
            {
                ItemDefinition Make(bool cooked)
                {
                    string id = FishItemId(s, cooked);
                    var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                    it.id = id; it.displayName = cooked ? "Cooked " + s.name.ToLowerInvariant() : "Raw " + s.name.ToLowerInvariant();
                    it.category = ItemCategory.Food; it.weightKg = s.kg; it.maxStack = s.stack;
                    it.iconColor = cooked ? s.icon * 0.6f : s.icon;
                    it.damage = 2f + s.kg;
                    // raw fish fills less and can make you sick; fish spoils faster than meat
                    it.hungerRestore = cooked ? s.cookedHunger : s.cookedHunger * 0.4f;
                    it.poisonChance = cooked ? 0f : 0.2f;
                    it.spoilDays = cooked ? 2f : 1f;
                    it.heldPosition = Vector3.zero;
                    it.heldEuler = new Vector3(0f, 90f, 0f);
                    // a big fish is carried smaller in the hand view
                    it.heldScale = Mathf.Clamp(0.35f / Mathf.Max(0.3f, s.kg * 0.25f + 0.3f), 0.35f, 1f);
                    b.items[id] = it;
                    return it;
                }
                var cookedItem = Make(true);
                var raw = Make(false);
                raw.cookedResult = cookedItem;

                // Smoked on a rack by the fire: dry, half the weight, keeps for weeks (how fish runs were stored).
                string sid = SmokedFishId(s);
                var smoked = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{sid}.asset");
                smoked.id = sid; smoked.displayName = "Smoked " + s.name.ToLowerInvariant();
                smoked.category = ItemCategory.Food; smoked.weightKg = s.kg * 0.5f; smoked.maxStack = s.stack * 2;
                smoked.iconColor = s.icon * 0.45f; smoked.damage = 2f;
                smoked.hungerRestore = s.cookedHunger * 0.9f; smoked.poisonChance = 0f; smoked.spoilDays = 30f;
                smoked.heldPosition = cookedItem.heldPosition; smoked.heldEuler = cookedItem.heldEuler; smoked.heldScale = cookedItem.heldScale;
                b.items[sid] = smoked;
                raw.smokedResult = smoked;
            }
        }

        private static GameObject FishMesh(FishSpec s, bool cooked, Transform parent, bool shadows, Material mat = null)
        {
            mat = mat ?? BlenderMaterial("Fish_" + s.key + (cooked ? "_Cooked" : ""));
            return BlenderPart($"Animals/SM_Fish_{s.key}.fbx", "SM_Fish_" + s.key, "Mesh", parent, new[] { mat }, shadows);
        }

        /// <summary>Item step: the fish lying in the world (raw and cooked). Called before the icons are baked.</summary>
        private static void BuildFishItemPrefabs(Build b)
        {
            foreach (var s in FishSpecs)
                for (int v = 0; v < 3; v++)
                {
                    bool cooked = v > 0, smoked = v == 2;
                    var item = b.items[smoked ? SmokedFishId(s) : FishItemId(s, cooked)];
                    var go = new GameObject("PF_Item_" + item.id);
                    var part = FishMesh(s, cooked, go.transform, false,
                        smoked ? Tinted("Fish_" + s.key + "_Cooked", "Fish_" + s.key + "_Smoked", SmokedTint) : null);
                    // lying on its side
                    part.transform.localRotation = Quaternion.Euler(0f, 0f, 90f) * part.transform.localRotation;
                    var bounds = LocalBounds(part);
                    var c = go.AddComponent<BoxCollider>();
                    c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.02f, Vector3.one * 0.06f);
                    var wi = go.AddComponent<WorldItem>();
                    wi.item = item; wi.count = 1;
                    item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{item.id}.prefab");
                    EditorUtility.SetDirty(item);
                }
        }

        /// <summary>Prefab step: swimming fish and their definitions.</summary>
        private static FishDefinition[] BuildFish(Build b)
        {
            var defs = new FishDefinition[FishSpecs.Length];
            for (int i = 0; i < FishSpecs.Length; i++)
            {
                var s = FishSpecs[i];
                var root = new GameObject("PF_Fish_" + s.key);
                var part = FishMesh(s, false, root.transform, true);
                var bounds = LocalBounds(part);
                // a slightly fat capsule: a fish under moving water must be possible to hit
                var col = root.AddComponent<CapsuleCollider>();
                col.direction = 2; col.center = bounds.center;
                col.radius = Mathf.Max(bounds.size.x, bounds.size.y) * 0.6f; col.height = bounds.size.z;
                SkinFish(part, s.key);
                root.AddComponent<Fish>();
                BuildUtil.SetLayerRecursive(root, LayerAnimal);
                var prefab = BuildUtil.SavePrefab(root, $"{PrefabDir}/Animals/PF_Fish_{s.key}.prefab");

                var d = defs[i] = BuildUtil.LoadOrCreate<FishDefinition>($"{DataDir}/Animals/Fish_{s.key}.asset");
                d.id = s.key.ToLowerInvariant(); d.displayName = s.name.ToLowerInvariant();
                d.prefab = prefab.GetComponent<Fish>();
                d.item = b.items[FishItemId(s, false)];
                d.livesInBogs = s.key == "Pike"; d.season = s.season; d.allYear = s.allYear; d.abundance = s.abundance; d.schoolSize = s.school;
                d.health = s.health; d.minDepth = s.minDepth;
                d.jumpChance = s.jump;
                d.swimSpeed = s.swim; d.dartSpeed = s.dart; d.fleeRange = s.flee; d.homeRadius = s.home;
                EditorUtility.SetDirty(d);
            }
            return defs;
        }

        // Spine bones as a fraction of the body length from the snout: a stiff head, a bending rear half.
        private static readonly float[] SpineAt = { 0.28f, 0.45f, 0.6f, 0.74f, 0.87f };

        /// <summary>
        /// Turns the static fish mesh into a skinned one with a chain of spine bones from head to tail,
        /// so Fish can bend its body in a swimming wave. Weights blend linearly between neighbouring bones.
        /// </summary>
        private static void SkinFish(GameObject part, string key)
        {
            var mf = part.GetComponent<MeshFilter>();
            var mr = part.GetComponent<MeshRenderer>();
            // a plain copy of the arrays: an instantiated imported mesh kept only its indices when saved
            var src = mf.sharedMesh;
            var mesh = new Mesh { indexFormat = src.indexFormat };
            mesh.vertices = src.vertices; mesh.normals = src.normals; mesh.tangents = src.tangents;
            mesh.uv = src.uv; if (src.colors.Length > 0) mesh.colors = src.colors;
            mesh.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) mesh.SetTriangles(src.GetTriangles(s), s);
            mesh.bounds = src.bounds;
            mesh.name = "SK_Fish_" + key;
            var toRoot = part.transform.localToWorldMatrix; // the prefab root sits at the origin while building
            var verts = mesh.vertices;
            var t = new float[verts.Length];
            float zMin = float.MaxValue, zMax = float.MinValue;
            var centre = Vector3.zero;
            for (int i = 0; i < verts.Length; i++)
            {
                var w = toRoot.MultiplyPoint3x4(verts[i]);
                t[i] = w.z; centre += w;
                zMin = Mathf.Min(zMin, w.z); zMax = Mathf.Max(zMax, w.z);
            }
            centre /= Mathf.Max(1, verts.Length);
            float length = zMax - zMin;

            var bones = new Transform[SpineAt.Length];
            var bind = new Matrix4x4[SpineAt.Length];
            Transform parent = part.transform;
            for (int k = 0; k < bones.Length; k++)
            {
                var bone = new GameObject("Spine" + k).transform;
                bone.SetParent(parent, false);
                bone.position = new Vector3(centre.x, centre.y, zMax - SpineAt[k] * length);
                bone.rotation = Quaternion.identity;
                bind[k] = bone.worldToLocalMatrix * part.transform.localToWorldMatrix;
                bones[k] = parent = bone;
            }

            var weights = new BoneWeight[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                float f = (zMax - t[i]) / length;
                int j = 0;
                while (j < SpineAt.Length - 1 && f > SpineAt[j + 1]) j++;
                float u = j < SpineAt.Length - 1 ? Mathf.Clamp01((f - SpineAt[j]) / (SpineAt[j + 1] - SpineAt[j])) : 0f;
                u = u * u * (3f - 2f * u);
                int j1 = Mathf.Min(j + 1, SpineAt.Length - 1);
                weights[i] = new BoneWeight { boneIndex0 = j, weight0 = 1f - u, boneIndex1 = j1, weight1 = u };
            }
            mesh.boneWeights = weights;
            mesh.bindposes = bind;

            mesh = SaveMesh(mesh);


            var mats = mr.sharedMaterials;
            var shadows = mr.shadowCastingMode;
            Object.DestroyImmediate(mr);
            Object.DestroyImmediate(mf);
            var skin = part.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.sharedMaterials = mats;
            skin.shadowCastingMode = shadows;
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.quality = SkinQuality.Bone2;
            float local = length * 1.4f / Mathf.Max(0.0001f, bones[0].lossyScale.x);
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one * local);
        }

        /// <summary>A stick from the item model stretched between two points (rack poles).</summary>
        private static void Pole(Transform parent, Vector3 a, Vector3 c)
        {
            var pivot = BuildUtil.Child("Pole", parent, (a + c) * 0.5f).transform;
            pivot.localRotation = Quaternion.LookRotation(c - a);
            var part = BlenderPart("Items/SM_Item_Stick.fbx", "SM_Item_Stick", "Stick", pivot, new[] { BlenderMaterial("Item_Stick") }, true);
            var mb = part.GetComponent<MeshFilter>().sharedMesh.bounds;
            var sz = mb.size;
            var axis = sz.x >= sz.y && sz.x >= sz.z ? Vector3.right : sz.y >= sz.z ? Vector3.up : Vector3.forward;
            float scale = (c - a).magnitude / Vector3.Dot(sz, axis);
            part.transform.localRotation = Quaternion.FromToRotation(axis, Vector3.forward);
            part.transform.localScale = Vector3.one * scale;
            part.transform.localPosition = -(part.transform.localRotation * (mb.center * scale));
        }

        /// <summary>Two crossed pairs of legs and a bar on top, lashed with rope; four hooks along the bar.</summary>
        /// <summary>Flame, smoke, light and a little heat at the torch's head (its -Z end... the model's +Z after import).</summary>
        private static void AddTorchFlame(Build b, GameObject prefab)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            var bounds = LocalBounds(root.transform.Find("Mesh").gameObject);
            var flame = new GameObject("Flame").transform;
            flame.SetParent(root.transform, false);
            flame.localPosition = new Vector3(0f, 0f, bounds.max.z - 0.06f);
            var flames = Particles(flame, "Flames", Vector3.zero, b.mats["FlameSheet"], 24, ps =>
            {
                var m = ps.main;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
                m.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.82f, 1f), new Color(1f, 0.78f, 0.6f, 1f));
                m.gravityModifier = -0.05f;
                var e = ps.emission; e.rateOverTime = 30f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6f; sh.radius = 0.03f; sh.rotation = new Vector3(-90f, 0, 0);
                var sz = ps.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.3f)));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.72f, 0.5f), 0.6f), new GradientColorKey(new Color(1f, 0.42f, 0.22f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
                var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(g);
            });
            var smoke = Particles(flame, "Smoke", new Vector3(0f, 0.12f, 0f), b.mats["Smoke"], 20, ps =>
            {
                var m = ps.main;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                m.startColor = new Color(0.8f, 0.8f, 0.8f, 0.35f);
                m.gravityModifier = -0.03f;
                var e = ps.emission; e.rateOverTime = 5f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = 0.03f; sh.rotation = new Vector3(-90f, 0, 0);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.4f));
            });
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(flame, false);
            light.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            light.type = LightType.Point; light.color = new Color(1f, 0.62f, 0.32f); light.range = 8f; light.intensity = 1.8f;
            light.renderMode = LightRenderMode.ForcePixel;
            var heat = flame.gameObject.AddComponent<HeatSource>();
            // warms the hands a little; wolves keep their distance from it
            BuildUtil.Set(heat, "maxHeatC", 6f);
            BuildUtil.Set(heat, "radius", 1.5f);
            heat.fearRadius = 5f; heat.dryRadius = 0f; heat.burns = false;
            light.enabled = false; heat.enabled = false; // lit only while burning (TorchFlame)
            var tf = flame.gameObject.AddComponent<TorchFlame>();
            BuildUtil.Set(tf, "flameLight", light);
            BuildUtil.Set(tf, "flames", flames);
            BuildUtil.Set(tf, "smoke", smoke);
            BuildUtil.Set(tf, "heat", heat);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Ember carrier: a thin wisp of smoke, a rare spark and a faint red glow at its lid while the ember lives
        /// (TorchFlame drives it like a torch's flame). Too small to warm much or keep wolves off.</summary>
        private static void AddEmberGlow(Build b, GameObject prefab)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            var bounds = LocalBounds(root.transform.Find("Mesh").gameObject);
            var glow = new GameObject("Ember").transform;
            glow.SetParent(root.transform, false);
            glow.localPosition = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            var sparks = Particles(glow, "Sparks", Vector3.zero, b.mats["FlameSheet"], 6, ps =>
            {
                var m = ps.main;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.012f);
                m.startColor = new Color(1f, 0.45f, 0.15f, 1f);
                var e = ps.emission; e.rateOverTime = 1.5f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 15f; sh.radius = 0.02f; sh.rotation = new Vector3(-90f, 0, 0);
            });
            var smoke = Particles(glow, "Smoke", new Vector3(0f, 0.02f, 0f), b.mats["Smoke"], 12, ps =>
            {
                var m = ps.main;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                m.startColor = new Color(0.8f, 0.8f, 0.8f, 0.2f);
                m.gravityModifier = -0.02f;
                var e = ps.emission; e.rateOverTime = 3f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.015f; sh.rotation = new Vector3(-90f, 0, 0);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.5f));
            });
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(glow, false);
            light.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            light.type = LightType.Point; light.color = new Color(1f, 0.35f, 0.12f); light.range = 1.2f; light.intensity = 0.35f;
            var heat = glow.gameObject.AddComponent<HeatSource>();
            BuildUtil.Set(heat, "maxHeatC", 1f);
            BuildUtil.Set(heat, "radius", 0.5f);
            heat.fearRadius = 0f; heat.dryRadius = 0f; heat.burns = false;
            light.enabled = false; heat.enabled = false;
            var tf = glow.gameObject.AddComponent<TorchFlame>();
            BuildUtil.Set(tf, "flameLight", light);
            BuildUtil.Set(tf, "flames", sparks);
            BuildUtil.Set(tf, "smoke", smoke);
            BuildUtil.Set(tf, "heat", heat);
            BuildUtil.Set(tf, "lightIntensity", 0.35f);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static GameObject BuildPlacedBasket(Build b)
        {
            var root = new GameObject("PF_Basket");
            BlenderPart("Items/SM_Item_Basket.fbx", "SM_Item_Basket", "Mesh", root.transform, new[] { BlenderMaterial("Item_Basket") }, true);
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.2f, 0f); col.size = new Vector3(0.44f, 0.4f, 0.44f);
            BuildUtil.Set(root.AddComponent<Basket>(), "item", b.items["basket"]);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_Basket.prefab");
        }

        private static GameObject BuildSmokingRack(Build b)
        {
            var root = new GameObject("PF_SmokingRack");
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                Pole(root.transform, new Vector3(x, 0f, -0.4f), new Vector3(x, 1.45f, 0.1f));
                Pole(root.transform, new Vector3(x, 0f, 0.4f), new Vector3(x, 1.45f, -0.1f));
            }
            Pole(root.transform, new Vector3(-0.95f, 1.32f, 0f), new Vector3(0.95f, 1.32f, 0f));
            var hooks = new Transform[4];
            for (int i = 0; i < hooks.Length; i++)
                hooks[i] = BuildUtil.Child("Hook" + i, root.transform, new Vector3(-0.45f + 0.3f * i, 1.29f, 0f)).transform;
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.72f, 0f); col.size = new Vector3(1.8f, 1.45f, 0.8f);
            var rack = root.AddComponent<SmokingRack>();
            BuildUtil.Set(rack, "hooks", hooks);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_SmokingRack.prefab");
        }

        /// <summary>Flat rings spreading on the surface where a fish rises.</summary>
        private static ParticleSystem BuildRipples(Build b)
        {
            var root = new GameObject("PF_FishRipples");
            var mat = BuildUtil.TransparentMaterial(MatDir + "/M_RippleRing.mat", BuildUtil.ParticlesUnlit, Color.white, false, ProcTextures.RippleRing());
            var ps = Particles(root.transform, "Particles", Vector3.zero, mat, 40, s =>
            {
                var m = s.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
                m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
                m.startColor = new Color(0.85f, 0.9f, 0.95f, 0.55f);
                var e = s.emission; e.rateOverTime = 0f;
                var sh = s.shape; sh.enabled = false;
                var sz = s.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f, 0f, 4f), new Keyframe(1f, 4f, 1.5f, 0f)));
                var c = s.colorOverLifetime; c.enabled = true; c.color = FadeGradient(Color.white, Color.white);
                s.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            });
            return SaveEffect(root, ps);
        }

        /// <summary>Water thrown up when a fish leaps out and falls back.</summary>
        private static ParticleSystem BuildSplash(Build b)
        {
            var root = new GameObject("PF_FishSplash");
            var ps = Particles(root.transform, "Particles", Vector3.zero, b.mats["Smoke"], 80, s =>
            {
                var m = s.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
                m.startColor = new Color(0.88f, 0.92f, 0.95f, 0.8f);
                m.gravityModifier = 1f;
                var e = s.emission; e.rateOverTime = 0f;
                var sh = s.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 0.08f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var c = s.colorOverLifetime; c.enabled = true; c.color = FadeGradient(Color.white, new Color(0.8f, 0.86f, 0.9f));
                var r = s.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.5f;
            });
            return SaveEffect(root, ps);
        }
    }
}

using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>The things that lead to ideas: clues lying in the world, scratch marks, sparks and smoke.</summary>
    public static partial class PrototypeBuilder
    {
        private static void AddClue(GameObject go, CueType cue, float height)
        {
            var clue = go.AddComponent<IdeaClue>();
            clue.cue = cue;
            clue.height = height;
        }

        private static void BuildProgressPrefabs(Build b)
        {
            var p = b.progress;
            p.scratchPrefab = BuildScratch(b);
            p.carvingPrefab = BuildCarving();
            p.oldFirePrefab = BuildOldFire();
            p.smoulderPrefab = BuildSmoulder(b);
            p.scratchedRockPrefab = BuildScratchedRock(p.scratchPrefab);
            p.oldSpearPrefab = BuildOldSpear();
            p.sparkPrefab = BuildSparks(b);
            p.smokePuffPrefab = BuildSmokePuff(b);
            EditorUtility.SetDirty(p);
        }

        private static GameObject SaveHint(GameObject root) => BuildUtil.SavePrefab(root, $"{PrefabDir}/World/{root.name}.prefab");

        /// <summary>A material the model builders already made. Making it again would undo their tuning (ember glow).</summary>
        private static Material BuiltMaterial(string bake) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{ModelMatDir}/M_{bake}.mat") ?? BlenderMaterial(bake);

        /// <summary>A copy of a model's material in another tone (burnt, weathered).</summary>
        private static Material Tinted(string bake, string name, Color tint)
        {
            var m = new Material(BuiltMaterial(bake));
            m.SetColor("_BaseColor", tint);
            return BuildUtil.SaveAsset(m, $"{ModelMatDir}/M_{name}.mat");
        }

        private static GameObject BuildScratch(Build b)
        {
            var mat = BuildUtil.TransparentMaterial(MatDir + "/M_Scratch.mat", BuildUtil.Lit, Color.white, false, b.tex["scratch"], 0.1f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "PF_Scratch";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.18f;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return SaveHint(go);
        }

        /// <summary>A quad for a drawing carved into bark; each carving gets its own texture at runtime.</summary>
        private static GameObject BuildCarving()
        {
            var mat = BuildUtil.TransparentMaterial(MatDir + "/M_Carving.mat", BuildUtil.Lit, Color.white, false, null, 0.1f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "PF_Carving";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return SaveHint(go);
        }

        private static GameObject BuildOldFire()
        {
            var root = new GameObject("PF_OldFire");
            BlenderPart("Props/SM_Campfire.fbx", "SM_Campfire", "Pit", root.transform,
                new[] { Tinted("Campfire", "OldFire", new Color(0.5f, 0.48f, 0.46f)) }, true);
            root.AddComponent<GrassClearer>();
            AddClue(root, CueType.SeeFire, 0.15f);
            return SaveHint(root);
        }

        /// <summary>Wood still burning low where something set it alight.</summary>
        private static GameObject BuildSmoulder(Build b)
        {
            var root = new GameObject("PF_Smoulder");
            BlenderPart("Props/SM_Deadwood.fbx", "_LOD0", "Wood", root.transform,
                new[] { Tinted("Bark_Deadwood", "Charred", new Color(0.16f, 0.14f, 0.13f)) }, true);
            // The campfire's glowing ember bed, whose material BuildCampfire has already set up.
            var embers = BlenderPart("Props/SM_Campfire.fbx", "SM_Campfire_Embers", "Embers", root.transform,
                new[] { BuiltMaterial("Campfire_Embers") }, false);
            // Heaped a little higher than in a pit, so the glow shows between the sticks.
            embers.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            embers.transform.localScale *= 1.4f;
            Particles(root.transform, "Smoke", new Vector3(0f, 0.3f, 0f), b.mats["Smoke"], 30, ps =>
            {
                var m = ps.main;
                m.playOnAwake = true;
                m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                m.startColor = new Color(0.85f, 0.85f, 0.85f, 0.55f);
                m.gravityModifier = -0.04f;
                var e = ps.emission; e.rateOverTime = 4f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.25f; sh.rotation = new Vector3(-90f, 0, 0);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.8f));
                var c = ps.colorOverLifetime; c.enabled = true; c.color = FadeGradient(new Color(0.45f, 0.45f, 0.45f), new Color(0.65f, 0.65f, 0.68f));
                Smoke(ps);
            });
            root.AddComponent<GrassClearer>();
            AddClue(root, CueType.SeeFire, 0.6f);
            return SaveHint(root);
        }

        private static GameObject BuildScratchedRock(GameObject scratch)
        {
            var root = new GameObject("PF_ScratchedRock");
            var part = BlenderPart("Rocks/SM_Rock_Medium_A.fbx", "_LOD0", "Rock", root.transform,
                new[] { RockMaterial() }, true);
            var bounds = part.GetComponent<Renderer>().bounds;
            // Cuts on three sides, laid on the real surface, so some face whoever walks up.
            var surface = part.AddComponent<MeshCollider>();
            surface.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            float reach = bounds.extents.magnitude + 1f;
            for (int i = 0; i < 9; i++)
            {
                var from = Quaternion.Euler(0f, i / 3 * 120f + (i % 3 - 1) * 14f, 0f) * Vector3.forward * reach;
                var origin = new Vector3(bounds.center.x, bounds.center.y + (i % 2) * bounds.extents.y * 0.25f, bounds.center.z) + from;
                if (!surface.Raycast(new Ray(origin, -from.normalized), out var hit, reach * 2f)) continue;
                var mark = (GameObject)PrefabUtility.InstantiatePrefab(scratch, root.transform);
                mark.transform.SetPositionAndRotation(hit.point + hit.normal * 0.008f,
                    Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, i * 47f));
            }
            Object.DestroyImmediate(surface);
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = Vector3.Scale(bounds.size, new Vector3(0.85f, 1f, 0.85f));
            root.AddComponent<SurfaceTag>().stone = true;
            AddClue(root, CueType.SeeScratch, bounds.center.y);
            return SaveHint(root);
        }

        /// <summary>A weathered spear left lying, its butt sunk into the earth. Nothing to pick up.</summary>
        private static GameObject BuildOldSpear()
        {
            var root = new GameObject("PF_OldSpear");
            var part = BlenderPart("Items/SM_Item_Spear.fbx", "SM_Item_Spear", "Shaft", root.transform,
                new[] { Tinted("Item_Spear", "OldSpear", new Color(0.6f, 0.56f, 0.52f)) }, true);
            part.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            part.transform.localRotation = Quaternion.Euler(-7f, 0f, 12f) * part.transform.localRotation;
            AddClue(root, CueType.SeeOldTool, 0.2f);
            return SaveHint(root);
        }

        private static ParticleSystem BuildSparks(Build b)
        {
            var root = new GameObject("PF_Sparks");
            var ps = Particles(root.transform, "Particles", Vector3.zero, b.mats["Flame"], 80, s =>
            {
                var m = s.main;
                m.playOnAwake = true;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.025f);
                m.startColor = new Color(1f, 0.75f, 0.35f, 1f);
                m.gravityModifier = 1f;
                var e = s.emission; e.rateOverTime = 0f;
                var sh = s.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.02f;
                var c = s.colorOverLifetime; c.enabled = true; c.color = FadeGradient(new Color(1f, 0.9f, 0.6f), new Color(1f, 0.35f, 0.05f));
                var r = s.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 2f;
            });
            return SaveEffect(root, ps);
        }

        private static ParticleSystem BuildSmokePuff(Build b)
        {
            var root = new GameObject("PF_SmokePuff");
            var ps = Particles(root.transform, "Particles", Vector3.zero, b.mats["Smoke"], 60, s =>
            {
                var m = s.main;
                m.playOnAwake = true;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                m.startColor = new Color(0.6f, 0.6f, 0.6f, 0.45f);
                m.gravityModifier = -0.03f;
                var e = s.emission; e.rateOverTime = 0f;
                var sh = s.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.05f; sh.rotation = new Vector3(-90f, 0, 0);
                var sz = s.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.4f));
                var c = s.colorOverLifetime; c.enabled = true; c.color = FadeGradient(new Color(0.6f, 0.6f, 0.6f), new Color(0.75f, 0.75f, 0.75f));
                Smoke(s);
            });
            return SaveEffect(root, ps);
        }

        /// <summary>Saves the particle child itself as the prefab.</summary>
        private static ParticleSystem SaveEffect(GameObject root, ParticleSystem ps)
        {
            var go = ps.gameObject;
            go.transform.SetParent(null);
            go.name = root.name;
            Object.DestroyImmediate(root);
            return BuildUtil.SavePrefab(go, $"{PrefabDir}/Effects/{go.name}.prefab").GetComponent<ParticleSystem>();
        }
    }
}

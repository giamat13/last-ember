using UnityEditor;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.EditorTools
{
    // Fire, sparks and smoke: one look for the campfire, the torch, the ember and burning animals.
    public static partial class PrototypeBuilder
    {
        private const string FireDir = "Assets/_Game/Art/Textures/Fire/";

        private static void BuildFireMaterials()
        {
            MaterialWith("M_FlameSheet", "Last Ember/Flame").SetTexture("_BaseMap", Picture(FireDir + "T_Flames_Sheet.png", false));
            MaterialWith("M_SmokePuff", "Last Ember/Smoke").SetTexture("_BaseMap", Picture(FireDir + "T_Smoke_Sheet.png", false));
            // tiny glowing bits, far brighter than white
            BuildUtil.TransparentMaterial(MatDir + "/M_Spark.mat", BuildUtil.ParticlesUnlit, new Color(4f, 1.7f, 0.5f), true, ProcTextures.SoftParticle());
        }

        private static Material FireMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");

        private static void Burn(ParticleSystem ps, float minLife, float maxLife, float perSecond, float minSize, float maxSize)
        {
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = FireMat("M_FlameSheet");
            FireLook.Flames(ps, minLife, maxLife);
            var m = ps.main;
            m.startSpeed = 0f; m.gravityModifier = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.95f), new Color(1f, 0.86f, 0.76f, 0.7f));
            var e = ps.emission; e.rateOverTime = perSecond;
            var n = ps.noise; n.enabled = false;
        }

        // the fire stays about knee high
        private static void CampfireFlames(ParticleSystem ps)
        {
            Burn(ps, 2.2f, 3f, 2.8f, 0.95f, 1.55f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.15f; sh.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void TorchFlames(ParticleSystem ps)
        {
            Burn(ps, 0.9f, 1.3f, 4f, 0.26f, 0.4f);
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.Local;   // stays on the head while one walks
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.02f; sh.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void AnimalFlames(ParticleSystem ps, float size)
        {
            Burn(ps, 0.7f, 1.2f, 14f, size * 0.7f, size * 1.3f);
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.Local;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(size * 0.5f, 0.05f, size * 1.4f);
        }

        private static void Sparks(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FireMat("M_Spark");
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.01f; r.lengthScale = 1f;
            var m = ps.main;
            if (ps.transform.root.name == "PF_Campfire") m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
        }

        private static void Smoke(ParticleSystem ps)
        {
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = FireMat("M_SmokePuff");
            FireLook.Smoke(ps);
        }

        private static void CampfireSmoke(ParticleSystem ps)
        {
            Smoke(ps);
            var m = ps.main;
            m.startColor = new Color(0.8f, 0.8f, 0.83f, 0.13f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            m.maxParticles = 120;
            var e = ps.emission; e.rateOverTime = 14f;
            var c = ps.colorOverLifetime; c.enabled = true; c.color = FadeGradient(new Color(0.6f, 0.6f, 0.62f), new Color(0.8f, 0.8f, 0.82f));
        }

        /// <summary>Gives the fires and smokes in the finished prefabs the look above; nothing else in them changes.</summary>
        private static void RefreshFires()
        {
            BuildFireMaterials();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<ParticleSystem>(true).Length == 0) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                bool touched = false;
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    bool campfire = root.name == "PF_Campfire", known = true;
                    if (ps.name == "Flames") { if (campfire) CampfireFlames(ps); else TorchFlames(ps); }
                    else if (ps.name == "OnFire") AnimalFlames(ps, ps.shape.scale.z / 1.4f);
                    else if (ps.name == "Sparks") Sparks(ps);
                    else if (ps.name == "Smoke" && campfire) CampfireSmoke(ps);
                    else if (ps.name == "Smoke" || ps.name == "Steam" || root.name == "PF_SmokePuff") Smoke(ps);
                    else known = false;
                    touched |= known;
                }
                if (touched) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}

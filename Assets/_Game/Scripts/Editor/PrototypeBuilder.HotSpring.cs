using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    public static partial class PrototypeBuilder
    {
        /// <summary>River ice material and the hot spring prefab, into the world settings.</summary>
        public static void BuildHotSpring(WorldGenSettings s)
        {
            s.iceMaterial = BuildUtil.TransparentMaterial(MatDir + "/M_Ice.mat", BuildUtil.Lit, new Color(0.74f, 0.84f, 0.9f, 0.9f), false, null, 0.82f);
            var waterMat = HotSpringWaterMaterial();
            var steamMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Smoke.mat");

            var root = new GameObject("PF_HotSpring");
            // pool reaches where the bowl is as deep as the water lies below the rim
            float pool = s.hotSpringRadius * Mathf.Sqrt(Mathf.Clamp01(1f - s.hotSpringWaterDrop / s.hotSpringDepth));

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "SM_HotSpring_Water";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(root.transform, false);
            disc.transform.localScale = new Vector3(pool * 2f, 0.005f, pool * 2f);
            var dr = disc.GetComponent<MeshRenderer>();
            dr.sharedMaterial = waterMat;
            dr.shadowCastingMode = ShadowCastingMode.Off;

            // aim at the pool to drink (same as the river)
            var drink = BuildUtil.Child("Drink", root.transform, Vector3.zero);
            drink.layer = 4;
            var box = drink.AddComponent<BoxCollider>();
            box.isTrigger = true; box.center = new Vector3(0f, -0.1f, 0f); box.size = new Vector3(pool * 1.6f, 0.2f, pool * 1.6f);
            var springWater = drink.AddComponent<RiverWater>();
            BuildUtil.Set(springWater, "drinkMessageKey", "msg.drink.spring");
            BuildUtil.Set(springWater, "warmSpring", true); // a cup filled here is warm (#28)

            // warm but not a fire: no burning, no fear, no drying
            var heat = root.AddComponent<HeatSource>();
            // in the hot water you are warm even on a winter night (about -32 C with wind); weaker around the rim
            BuildUtil.Set(heat, "maxHeatC", 45f);
            BuildUtil.Set(heat, "fullRadius", pool + 0.3f);
            BuildUtil.Set(heat, "radius", s.hotSpringRadius + 4f);
            heat.fearRadius = 0f; heat.dryRadius = 0f; heat.burns = false;

            // rim stones
            var rng = new System.Random(143);
            int kinds = 0;
            foreach (var r in s.rockPrefabs) if (Fixed(r)) kinds++;
            for (int i = 0; i < 11 && kinds > 0; i++)
            {
                GameObject prefab = null;
                int k = rng.Next(kinds);
                foreach (var r in s.rockPrefabs) if (Fixed(r) && k-- == 0) prefab = r;
                float a = (i + (float)rng.NextDouble() * 0.5f) / 11f * Mathf.PI * 2f, d = s.hotSpringRadius * (0.9f + (float)rng.NextDouble() * 0.2f);
                var rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                rock.transform.localPosition = new Vector3(Mathf.Cos(a) * d, s.hotSpringWaterDrop - 0.15f, Mathf.Sin(a) * d);
                rock.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f - 10f);
                rock.transform.localScale = Vector3.one * (0.45f + (float)rng.NextDouble() * 0.5f);
            }

            // steam: few big soft puffs (cheap on Low)
            Particles(root.transform, "Steam", new Vector3(0f, 0.05f, 0f), steamMat, 40, ps =>
            {
                var m = ps.main;
                m.playOnAwake = true;
                m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new Color(1f, 1f, 1f, 0.22f);
                var e = ps.emission; e.rateOverTime = 6f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = pool * 0.85f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                var c = ps.colorOverLifetime; c.enabled = true; c.color = FadeGradient(Color.white, new Color(0.9f, 0.92f, 0.95f));
                var n = ps.noise; n.enabled = true; n.strength = 0.25f; n.frequency = 0.3f; n.quality = ParticleSystemNoiseQuality.Low;
                Smoke(ps);
            });

            s.hotSpringPrefab = BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_HotSpring.prefab");
            EditorUtility.SetDirty(s);
        }

        // the small rock kind can be picked up; the rim keeps its stones
        private static bool Fixed(GameObject r) => r != null && r.GetComponent<WorldItem>() == null;

        /// <summary>For batch mode (-executeMethod): hot spring and ice into the default world settings only.</summary>
        public static void BuildHotSpringOnly()
        {
            var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            BuildHotSpring(s);
            AssetDatabase.SaveAssets();
        }
    }
}

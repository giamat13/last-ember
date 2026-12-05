using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Player
{
    /// <summary>
    /// What the player sees while on fire (#186): flames licking up from the bottom and sides of the view, flames on
    /// both hands, dark smoke and a flickering orange light that lights the hands and the ground (also at night).
    /// Everything stops as soon as the fire goes out or is doused in water. Low quality gets fewer particles.
    /// </summary>
    public class PlayerBurning : MonoBehaviour
    {
        private PlayerContext ctx;
        private PlayerSettings s;
        private ParticleSystem[] flames;
        private ParticleSystem smoke;
        private Light glow;
        private bool burning;
        private ParticleSystem body; // flames on the whole body, seen from outside (third person)
        private ThirdPersonView outside;
        private bool bodyOn;

        private void Start()
        {
            ctx = GetComponent<PlayerContext>();
            s = ctx.Motor.Settings;
            if (s == null || s.burnFlameMaterial == null || ctx.Camera == null) { enabled = false; return; }
            Transform cam = ctx.Camera.transform;

            // Screen flames: in camera space so they stay on the edges of the view; hand flames: in the world so they trail.
            flames = new[]
            {
                Flames(cam, "BurnBottom", new Vector3(0f, -0.3f, 0.42f), new Vector3(0.75f, 0.02f, 0.05f), 0.09f, 0.16f, 34, false),
                Flames(cam, "BurnLeft", new Vector3(-0.42f, -0.12f, 0.42f), new Vector3(0.05f, 0.35f, 0.05f), 0.07f, 0.13f, 16, false),
                Flames(cam, "BurnRight", new Vector3(0.42f, -0.12f, 0.42f), new Vector3(0.05f, 0.35f, 0.05f), 0.07f, 0.13f, 16, false),
                Flames(cam, "BurnHandR", new Vector3(0.22f, -0.24f, 0.45f), new Vector3(0.08f, 0.03f, 0.12f), 0.06f, 0.11f, 18, true),
                Flames(cam, "BurnHandL", new Vector3(-0.22f, -0.24f, 0.45f), new Vector3(0.08f, 0.03f, 0.12f), 0.06f, 0.11f, 14, true),
            };
            if (s.breathMaterial != null) smoke = Smoke(cam);
            body = BodyFlames(transform, s);
            outside = GetComponentInChildren<ThirdPersonView>(true);

            var lightGo = new GameObject("BurnGlow");
            lightGo.transform.SetParent(cam, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.35f, 0.25f);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.55f, 0.22f);
            glow.range = s.burnLightRange;
            glow.shadows = LightShadows.None;
            glow.enabled = false;
        }

        private void OnEnable() => GameEvents.OnQualityChanged += ApplyQuality;
        private void OnDisable() => GameEvents.OnQualityChanged -= ApplyQuality;

        private void Update()
        {
            bool on = ctx.Vitals.IsOnFire && !ctx.Vitals.IsDead;
            if (on != burning) Toggle(on);
            bool showBody = on && outside != null && outside.Active;
            if (showBody != bodyOn) { bodyOn = showBody; if (showBody) body.Play(); else body.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
            if (!on) return;
            // two noise speeds: a slow swell and a fast flicker, like real flames
            float n = Mathf.PerlinNoise(Time.time * 2.3f, 0.3f) * 0.6f + Mathf.PerlinNoise(Time.time * 11f, 7.1f) * 0.4f;
            glow.intensity = s.burnLightIntensity * Mathf.Lerp(0.55f, 1.25f, n);
        }

        private void Toggle(bool on)
        {
            burning = on;
            glow.enabled = on;
            if (on) ApplyQuality();
            foreach (var ps in flames)
                if (on) ps.Play(); else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (smoke != null) { if (on) smoke.Play(); else smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        }

        /// <summary>Fewer flames on weak settings (the light stays: it is cheap and shows the danger).</summary>
        private void ApplyQuality()
        {
            if (flames == null) return;
            var q = QualityManager.Instance;
            float k = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            foreach (var ps in flames)
            {
                var e = ps.emission;
                e.rateOverTimeMultiplier = ps.main.maxParticles * 2.2f * Mathf.Max(0.25f, k);
            }
            if (smoke != null) { var e = smoke.emission; e.rateOverTimeMultiplier = 6f * Mathf.Max(0.25f, k); }
        }

        /// <summary>Flames over a standing body (feet at the parent's origin), for the player seen from outside.</summary>
        public static ParticleSystem BodyFlames(Transform parent, PlayerSettings s)
        {
            var ps = Flames(s, parent, "BurnBody", new Vector3(0f, 0.85f, 0f), new Vector3(0.45f, 1.5f, 0.3f), 0.14f, 0.28f, 70, true);
            var e = ps.emission; e.rateOverTimeMultiplier = 140f;
            return ps;
        }

        private ParticleSystem Flames(Transform parent, string name, Vector3 pos, Vector3 box, float minSize, float maxSize, int max, bool world) =>
            Flames(s, parent, name, pos, box, minSize, maxSize, max, world);

        private static ParticleSystem Flames(PlayerSettings s, Transform parent, string name, Vector3 pos, Vector3 box, float minSize, float maxSize, int max, bool world)
        {
            var ps = NewSystem(parent, name, pos, s.burnFlameMaterial, max, world);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            m.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.82f, 1f), new Color(1f, 0.72f, 0.5f, 1f));
            m.gravityModifier = world ? -0.08f : 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            // rise up the view (camera space) or up in the world (hands)
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            v.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f); v.y = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.42f, 0.22f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.15f), new GradientAlphaKey(0f, 1f) });
            var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(g);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.5f));
            var tsa = ps.textureSheetAnimation; tsa.enabled = true;
            tsa.numTilesX = s.burnFlameTiles; tsa.numTilesY = s.burnFlameTiles;
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, s.burnFlameTiles * s.burnFlameTiles - 1);
            return ps;
        }

        private ParticleSystem Smoke(Transform parent)
        {
            var ps = NewSystem(parent, "BurnSmoke", new Vector3(0f, -0.2f, 0.5f), s.breathMaterial, 20, true);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
            m.startColor = new Color(0.18f, 0.16f, 0.15f, 0.35f);
            m.gravityModifier = -0.06f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.6f, 0.05f, 0.1f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2.5f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(g);
            return ps;
        }

        private static ParticleSystem NewSystem(Transform parent, string name, Vector3 pos, Material mat, int max, bool world)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}

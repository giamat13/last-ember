using UnityEngine;
using LastEmber.Core;
using LastEmber.Survival;

namespace LastEmber.Player
{
    /// <summary>
    /// Breath you can see in the cold (#92): a small puff in front of the face on every breath out, quicker when out
    /// of breath, drifting with the wind. Body type moves it through stamina (how fast you get winded).
    /// </summary>
    public class PlayerBreath : MonoBehaviour
    {
        private PlayerContext ctx;
        private PlayerSettings s;
        private ParticleSystem puff;
        private float nextBreath;

        private void Start()
        {
            ctx = GetComponent<PlayerContext>();
            s = ctx.Motor.Settings;
            if (s == null || s.breathMaterial == null || ctx.Camera == null) { enabled = false; return; }

            var go = new GameObject("Breath");
            go.transform.SetParent(ctx.Camera.transform, false);
            go.transform.localPosition = new Vector3(0f, -0.12f, 0.22f);
            puff = go.AddComponent<ParticleSystem>();
            puff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = puff.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            main.startColor = new Color(0.86f, 0.88f, 0.9f, 0.11f);
            main.maxParticles = 30;
            var emission = puff.emission;
            emission.rateOverTime = 0f;
            var shape = puff.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.01f;
            var size = puff.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
            var color = puff.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = s.breathMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Update()
        {
            if (puff == null || ctx.Vitals.IsDead || ctx.Motor.InWater || ctx.View.Active || ctx.View.Filming) return; // seen from outside it would come out of the camera
            var v = ctx.Vitals;
            if (v.AmbientTemperature >= s.breathBelowC || Time.time < nextBreath) return;
            float winded = 1f - v.Model.Stamina / VitalsModel.Max;
            float interval = Mathf.Lerp(s.breathIntervalRest, s.breathIntervalTired, winded);
            if (ctx.Asleep) interval *= 1.6f; // slow, deep breaths in sleep
            nextBreath = Time.time + interval * Random.Range(0.85f, 1.15f);
            // colder air: a thicker cloud
            int n = Mathf.RoundToInt(Mathf.Lerp(4f, 9f, Mathf.InverseLerp(s.breathBelowC, s.breathBelowC - 20f, v.AmbientTemperature)));
            var force = puff.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            Vector3 wind = WindSystem.Direction * WindSystem.Strength * 0.6f;
            force.x = wind.x; force.y = 0.05f; force.z = wind.z;
            // the vapour has no light of its own: as bright as the sky and the sun around it
            var sun = RenderSettings.sun;
            float lit = Mathf.Clamp01(RenderSettings.ambientSkyColor.grayscale + (sun != null ? sun.intensity : 0f));
            var main = puff.main;
            main.startColor = new Color(0.86f * lit, 0.88f * lit, 0.9f * lit, 0.11f);
            puff.Emit(n);
        }
    }
}

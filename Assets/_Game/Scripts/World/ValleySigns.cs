using UnityEngine;
using LastEmber.Core;

namespace LastEmber.World
{
    /// <summary>
    /// How a hidden valley is found (#87): from high ground its spring's steam stands on the horizon with birds turning
    /// over it. Drawn inside the camera's reach along the true line of sight. Also says when you are in the pass or inside.
    /// </summary>
    public class ValleySigns : MonoBehaviour
    {
        private const int Puffs = 16, Birds = 9;
        private const float SteamTall = 110f, PuffSize = 26f, BirdRing = 45f, BirdSize = 2.2f;

        private WorldGenSettings settings;
        private ParticleSystem system;
        private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[Puffs + Birds];
        private bool toldSign, toldPass, toldInside;

        public void Init(WorldGenSettings s) => settings = s;

        private void LateUpdate()
        {
            var cam = Camera.main;
            var world = WorldStreamer.Instance;
            if (cam == null || world == null || world.Noise == null) return;
            var valleys = world.Noise.Valleys;
            Vector3 eye = cam.transform.position;

            bool inReach = valleys.TryAt(eye.x, eye.z, out var here, out float away);
            Once(inReach && away > settings.valleyRadius && valleys.Pass(here, eye.x, eye.z) > 0.5f, ref toldPass, "msg.pass");
            Once(inReach && away < settings.valleyRadius - 20f, ref toldInside, "msg.valley");

            if (!valleys.TryFindNearest(eye, out var v)) { Hide(); return; }
            var foot = new Vector3(v.centre.x, settings.waterLevel + settings.valleyFloorHeight, v.centre.y);
            float distance = Vector2.Distance(v.centre, new Vector2(eye.x, eye.z));
            if (eye.y < settings.waterLevel + settings.valleySightHeight || distance < valleys.Reach || distance > settings.valleySightDistance
                || GameClock.EnclosedLight < 0.99f) { Hide(); return; }
            Once(true, ref toldSign, "msg.valley_sign");
            Draw(cam, foot);
        }

        private void Draw(Camera cam, Vector3 foot)
        {
            var weather = Weather.Settings;
            if (weather == null || weather.flakeMaterial == null) return;
            if (system == null) Build(weather.flakeMaterial);

            Vector3 eye = cam.transform.position;
            // shrunk toward the eye: it looks exactly as it would from where it stands
            float k = Mathf.Min(1f, cam.farClipPlane * 0.8f / Vector3.Distance(eye, foot + Vector3.up * SteamTall));
            var steam = Color.Lerp(RenderSettings.fogColor, Color.white, 0.6f);
            float time = Time.time;
            for (int i = 0; i < Puffs; i++)
            {
                float up = Mathf.Repeat(i / (float)Puffs + time * 0.02f, 1f);
                var at = foot + new Vector3(Mathf.Sin(i * 2.4f) * 8f + up * 25f, up * SteamTall, Mathf.Cos(i * 1.7f) * 8f);
                steam.a = 0.55f * (1f - up);
                Set(i, eye + (at - eye) * k, PuffSize * (0.5f + up) * k, steam);
            }
            var bird = new Color(0.08f, 0.07f, 0.07f, GameClock.IsNight ? 0f : 0.9f);
            for (int i = 0; i < Birds; i++)
            {
                float a = time * (0.14f + 0.01f * i) + i * 0.7f;
                var at = foot + new Vector3(Mathf.Cos(a) * (BirdRing + i * 3f), SteamTall * 0.8f + Mathf.Sin(a * 1.3f + i) * 8f, Mathf.Sin(a) * (BirdRing + i * 3f));
                Set(Puffs + i, eye + (at - eye) * k, BirdSize * k, bird);
            }
            system.SetParticles(particles, particles.Length);
        }

        private void Set(int i, Vector3 at, float size, Color colour)
        {
            particles[i].position = at;
            particles[i].startSize = size;
            particles[i].startColor = colour;
            particles[i].startLifetime = particles[i].remainingLifetime = 100f;
        }

        private void Build(Material material)
        {
            system = new GameObject("ValleySigns").AddComponent<ParticleSystem>();
            system.transform.SetParent(transform, false);
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = particles.Length;
            var emission = system.emission;
            emission.enabled = false;
            var r = system.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.maxParticleSize = 1f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            system.Play();
        }

        private void Hide()
        {
            if (system != null) system.Clear();
        }

        private static void Once(bool now, ref bool told, string key)
        {
            if (!now || told) return;
            told = true;
            GameEvents.Message(Loc.Get(key), MessageKind.Ambient);
        }
    }
}

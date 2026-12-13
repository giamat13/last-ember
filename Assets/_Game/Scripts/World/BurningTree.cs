using UnityEngine;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.World
{
    /// <summary>A tree set alight by lightning (#193): it warms, lights the night, and gives fire to a torch or an ember carrier.</summary>
    public class BurningTree : MonoBehaviour, IInteractable
    {
        public static BurningTree Spawn(Vector3 at, float trunkRadius, float height)
        {
            var go = new GameObject("BurningTree");
            go.transform.position = at;
            // a little wider than the trunk, so looking at the tree finds the fire first
            var c = go.AddComponent<CapsuleCollider>();
            c.isTrigger = true;
            c.radius = trunkRadius + 0.15f;
            c.height = 3f;
            c.center = Vector3.up * 1.5f;
            go.AddComponent<HeatSource>().Configure(30f, 7f);

            var look = Weather.Settings.fireLook as Campfire;
            if (look != null)
            {
                for (int i = 1; i <= 3; i++) Copy(look.Flames, go.transform, height * 0.25f * i, 3f);
                Copy(look.Smoke, go.transform, height * 0.85f, 3f);
                Copy(look.Embers, go.transform, height * 0.6f, 2f);
            }
            var lamp = new GameObject("Light");
            lamp.transform.SetParent(go.transform, false);
            lamp.transform.localPosition = new Vector3(0f, height * 0.5f, 1f);
            var l = lamp.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.55f, 0.2f);
            l.range = 25f;
            l.intensity = 6f;

            var audio = go.AddComponent<AudioSource>();
            audio.clip = ProceduralAudio.GetRandom("fire");
            audio.loop = true;
            audio.spatialBlend = 1f;
            audio.maxDistance = 30f;
            audio.volume = SoundSettings.Effects;
            audio.Play();
            return go.AddComponent<BurningTree>();
        }

        private static void Copy(ParticleSystem source, Transform parent, float height, float scale)
        {
            if (source == null) return;
            var ps = Instantiate(source, parent);
            ps.transform.localPosition = Vector3.up * height;
            ps.transform.localScale = Vector3.one * scale;
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var q = QualityManager.Instance;
            if (q != null && q.HasProfiles) main.maxParticles = Mathf.Max(8, Mathf.RoundToInt(main.maxParticles * q.Profile.particleAmount));
            ps.Play();
        }

        public string GetDisplayName(PlayerContext p) => Loc.Get("world.burningtree");
        public string GetActionLabel(PlayerContext p) => Campfire.TakeFireLabel(p);
        public float GetHoldSeconds(PlayerContext p) => 0f;
        public void Interact(PlayerContext p) => Campfire.TakeFire(p, transform.position + Vector3.up);
    }
}

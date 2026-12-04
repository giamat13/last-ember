using UnityEngine;
using LastEmber.Core;
using LastEmber.Survival;

namespace LastEmber.World
{
    /// <summary>
    /// The flame at a torch's head: light, fire, smoke, a little heat that predators keep away from.
    /// Lying on the ground it burns down by itself (and goes out in water); in the hand the player's torch
    /// sets <see cref="Burning"/> and does the burning.
    /// </summary>
    public class TorchFlame : MonoBehaviour
    {
        [SerializeField] private Light flameLight;
        [SerializeField] private ParticleSystem flames;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private HeatSource heat;
        [SerializeField] private float lightIntensity = 1.8f;

        private WorldItem ground;
        private bool burning = true;
        private float flickerSeed;

        public bool Burning
        {
            get => burning;
            set
            {
                if (burning == value) return;
                burning = value;
                flameLight.enabled = value;
                heat.enabled = value;
                if (value) { flames.Play(); smoke.Play(); }
                else { flames.Stop(); smoke.Stop(); }
            }
        }

        private void Awake()
        {
            flickerSeed = Random.value * 10f;
            ground = GetComponentInParent<WorldItem>();
            Burning = false;
            ApplyQuality();
        }

        private void OnEnable() => GameEvents.OnQualityChanged += ApplyQuality;
        private void OnDisable() => GameEvents.OnQualityChanged -= ApplyQuality;

        /// <summary>Shadows from the torch light follow the shadow setting.</summary>
        private void ApplyQuality()
        {
            var q = QualityManager.Instance;
            flameLight.shadows = q != null && q.ShadowsOn ? LightShadows.Soft : LightShadows.None;
        }

        private void Update()
        {
            // the held copy loses its WorldItem: then the player's torch drives it
            if (ground != null) BurnOnGround();
            if (!burning) return;
            float flicker = Mathf.PerlinNoise(Time.time * 7f, flickerSeed) * 0.35f + Mathf.PerlinNoise(Time.time * 19f, flickerSeed + 3f) * 0.15f;
            flameLight.intensity = lightIntensity * (0.75f + flicker);
            // keep the flame upright when the torch tilts
            transform.rotation = Quaternion.identity;
        }

        private void BurnOnGround()
        {
            if (ground.lit && RiverWater.DepthAt(transform.position) > 0f) ground.lit = false;
            Burning = ground.lit;
            if (!ground.lit) return;
            ground.burnedMinutes += GameClock.ToGameHours(Time.deltaTime) * 60f;
            if (ground.burnedMinutes < ground.item.burnMinutes) return;
            if (ground.item.smoulders) { ground.lit = false; ground.burnedMinutes = 0f; return; } // the carrier stays, empty
            var left = ground.item.burntResult;
            if (left != null) WorldItem.Spawn(new Crafting.ItemStack(left, 1, GameClock.TotalHours), ground.transform.position, ground.transform.rotation);
            Destroy(ground.gameObject);
        }
    }
}

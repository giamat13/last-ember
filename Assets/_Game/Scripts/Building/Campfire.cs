using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.Building
{
    /// <summary>
    /// A ring of stones with wood. Light it by spinning a stick between your palms (hold E, hand drill).
    /// It burns fuel, warms and lights the area, scares wolves, cooks meat. When it dies the embers glow for a while
    /// and can be blown back to life quickly ("the last ember").
    /// </summary>
    public class Campfire : MonoBehaviour, IInteractable, ISparkTarget
    {
        [SerializeField] private ItemDefinition stickItem;
        [SerializeField] private ItemDefinition rawMeatItem;
        [SerializeField] private Light fireLight;
        [SerializeField] private ParticleSystem flames;
        [SerializeField] private ParticleSystem embers;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private AudioSource crackle;
        [SerializeField] private Renderer emberGlow;
        [SerializeField] private HeatSource heat;

        [Header("Tuning")]
        [SerializeField] private float startFuelMinutes = 90f;
        [SerializeField] private float maxFuelMinutes = 360f;
        [SerializeField] private float drillSeconds = 6f;
        [SerializeField] private float emberRelightSeconds = 1.2f;
        [Tooltip("How hard the wind pushes the smoke and the sparks (m/s² at full wind).")]
        [SerializeField] private float windOnSmoke = 1.6f;
        [SerializeField] private float windOnSparks = 2.2f;
        [Tooltip("Game minutes embers stay hot after the fire dies.")]
        [SerializeField] private float emberMinutes = 45f;
        [SerializeField] private float lightIntensity = 3.2f;
        [SerializeField] private float lightRange = 14f;
        [SerializeField] private float cookSeconds = 2.5f;
        [Tooltip("Burns forever from the start (main menu decoration).")]
        [SerializeField] private bool eternal;

        private float fuelMinutes;
        private float emberMinutesLeft;
        private bool lit;
        private static bool firstFireEver = true;
        private float flickerSeed;

        public bool IsLit => lit;
        /// <summary>Burning or embers still glowing: too hot to take apart.</summary>
        public bool IsHot => lit || EmbersHot;
        public float FuelMinutes => fuelMinutes;
        public float Fuel01 => fuelMinutes / maxFuelMinutes;

        private void Awake()
        {
            flickerSeed = Random.value * 10f;
            fuelMinutes = startFuelMinutes;
            if (crackle != null && crackle.clip == null) crackle.clip = ProceduralAudio.GetRandom("fire");
            SetLit(eternal, true);
            ApplyQuality();
        }

        private static readonly System.Collections.Generic.List<Campfire> all = new System.Collections.Generic.List<Campfire>();

        private void OnEnable() { GameEvents.OnQualityChanged += ApplyQuality; all.Add(this); }
        private void OnDisable() { GameEvents.OnQualityChanged -= ApplyQuality; all.Remove(this); }

        // Online: tells the others how this fire is now (lit, fuel, embers) after someone touched it.
        private void Share()
        {
            var s = new StructureSave { recipe = "fire", position = transform.position };
            Capture(s);
            GameEvents.FireChanged(s);
        }

        /// <summary>Another player changed the fire standing at this spot.</summary>
        public static void ApplyRemote(StructureSave s, float tolerance = 0.5f)
        {
            foreach (var f in all)
                if ((f.transform.position - s.position).sqrMagnitude <= tolerance * tolerance) { f.Restore(s); return; }
        }

        /// <summary>Fewer particles and no fire shadows on weak settings.</summary>
        private void ApplyQuality()
        {
            var q = QualityManager.Instance;
            float k = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            foreach (var ps in new[] { flames, embers, smoke })
            {
                if (ps == null) continue;
                var main = ps.main;
                main.maxParticles = Mathf.Max(8, Mathf.RoundToInt(baseMax(ps) * k));
            }
            if (fireLight != null)
                fireLight.shadows = q != null && q.Level >= 2 && q.ShadowsOn ? LightShadows.Soft : LightShadows.None;
        }

        private readonly System.Collections.Generic.Dictionary<ParticleSystem, int> baseMaxParticles =
            new System.Collections.Generic.Dictionary<ParticleSystem, int>();

        private int baseMax(ParticleSystem ps)
        {
            if (!baseMaxParticles.TryGetValue(ps, out int v)) baseMaxParticles[ps] = v = ps.main.maxParticles;
            return v;
        }

        private void Update()
        {
            float gameMinutes = GameClock.ToGameHours(Time.deltaTime) * 60f;
            if (lit)
            {
                if (!eternal) fuelMinutes -= gameMinutes;
                if (fuelMinutes <= 0f)
                {
                    fuelMinutes = 0f;
                    emberMinutesLeft = emberMinutes;
                    SetLit(false, false);
                    GameEvents.Message(Loc.Get("msg.fireout"), MessageKind.Ambient);
                }
                float strength = Mathf.Clamp01(fuelMinutes / 40f) * 0.6f + 0.4f;
                float flicker = Mathf.PerlinNoise(Time.time * 6f, flickerSeed) * 0.35f + Mathf.PerlinNoise(Time.time * 17f, flickerSeed + 3f) * 0.15f;
                fireLight.intensity = lightIntensity * strength * (0.75f + flicker);
                fireLight.range = lightRange * Mathf.Lerp(0.7f, 1f, strength);
                heat.output = strength;
                crackle.volume = 0.55f * strength * SoundSettings.Effects;
                LeanWithWind(smoke, windOnSmoke);
                LeanWithWind(embers, windOnSparks);
            }
            else if (emberMinutesLeft > 0f)
            {
                emberMinutesLeft -= gameMinutes;
                float k = Mathf.Clamp01(emberMinutesLeft / emberMinutes);
                fireLight.enabled = true;
                fireLight.intensity = 0.25f * k * (0.8f + Mathf.PerlinNoise(Time.time * 2f, flickerSeed) * 0.4f);
                fireLight.range = 3f;
                SetEmberGlow(k);
            }
            else if (fireLight.enabled)
            {
                fireLight.enabled = false;
                SetEmberGlow(0f);
            }
        }

        // Smoke and sparks drift downwind (#188).
        private static void LeanWithWind(ParticleSystem ps, float push)
        {
            if (ps == null) return;
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            Vector3 w = WindSystem.Direction * (WindSystem.Strength * push);
            force.x = w.x; force.y = 0f; force.z = w.z;
        }

        private void SetEmberGlow(float k)
        {
            if (emberGlow == null) return;
            var mat = emberGlow.material;
            mat.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.08f) * (k * 2.5f));
        }

        private void SetLit(bool value, bool silent)
        {
            lit = value;
            fireLight.enabled = value;
            heat.enabled = value;
            if (value)
            {
                flames.Play(); embers.Play(); smoke.Play(); crackle.Play();
                SetEmberGlow(1f);
            }
            else
            {
                flames.Stop(); embers.Stop(); crackle.Stop();
                if (!silent) smoke.Play(); else smoke.Stop();
                // A loaded cold pit never passes through Update's switch-off; hot embers are lit again there.
                SetEmberGlow(0f);
            }
        }

        public void Capture(StructureSave s)
        {
            s.lit = lit;
            s.fuelMinutes = fuelMinutes;
            s.emberMinutesLeft = emberMinutesLeft;
        }

        public void Restore(StructureSave s)
        {
            fuelMinutes = Mathf.Clamp(s.fuelMinutes, 0f, maxFuelMinutes);
            emberMinutesLeft = Mathf.Clamp(s.emberMinutesLeft, 0f, emberMinutes);
            if (s.lit) firstFireEver = false;
            SetLit(s.lit, true);
        }

        private bool EmbersHot => !lit && emberMinutesLeft > 0f;

        public string GetDisplayName(PlayerContext p) => lit ? "Campfire" : EmbersHot ? "Glowing embers" : "Fire pit";

        private static ItemStack Torch(PlayerContext p)
        {
            var s = p.Equipment.HeldStack;
            return s != null && s.item.burnMinutes > 0f ? s : null;
        }

        /// <summary>What lights a cold pit without drilling: a burning torch in the hand, else a live ember anywhere in the bag.</summary>
        private static ItemStack Flame(PlayerContext p)
        {
            var torch = Torch(p);
            if (torch != null && torch.lit) return torch;
            foreach (var s in p.Bag.Inventory.Slots)
                if (s != null && s.lit && s.item != null && s.item.smoulders) return s;
            return null;
        }

        /// <summary>What the fire gets fed: the held fuel, else a stick, else the weakest fuel in the bag (leaves before dry nettle).</summary>
        private ItemDefinition FuelToAdd(PlayerContext p)
        {
            var held = p.HeldItem;
            if (held != null && held.fuelMinutes > 0f) return held;
            var inv = p.Bag.Inventory;
            if (inv.Has(stickItem)) return stickItem;
            ItemDefinition best = null;
            foreach (var s in inv.Slots)
                if (s != null && s.item != null && s.item.fuelMinutes > 0f && (best == null || s.item.fuelMinutes < best.fuelMinutes))
                    best = s.item;
            return best;
        }

        public string GetActionLabel(PlayerContext p)
        {
            var held = p.HeldItem;
            var torch = Torch(p);
            if (lit && torch != null && torch.item.smoulders) return Loc.Get("hud.takeember");
            if (lit && torch != null && !torch.lit) return Loc.Get("hud.lighttorch");
            if (!lit && !EmbersHot)
            {
                var flame = Flame(p);
                if (flame != null && flame.item.smoulders) return Loc.Get("hud.lightember");
            }
            if (lit)
            {
                if (held != null && held.cookedResult != null) return Loc.Get("hud.cook");
                if (FuelToAdd(p) != null) return Loc.Get("hud.addfuel");
                return null;
            }
            return Loc.Get("hud.light");
        }

        public float GetHoldSeconds(PlayerContext p)
        {
            if (lit)
            {
                var held = p.HeldItem;
                return held != null && held.cookedResult != null ? cookSeconds : 0f;
            }
            if (Flame(p) != null) return emberRelightSeconds;
            return EmbersHot ? emberRelightSeconds : drillSeconds;
        }

        public void Interact(PlayerContext p)
        {
            Act(p);
            Share();
        }

        private void Act(PlayerContext p)
        {
            var inv = p.Bag.Inventory;
            var torch = Torch(p);
            if (lit && torch != null && torch.item.smoulders)
            {
                // a fresh piece of fungus takes an ember from the fire (and renews a weak one)
                var fungus = torch.item.refuelItem;
                if (fungus != null && !inv.Remove(fungus, 1)) { GameEvents.Message(Loc.Get("msg.needfungus"), MessageKind.Denied); return; }
                torch.lit = true; torch.burnedMinutes = 0f;
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, transform.position);
                GameEvents.Message(Loc.Get("msg.emberfilled"));
                return;
            }
            if (lit && torch != null && !torch.lit)
            {
                torch.lit = true;
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, transform.position);
                GameEvents.Message(Loc.Get("msg.torchlit"));
                return;
            }
            var flameIn = lit ? null : Flame(p);
            if (flameIn != null)
            {
                // a burning torch pushed into the tinder lights the pit, no drilling; an ember is blown into it and used up
                if (flameIn.item.smoulders) { flameIn.lit = false; flameIn.burnedMinutes = 0f; }
                if (fuelMinutes <= 0f) fuelMinutes = startFuelMinutes * 0.5f;
                Ignite();
                return;
            }
            if (lit)
            {
                var held = p.HeldItem;
                if (held != null && held.cookedResult != null)
                {
                    inv.Remove(held, 1);
                    p.Bag.Give(held.cookedResult, 1);
                    GameEvents.Message(Loc.Get("msg.cooked"));
                    return;
                }
                var fuel = FuelToAdd(p);
                if (fuel != null && inv.Remove(fuel, 1))
                {
                    float add = fuel == stickItem ? Mathf.Max(20f, fuel.fuelMinutes) : fuel.fuelMinutes;
                    fuelMinutes = Mathf.Min(maxFuelMinutes, fuelMinutes + add);
                    PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
                }
                return;
            }

            if (EmbersHot)
            {
                // Blow on the last embers: needs a stick to feed them.
                if (!inv.Remove(stickItem, 1)) { GameEvents.Message(Loc.Get("msg.needstick"), MessageKind.Denied); return; }
                fuelMinutes = Mathf.Max(fuelMinutes, stickItem.fuelMinutes + 20f);
                Ignite();
                return;
            }

            // Hand drill: spin a stick between the palms. Needs a stick (it is used up) and dry tinder in the pit.
            if (!inv.Remove(stickItem, 1)) { GameEvents.Message(Loc.Get("msg.needstick"), MessageKind.Denied); return; }
            if (fuelMinutes <= 0f) fuelMinutes = startFuelMinutes * 0.5f;
            Ignite();
        }

        public bool CanCatch => !lit;

        /// <summary>A spark landed in dry tinder.</summary>
        public void Catch()
        {
            if (lit) return;
            if (fuelMinutes <= 0f) fuelMinutes = startFuelMinutes * 0.5f;
            Ignite();
            Share();
        }

        private void Ignite()
        {
            SetLit(true, false);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, transform.position);
            GameEvents.Message(Loc.Get("msg.firelit"));
            GameEvents.FireLit(transform.position);
            if (firstFireEver)
            {
                firstFireEver = false;
                PlayerAudio.Play(PlayerAudio.Sfx.Sting, 0.5f);
            }
        }
    }
}

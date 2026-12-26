using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;
using LastEmber.World;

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
        [Tooltip("A thing lying this close (m) to the middle of a lit fire is in the flames.")]
        [SerializeField] private float flameRadius = 0.6f;
        [Tooltip("Real seconds in the flames before it is gone (pick it up before then to save it).")]
        [SerializeField] private float burnItemSeconds = 3f;
        [Header("Signal smoke (#97)")]
        [Tooltip("Most game minutes of thick smoke a fire holds at once.")]
        [SerializeField] private float maxSmokeMinutes = 30f;
        [Tooltip("Game minutes over which thick smoke thins back to normal at its end.")]
        [SerializeField] private float smokeThinMinutes = 5f;
        [Tooltip("Thick smoke: times more puffs, bigger puffs, longer-lived (a taller column).")]
        [SerializeField] private float thickRate = 3f;
        [SerializeField] private float thickSize = 2.2f;
        [SerializeField] private float thickLife = 2.5f;
        [SerializeField] private Color thickColor = new Color(0.32f, 0.31f, 0.3f, 0.85f);
        [Tooltip("Burns forever from the start (main menu decoration).")]
        [SerializeField] private bool eternal;

        private float fuelMinutes;
        private float emberMinutesLeft;
        // a clay cup being fired in the embers (#28): its item id and the burning minutes it has had
        private string firingItem;
        private float firingMinutes;
        private GameObject firingVisual;
        // food left over the flames until it is ready: the raw item and the game minutes still needed
        [Tooltip("Game minutes food needs over the flames (practised hands place it better: up to 30% less).")]
        [SerializeField] private float cookGameMinutes = 10f;
        private class Dish { public string item; public float left; public GameObject visual; }
        private readonly List<Dish> dishes = new List<Dish>();
        private bool lit;
        private static bool firstFireEver = true;
        private float flickerSeed;

        [Tooltip("Game minutes of hard rain that put out a fire with no roof.")]
        [SerializeField] private float rainDouseMinutes = 25f;
        private float soaked;
        private float smokeMinutes;
        private float smokeShown = -1f;
        private bool smokeBaseRead;
        private float baseSmokeRate, baseSmokeSize, baseSmokeLife;
        private ParticleSystem.MinMaxGradient baseSmokeColor;

        public ParticleSystem Flames => flames;
        public ParticleSystem Smoke => smoke;
        public ParticleSystem Embers => embers;
        public bool IsLit => lit;
        public bool Eternal => eternal;
        /// <summary>Burning or embers still glowing: too hot to take apart.</summary>
        public bool IsHot => lit || EmbersHot;
        public float FuelMinutes => fuelMinutes;
        public float Fuel01 => fuelMinutes / maxFuelMinutes;
        public bool ThickSmoke => lit && smokeMinutes > 0f;

        private void Awake()
        {
            flickerSeed = Random.value * 10f;
            fuelMinutes = startFuelMinutes;
            if (crackle != null && crackle.clip == null) crackle.clip = ProceduralAudio.GetRandom("fire");
            SetLit(eternal, true);
            ApplyQuality();
        }

        protected virtual void OnEnable() => GameEvents.OnQualityChanged += ApplyQuality;
        protected virtual void OnDisable() => GameEvents.OnQualityChanged -= ApplyQuality;

        // Online: tells the others how this fire is now (lit, fuel, embers) after someone touched it.
        protected void Share()
        {
            var s = new StructureSave { recipe = "fire", position = transform.position };
            Capture(s);
            GameEvents.StructureChanged(s);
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
            smokeShown = -1f; // the cap was reset: thick smoke sets its own again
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
            RainOn(gameMinutes);
            if (!lit && firingItem != null && firingVisual == null) ShowFiring(FiringDone);
            foreach (var d in dishes) if (d.visual == null) ShowCooking(d);
            if (lit)
            {
                var stone = FireStone.Near(transform.position); // the New Year meteorite
                if (!eternal) fuelMinutes -= gameMinutes * (stone != null ? stone.FuelUse : 1f);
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
                heat.output = strength * (stone != null ? stone.HeatBoost : 1f);
                crackle.volume = 0.55f * strength * SoundSettings.Effects;
                LeanWithWind(smoke, windOnSmoke);
                LeanWithWind(embers, windOnSparks);
                BurnThrownItems(Time.deltaTime);
                FireCup(gameMinutes);
                Cook(gameMinutes);
                if (smokeMinutes > 0f) smokeMinutes = Mathf.Max(0f, smokeMinutes - gameMinutes);
                ShowSmoke();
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

        // rain drowns a fire and its embers unless a roof is over it (#123)
        private void RainOn(float gameMinutes)
        {
            float rain = Weather.Rain;
            if (eternal || (!lit && !EmbersHot) || rain < 0.2f || Shelter.At(transform.position + Vector3.up * 0.3f) != null)
            {
                soaked = Mathf.Max(0f, soaked - gameMinutes);
                return;
            }
            if (!lit) { emberMinutesLeft = Mathf.Max(0f, emberMinutesLeft - gameMinutes * rain * 4f); return; }
            float half = rainDouseMinutes * 0.5f;
            bool warn = soaked < half && soaked + gameMinutes * rain >= half;
            soaked += gameMinutes * rain;
            if (warn) GameEvents.Message(Loc.Get("msg.fireinrain"), MessageKind.Ambient);
            if (soaked < rainDouseMinutes) return;
            soaked = 0f;
            emberMinutesLeft = 0f;
            SetLit(false, false);
            GameEvents.Message(Loc.Get("msg.firedoused"), MessageKind.Ambient);
        }

        /// <summary>Things thrown into the flames burn up; fuel among them feeds the fire (#219).</summary>
        private void BurnThrownItems(float dt)
        {
            var items = WorldItem.Dropped;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var w = items[i];
                if (w == null || w.item == null || w.item.flameproof || w.count <= 0) continue;
                Vector3 d = w.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 1f || d.x * d.x + d.z * d.z > flameRadius * flameRadius) continue;
                if ((w.secondsInFire += dt) < burnItemSeconds) continue;
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, transform.position, 0.4f);
                AddSmoke(w.item, w.count);
                float add = (w.item == stickItem ? Mathf.Max(20f, w.item.fuelMinutes) : w.item.fuelMinutes) * w.count;
                w.count = 0; // gone at once, also for a second fire this frame
                GameEvents.ItemTaken(w.netId, 0);
                Destroy(w.gameObject);
                if (add <= 0f) continue;
                fuelMinutes = Mathf.Min(maxFuelMinutes, fuelMinutes + add);
                Share();
            }
        }

        /// <summary>Green leaves on a burning fire make thick dark smoke for a while: a signal seen from afar (#97).
        /// It marks the fire only, never the one who lit it.</summary>
        public void AddSmoke(ItemDefinition item, int count)
        {
            if (!lit || item == null || item.smokeMinutes <= 0f || count <= 0) return;
            SetSmokeMinutes(smokeMinutes + item.smokeMinutes * count);
        }

        public void SetSmokeMinutes(float minutes)
        {
            smokeMinutes = lit ? Mathf.Clamp(minutes, 0f, maxSmokeMinutes) : 0f;
            ShowSmoke();
            Share();
        }

        // Thick smoke: more, bigger, longer-lived and darker puffs, thinning back over its last minutes.
        private void ShowSmoke()
        {
            if (smoke == null) return;
            float k = lit ? Mathf.Clamp01(smokeMinutes / Mathf.Max(0.01f, smokeThinMinutes)) : 0f;
            if (Mathf.Abs(k - smokeShown) < 0.02f && (k > 0f || smokeShown == 0f)) return;
            smokeShown = k;
            var main = smoke.main;
            var emission = smoke.emission;
            if (!smokeBaseRead)
            {
                smokeBaseRead = true;
                baseSmokeRate = emission.rateOverTimeMultiplier;
                baseSmokeSize = main.startSizeMultiplier;
                baseSmokeLife = main.startLifetimeMultiplier;
                baseSmokeColor = main.startColor;
            }
            var q = QualityManager.Instance;
            float amount = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            emission.rateOverTimeMultiplier = baseSmokeRate * Mathf.Lerp(1f, thickRate, k);
            main.startSizeMultiplier = baseSmokeSize * Mathf.Lerp(1f, thickSize, k);
            main.startLifetimeMultiplier = baseSmokeLife * Mathf.Lerp(1f, thickLife, k);
            main.maxParticles = Mathf.Max(8, Mathf.RoundToInt(baseMax(smoke) * amount * Mathf.Lerp(1f, thickRate, k)));
            Color from = baseSmokeColor.mode == ParticleSystemGradientMode.Color ? baseSmokeColor.color : baseSmokeColor.colorMax;
            main.startColor = k <= 0f ? baseSmokeColor : new ParticleSystem.MinMaxGradient(Color.Lerp(from, thickColor, k));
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
            if (!value) smokeMinutes = 0f;
            ShowSmoke();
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

        // ---------- cups (#28) ----------

        private static ItemDefinition ItemById(string id)
        {
            var me = PlayerContext.Local;
            return me != null && me.Bag.Database != null && !string.IsNullOrEmpty(id) ? me.Bag.Database.Get(id) : null;
        }

        private ItemDefinition Firing => ItemById(firingItem);
        private bool FiringDone => Firing != null && firingMinutes >= Firing.fireMinutes;

        /// <summary>The cup in the fire hardens only while it burns; it glows, then shows fired.</summary>
        private void FireCup(float gameMinutes)
        {
            var item = Firing;
            if (item == null) return;
            bool wasDone = FiringDone;
            firingMinutes += gameMinutes;
            if (!wasDone && FiringDone) ShowFiring(true);
            else if (firingVisual == null) ShowFiring(FiringDone);
        }

        private void ShowFiring(bool done)
        {
            if (firingVisual != null) Destroy(firingVisual);
            var item = Firing;
            if (item == null) return;
            var look = done && item.firesInto != null ? item.firesInto : item;
            if (look.worldPrefab == null) return;
            // on its side in the embers, near the edge of the fire
            firingVisual = Instantiate(look.worldPrefab, transform.position + transform.right * flameRadius * 0.45f + Vector3.up * 0.05f,
                transform.rotation * Quaternion.Euler(80f, 30f, 0f), transform);
            CraftVisual.Strip(firingVisual);
            firingVisual.name = "FiringCup";
        }

        // ---------- food over the fire ----------

        private bool Done(Dish d) => d.left <= 0f && ItemById(d.item) != null;
        private bool CookDone => dishes.Exists(Done);

        private void Cook(float gameMinutes)
        {
            foreach (var d in dishes)
            {
                if (d.left <= 0f || ItemById(d.item) == null) continue;
                d.left -= gameMinutes;
                if (d.left > 0f) continue;
                ShowCooking(d);
                GameEvents.Message(Loc.Get("msg.cook.ready"), MessageKind.Event);
            }
        }

        private void ShowCooking(Dish d)
        {
            if (d.visual != null) Destroy(d.visual);
            var item = ItemById(d.item);
            if (item == null) return;
            var look = Done(d) ? item.cookedResult : item;
            if (look == null || look.worldPrefab == null) return;
            // the first in the middle, the rest spiralling out round it
            int i = dishes.IndexOf(d);
            var out_ = Quaternion.Euler(0f, i * 137.5f, 0f) * transform.forward * (0.13f * Mathf.Sqrt(i));
            d.visual = Instantiate(look.worldPrefab, transform.position + Vector3.up * 0.25f + out_, transform.rotation, transform);
            CraftVisual.Strip(d.visual);
            d.visual.name = "CookingFood";
        }

        private void ClearDishes()
        {
            foreach (var d in dishes) if (d.visual != null) Destroy(d.visual);
            dishes.Clear();
        }

        /// <summary>Takes all the ready food off, or puts the raw food in hand on the flames. True if one was done.</summary>
        private bool CookAct(PlayerContext p)
        {
            if (CookDone)
            {
                for (int i = dishes.Count - 1; i >= 0; i--)
                {
                    var d = dishes[i];
                    if (!Done(d)) continue;
                    var done = ItemById(d.item).cookedResult;
                    if (d.visual != null) Destroy(d.visual);
                    dishes.RemoveAt(i);
                    if (done != null) p.Bag.Give(done, 1);
                }
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
                GameEvents.Message(Loc.Get("msg.cooked"));
                return true;
            }
            var held = p.HeldItem;
            if (!lit || held == null || held.cookedResult == null || !p.Bag.Inventory.Remove(held, 1)) return false;
            var dish = new Dish { item = held.id, left = cookGameMinutes * (1f - 0.3f * p.Skills.Model.Level01(Skill.Hands)) };
            dishes.Add(dish);
            ShowCooking(dish);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
            GameEvents.Message(Loc.Get("msg.cook.on"));
            return true;
        }

        private string CupLabel(PlayerContext p)
        {
            if (FiringDone) return Loc.Get("hud.cup.takeout");
            var held = p.Equipment.HeldStack;
            if (!lit || held == null || held.item == null) return null;
            if ((held.item.firesInto != null || held.item.burstsInFire) && firingItem == null) return Loc.Get("hud.cup.fire");
            if (TeaBrewing.CanBrew(held)) return TeaBrewing.Label(held);
            return null;
        }

        /// <summary>Cup actions at the fire. True if one was done.</summary>
        private bool CupAct(PlayerContext p)
        {
            var inv = p.Bag.Inventory;
            if (FiringDone)
            {
                var item = Firing;
                firingItem = null; firingMinutes = 0f;
                if (firingVisual != null) Destroy(firingVisual);
                var tea = p.Bag.Database.Tea;
                if (Random.value < TeaModel.CrackChance(item.fireCrackChance, p.Skills.Model.Level01(Skill.Hands), tea))
                {
                    PlayerAudio.PlayNamed("crack", 0.7f);
                    GameEvents.Message(Loc.Get("msg.cup.cracked"), MessageKind.Denied);
                }
                else
                {
                    p.Bag.Give(item.firesInto, 1);
                    PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
                    GameEvents.Message(Loc.Get("msg.cup.fired"), MessageKind.Event);
                    GameEvents.SkillPractice(Skill.Hands, "fire_cup");
                }
                return true;
            }
            var held = p.Equipment.HeldStack;
            if (!lit || held == null || held.item == null) return false;
            if ((held.item.firesInto != null || held.item.burstsInFire) && firingItem == null)
            {
                var cup = held.item;
                inv.TakeSlot(p.Equipment.SelectedSlot, 1);
                var tea = p.Bag.Database.Tea;
                if (cup.burstsInFire && Random.value < tea.wetBurstChance)
                {
                    // the water in wet clay boils and blows it apart
                    PlayerAudio.PlayNamed("crack", 0.9f);
                    p.Look.Shake(0.05f);
                    GameEvents.Message(Loc.Get("msg.cup.burst"), MessageKind.Denied);
                    return true;
                }
                firingItem = (cup.burstsInFire && cup.driesInto != null ? cup.driesInto : cup).id;
                firingMinutes = 0f;
                ShowFiring(false);
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
                GameEvents.Message(Loc.Get("msg.cup.firing"));
                return true;
            }
            if (TeaBrewing.CanBrew(held))
            {
                p.GetComponent<TeaBrewing>().Begin(this);
                return true;
            }
            return false;
        }

        public virtual void Capture(StructureSave s)
        {
            s.cookingItem = dishes.Count > 0 ? dishes[0].item : null;
            s.cookingLeft = dishes.Count > 0 ? dishes[0].left : 0f;
            s.alsoCooking = new List<CookSave>();
            for (int i = 1; i < dishes.Count; i++) s.alsoCooking.Add(new CookSave { item = dishes[i].item, left = dishes[i].left });
            s.firingItem = firingItem;
            s.firingMinutes = firingMinutes;
            s.lit = lit;
            s.fuelMinutes = fuelMinutes;
            s.emberMinutesLeft = emberMinutesLeft;
            s.smokeMinutes = smokeMinutes;
            if (TryGetComponent<HearthStones>(out var hearth)) hearth.Capture(s);
        }

        public virtual void Restore(StructureSave s)
        {
            fuelMinutes = Mathf.Clamp(s.fuelMinutes, 0f, maxFuelMinutes);
            emberMinutesLeft = Mathf.Clamp(s.emberMinutesLeft, 0f, emberMinutes);
            if (s.lit) firstFireEver = false;
            SetLit(s.lit, true);
            smokeMinutes = s.lit ? Mathf.Clamp(s.smokeMinutes, 0f, maxSmokeMinutes) : 0f;
            ShowSmoke();
            ClearDishes(); // shown again next frame, raw or done
            if (!string.IsNullOrEmpty(s.cookingItem)) dishes.Add(new Dish { item = s.cookingItem, left = s.cookingLeft });
            if (s.alsoCooking != null) foreach (var c in s.alsoCooking) if (!string.IsNullOrEmpty(c.item)) dishes.Add(new Dish { item = c.item, left = c.left });
            if (s.firingItem != firingItem && firingVisual != null) Destroy(firingVisual);
            firingItem = string.IsNullOrEmpty(s.firingItem) ? null : s.firingItem;
            firingMinutes = Mathf.Max(0f, s.firingMinutes);
            if (TryGetComponent<HearthStones>(out var hearth)) hearth.Restore(s);
        }

        private bool EmbersHot => !lit && emberMinutesLeft > 0f;

        public virtual string GetDisplayName(PlayerContext p)
        {
            string name = lit ? Loc.Get("name.campfire") : EmbersHot ? Loc.Get("name.embers") : Loc.Get("name.firepit");
            return TryGetComponent<HearthStones>(out var h) && h.Level > 0
                ? RarityText.Tagged(Loc.Format("hearth.name", name, h.Level), h.Rarity) : name;
        }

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

        /// <summary>What the held torch or ember carrier can do at any open flame.</summary>
        public static string TakeFireLabel(PlayerContext p)
        {
            var torch = Torch(p);
            if (torch == null) return null;
            if (torch.item.smoulders) return Loc.Get("hud.takeember");
            return torch.lit ? null : Loc.Get("hud.lighttorch");
        }

        public static bool TakeFire(PlayerContext p, Vector3 at)
        {
            var torch = Torch(p);
            if (torch != null && torch.item.smoulders)
            {
                // a fresh piece of fungus takes an ember from the fire (and renews a weak one)
                var fungus = torch.item.refuelItem;
                if (fungus != null && !p.Bag.Inventory.Remove(fungus, 1)) { GameEvents.Message(Loc.Get("msg.needfungus"), MessageKind.Denied); return true; }
                torch.lit = true; torch.burnedMinutes = 0f;
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, at);
                GameEvents.Message(Loc.Get("msg.emberfilled"));
                return true;
            }
            if (torch != null && !torch.lit)
            {
                torch.lit = true;
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, at);
                GameEvents.Message(Loc.Get("msg.torchlit"));
                return true;
            }
            return false;
        }

        public virtual string GetActionLabel(PlayerContext p)
        {
            var held = p.HeldItem;
            var torch = Torch(p);
            var take = lit ? TakeFireLabel(p) : null;
            if (take != null) return take;
            var cupLabel = CupLabel(p);
            if (cupLabel != null) return cupLabel;
            if (CookDone) return Loc.Get("hud.cook.takeout");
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

        public virtual float GetHoldSeconds(PlayerContext p)
        {
            if (FiringDone || CookDone || lit) return 0f;
            if (Flame(p) != null) return emberRelightSeconds;
            return EmbersHot ? emberRelightSeconds : drillSeconds;
        }

        public virtual void Interact(PlayerContext p)
        {
            Act(p);
            Share();
        }

        private void Act(PlayerContext p)
        {
            var inv = p.Bag.Inventory;
            var torch = Torch(p);
            if (lit && TakeFire(p, transform.position)) return;
            if (CupAct(p)) return;
            if (CookAct(p)) return;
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
                var fuel = FuelToAdd(p);
                if (fuel != null && inv.Remove(fuel, 1)) AddFuel(fuel);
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

        /// <summary>Real seconds to get it burning by hand, and to cook one thing over it.</summary>
        public float LightSeconds => EmbersHot ? emberRelightSeconds : drillSeconds;
        public float CookSeconds => cookSeconds;
        public bool HasStick(Inventory bag) => bag.Has(stickItem);

        /// <summary>One of your people lights it with a stick from their bag, as you would.</summary>
        public bool LightFrom(Inventory bag)
        {
            if (lit || !bag.Remove(stickItem, 1)) return false;
            fuelMinutes = Mathf.Max(fuelMinutes, EmbersHot ? stickItem.fuelMinutes + 20f : startFuelMinutes * 0.5f);
            Ignite(false);
            Share();
            return true;
        }

        /// <summary>One of your people puts something on the fire.</summary>
        public bool FeedFrom(Inventory bag, ItemDefinition fuel)
        {
            if (!lit || fuel == null || !bag.Remove(fuel, 1)) return false;
            AddFuel(fuel);
            Share();
            return true;
        }

        private void AddFuel(ItemDefinition fuel)
        {
            float add = fuel == stickItem ? Mathf.Max(20f, fuel.fuelMinutes) : fuel.fuelMinutes;
            fuelMinutes = Mathf.Min(maxFuelMinutes, fuelMinutes + add);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
            AddSmoke(fuel, 1);
        }

        private void Ignite(bool byYou = true)
        {
            SetLit(true, false);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, transform.position);
            if (!byYou) return; // not your deed: no message, no count
            GameEvents.Message(Loc.Get("msg.firelit"));
            GameEvents.FireLit(transform.position);
            if (firstFireEver)
            {
                firstFireEver = false;
                PlayerAudio.PlayMusic(PlayerAudio.Sfx.Sting);
            }
        }
    }
}

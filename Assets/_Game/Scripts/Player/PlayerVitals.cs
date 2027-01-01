using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// Runs the <see cref="VitalsModel"/> each frame with the world state around the player
    /// (temperature, fire, water) and turns results into events, effects and death.
    /// </summary>
    public class PlayerVitals : MonoBehaviour
    {
        [SerializeField] private SurvivalSettings settings;
        [SerializeField] private TemperatureSettings temperature;
        [Tooltip("Game days a broken leg needs to heal with a splint.")]
        [SerializeField] private float brokenLegHealDays = 3f;
        [SerializeField] private float brokenLegFallHeight = 4f;
        [Tooltip("Healing speed with no splint (1/3 = three times as long).")]
        [SerializeField] private float unsplintedHealRate = 1f / 3f;
        [Tooltip("Faster healing from a splint tied by fully skilled hands.")]
        [SerializeField] private float splintHandsBonus = 0.25f;

        public VitalsModel Model { get; private set; }
        public SurvivalSettings Settings => settings;
        public float EffectiveTemperature { get; private set; }
        public float AmbientTemperature { get; private set; }
        public bool NearFire { get; private set; }
        public bool IsCoveredWithHide { get; private set; }
        public bool CanUseHideCover => IsCoveredWithHide ||
            HasHideCoverTechnology(GetComponent<CraftingSystem>()?.Book);
        public bool IsDead { get; private set; }
        /// <summary>Debug command: health never drops below 1, so nothing can kill you.</summary>
        public bool Immortal { get; set; }

        public const string HideCoverTechnologyId = "hide_cover";

        public static bool HasHideCoverTechnology(RecipeBook book)
        {
            var recipe = book != null ? book.FindRecipe(HideCoverTechnologyId) : null;
            return recipe != null && book.IsKnown(recipe);
        }
        public bool BrokenLeg => brokenLegHoursLeft > 0f;
        public bool Splinted => BrokenLeg && splinted;
        /// <summary>Splinted hours of healing done per game hour; a body that heals fast mends sooner.</summary>
        public static float LegHealRate(bool splinted, float healScale, float hands01, float unsplinted, float handsBonus) =>
            healScale * (splinted ? 1f + handsBonus * hands01 : unsplinted);
        public bool IsLimping => BrokenLeg || Model.Health < settings.lowThreshold;
        public float MovementMultiplier => BrokenLeg ? 0.55f : Model.Warmth <= 0f ? 0.75f : 1f;
        /// <summary>Where you wake after dying: the last bed you slept in, else where the world began.</summary>
        public Vector3 RespawnPoint { get; set; }
        public bool HasSleepSpot { get; private set; }
        public bool Sleeping { get; set; }
        /// <summary>Sitting on a seat (#187): set by <see cref="PlayerSeat"/>.</summary>
        public bool Seated { get; set; }
        public float SleepQuality { get; set; }
        /// <summary>Under a shelter's roof right now.</summary>
        public bool Sheltered { get; private set; }

        /// <summary>Sleeping in a bed makes it the place you wake after dying (#55).</summary>
        // Beds slept in, newest last: if the newest is taken apart, you wake at the one before it.
        private readonly List<Vector3> sleepSpots = new List<Vector3>();
        private Vector3 wildSpot; // where you wake with no bed left

        public void SetSleepSpot(Vector3 spot)
        {
            sleepSpots.RemoveAll(s => (s - spot).sqrMagnitude < BedReach * BedReach);
            sleepSpots.Add(spot);
            if (sleepSpots.Count > settings.rememberedBeds) sleepSpots.RemoveAt(0);
            RespawnPoint = spot;
            HasSleepSpot = true;
        }

        private const float BedReach = 1.5f; // a remembered spot still has its bed within this (m)

        // The newest remembered bed that still stands.
        private void PickBed()
        {
            var beds = FindObjectsByType<LastEmber.Building.FurBed>(FindObjectsSortMode.None);
            for (int i = sleepSpots.Count - 1; i >= 0; i--)
            {
                foreach (var b in beds)
                    if ((b.transform.position - sleepSpots[i]).sqrMagnitude < BedReach * BedReach)
                    {
                        RespawnPoint = sleepSpots[i];
                        HasSleepSpot = true;
                        return;
                    }
                sleepSpots.RemoveAt(i);
            }
            HasSleepSpot = false;
            RespawnPoint = wildSpot;
        }
        public DamageType LastDamageType { get; private set; } = DamageType.Generic;
        /// <summary>Which animal (definition id) did the last animal damage.</summary>
        public string LastAttacker { get; private set; }
        public float AirRemaining { get; private set; }
        public float Air01 => settings.breathSeconds <= 0f ? 0f : Mathf.Clamp01(AirRemaining / settings.breathSeconds);
        public bool IsHeadUnderwater { get; private set; }
        public float DrowningBlur01 => IsHeadUnderwater
            ? 1f - Mathf.Clamp01(AirRemaining / Mathf.Max(0.01f, settings.breathSeconds * 0.5f)) : 0f;

        private PlayerContext ctx;

        private string pendingPoisonItem;  // the deadly mushroom whose poisoning has not started yet
        private float drowningDamageTimer;
        private float brokenLegHoursLeft;
        private bool splinted;
        private float lowWarnCooldown;
        private bool warnedCold, warnedHunger, warnedThirst, warnedTired;
        private float burnMessageCooldown;
        private int vomitStage = -1;

        /// <summary>Takes the body of the current kind of person (also when it changes during play).</summary>
        public void ApplyHumanType()
        {
            var h = GameSession.Human;
            var d = GameSession.Level;
            Model.ColdLossScale = h.coldLossMultiplier * d.coldLoss;
            Model.HungerScale = h.hungerMultiplier * d.hunger;
            Model.StaminaDrainScale = h.staminaDrainMultiplier * d.staminaDrain;
            Model.StaminaRegenScale = h.staminaRegenMultiplier;
            Model.DamageTakenScale = h.damageTakenMultiplier * d.damageTaken;
            Model.HealScale = h.healMultiplier * d.heal;
            Model.RestDrainScale = h.restDrainMultiplier * d.restDrain;
        }

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            Model = new VitalsModel(settings);
            ApplyHumanType();
            AirRemaining = settings.breathSeconds;
            TemperatureService.Settings = temperature;
            RespawnPoint = wildSpot = transform.position;
        }

        private void OnEnable() { GameEvents.OnInventoryChanged += ValidateHideCover; GameEvents.OnInventoryChanged += ValidateClothes; }
        private void OnDisable() { GameEvents.OnInventoryChanged -= ValidateHideCover; GameEvents.OnInventoryChanged -= ValidateClothes; }

        // ---------- Clothes (#43, #110) ----------
        // The worn pieces stay in the bag; one per body place. Lose the piece and it comes off.
        private string wornBody, wornHead, wornNeck;

        public bool IsWearing(ItemDefinition item) => item != null && item.clothingSlot != ClothingSlot.None && WornId(item.clothingSlot) == item.id;
        private string WornId(ClothingSlot slot) => slot == ClothingSlot.Body ? wornBody : slot == ClothingSlot.Head ? wornHead : slot == ClothingSlot.Neck ? wornNeck : null;
        private void SetWorn(ClothingSlot slot, string id) { if (slot == ClothingSlot.Body) wornBody = id; else if (slot == ClothingSlot.Head) wornHead = id; else if (slot == ClothingSlot.Neck) wornNeck = id; }
        /// <summary>The item id worn round the neck (an amulet), or null.</summary>
        public string WornNeck => wornNeck;
        /// <summary>The item worn in a place (hat, body piece), or null.</summary>
        public ItemDefinition WornItem(ClothingSlot slot)
        {
            var id = WornId(slot);
            return string.IsNullOrEmpty(id) || ctx == null || ctx.Bag == null || ctx.Bag.Database == null ? null : ctx.Bag.Database.Get(id);
        }
        public bool IsWearingId(string id) => !string.IsNullOrEmpty(id) && (wornBody == id || wornHead == id || wornNeck == id);

        /// <summary>Cold the worn clothes keep off, in degrees C (before wetness).</summary>
        public float ClothingInsulationC
        {
            get
            {
                if (ctx == null || ctx.Bag == null || ctx.Bag.Database == null) return 0f;
                float sum = 0f;
                foreach (var id in new[] { wornBody, wornHead })
                {
                    var item = string.IsNullOrEmpty(id) ? null : ctx.Bag.Database.Get(id);
                    if (item != null) sum += item.insulationC;
                }
                return sum;
            }
        }

        /// <summary>Puts a piece of clothing on (replacing the one in its place) or takes it off.</summary>
        public bool ToggleWear(ItemDefinition item)
        {
            if (IsDead || item == null || item.clothingSlot == ClothingSlot.None) return false;
            bool off = IsWearing(item);
            SetWorn(item.clothingSlot, off ? null : item.id);
            GameEvents.Message(Loc.Format(off ? "msg.takeoff" : "msg.wear", item.Title.ToLowerInvariant()));
            return true;
        }

        private void ValidateClothes()
        {
            if (ctx == null || ctx.Bag == null) return;
            if (!string.IsNullOrEmpty(wornBody) && ctx.Bag.Inventory.Count(wornBody) <= 0) wornBody = null;
            if (!string.IsNullOrEmpty(wornNeck) && ctx.Bag.Inventory.Count(wornNeck) <= 0) wornNeck = null;
            if (!string.IsNullOrEmpty(wornHead) && ctx.Bag.Inventory.Count(wornHead) <= 0) wornHead = null;
        }

        /// <summary>Toggles the existing hide item as a reusable body cover.</summary>
        public bool ToggleHideCover()
        {
            if (IsDead || Model.IsDead) return false;
            bool cover = !IsCoveredWithHide;
            if (cover && !CanUseHideCover)
            {
                GameEvents.Message(Loc.Get("msg.needcovertech"), MessageKind.Denied);
                return false;
            }
            if (cover && ctx.Bag.Inventory.Count("hide") <= 0)
            {
                GameEvents.Message(Loc.Get("msg.needhide"), MessageKind.Denied);
                return false;
            }

            IsCoveredWithHide = cover;
            GameEvents.Message(Loc.Get(cover ? "msg.covered" : "msg.uncovered"));
            return true;
        }

        private void ValidateHideCover()
        {
            if (!IsCoveredWithHide || ctx == null || ctx.Bag == null ||
                ctx.Bag.Inventory.Count("hide") > 0) return;

            IsCoveredWithHide = false;
        }

        private void Update()
        {
            if (IsDead || GameSession.LocalSafe) return; // away: as if out of the world
            float dt = Time.deltaTime;
            float hours = GameClock.ToGameHours(dt);
            Vector3 pos = transform.position;

            var shelter = Shelter.At(pos + Vector3.up * 0.3f);
            Sheltered = shelter != null;
            AmbientTemperature = TemperatureService.AmbientAt(pos, Sheltered);
            if (Sheltered) AmbientTemperature += (shelter.cave ? temperature.caveWarmthC : shelter.hide ? temperature.hideTentWarmthC : temperature.shelterWarmthC)
                + temperature.shelterHandsWarmthC * ctx.Skills.Model.Level01(Skill.Hands);
            float heat = HeatSource.TotalHeatAt(pos + Vector3.up * 0.5f);
            NearFire = HeatSource.IsNearFire(pos);
            float water = ctx.Motor.InWater ? temperature.inWaterOffset * Mathf.Clamp01(ctx.Motor.WaterDepth / 0.6f) : 0f;
            EffectiveTemperature = Model.WithClothing(AmbientTemperature + heat + water, ClothingInsulationC);
            // sitting close and facing the fire, hands out to it; skilled hands keep the fire just right
            if (Seated && NearFire) EffectiveTemperature += temperature.seatedFireWarmthC * (1f + ctx.Skills.Model.Level01(Skill.Hands) * temperature.seatedHandsBonus); // Hide covering slows the rate of warmth change.

            var res = Model.Tick(new VitalsModel.TickInput
            {
                GameHours = hours,
                EffectiveTemperatureC = EffectiveTemperature,
                HardWork = ctx.Motor.IsSprinting,
                InWater = ctx.Motor.InWater,
                NearFire = NearFire,
                CoveredWithHide = IsCoveredWithHide,
                Rain = Sheltered ? 0f : Weather.Rain,
                InSun = !Sheltered && !GameClock.IsNight, // shortcut: tree shade and clouds don't slow drying
                RealSeconds = dt,
                Sleeping = Sleeping,
                Seated = Seated,
                SleepQuality = SleepQuality,
            });
            Model.TickStamina(dt, ctx.Motor.IsSprinting);
            TickBreathing(dt);

            if (res.DelayedPoisonStarted)
            {
                var item = ctx.Bag.Database != null ? ctx.Bag.Database.Get(pendingPoisonItem) : null;
                ItemKnowledge.Learn(pendingPoisonItem);
                pendingPoisonItem = null;
                GameEvents.PlayerIll();
                GameEvents.Message(Loc.Format("msg.deadlysick", item != null ? item.Title.ToLowerInvariant() : Loc.Get("name.mushroom")), MessageKind.WarnSick);
            }
            if (res.InfectionStarted) { GameEvents.PlayerIll(); GameEvents.Message(Loc.Get("msg.infected"), MessageKind.WarnSick); }
            if (res.InfectionPassed) GameEvents.Message(Loc.Get("msg.infectionpassed"), MessageKind.Event);
            if (res.Total > 0f)
            {
                DamageType type = res.ColdDamage > 0 ? DamageType.Cold : res.DehydrationDamage > 0 ? DamageType.Dehydration :
                    res.StarvationDamage > 0 ? DamageType.Starvation : DamageType.Poison;
                LastDamageType = type;
                GameEvents.PlayerDamaged(res.Total, type);
            }

            if (brokenLegHoursLeft > 0f) MendLeg(hours);
            if (HeatSource.IsWithinFireReach(pos, settings.fireBurnRadius)) { Burn(dt); onFireLeft = settings.onFireSeconds; }
            else if (onFireLeft > 0f) BurnOn(dt);
            if (onFireLeft > 0f && !IsDead) Model.Warmth = VitalsModel.Max; // flames warm you fully (and still hurt)

            WarnLowVitals(dt);
            WarnVomit();
            ctx.Look.SetShiver(Model.Warmth < settings.lowThreshold ? Mathf.InverseLerp(settings.lowThreshold, 0f, Model.Warmth) : 0f);

            if (Immortal && Model.Health < 1f) Model.Health = 1f;
            if (Model.IsDead) Die();
        }

        private void MendLeg(float hours)
        {
            brokenLegHoursLeft -= hours * LegHealRate(splinted, Model.HealScale, ctx.Skills.Model.Level01(Skill.Hands),
                unsplintedHealRate, splintHandsBonus);
            if (brokenLegHoursLeft > 0f) return;
            brokenLegHoursLeft = 0f;
            splinted = false;
            GameEvents.Message(Loc.Get("msg.leghealed"), MessageKind.Event);
        }

        public void BreakLeg()
        {
            brokenLegHoursLeft = brokenLegHealDays * 24f;
            splinted = false; // a new break needs a new splint
            GameEvents.Message(Loc.Get("msg.legbroken"), MessageKind.WarnSick);
        }

        public void HealLeg()
        {
            brokenLegHoursLeft = 0f;
            splinted = false;
        }

        /// <summary>Ties a splint round a broken leg. False (with the reason) when there is nothing to tie it to.</summary>
        public bool ApplySplint()
        {
            if (!BrokenLeg || splinted)
            {
                GameEvents.Message(Loc.Get(BrokenLeg ? "msg.alreadysplinted" : "msg.notbroken"), MessageKind.Denied);
                return false;
            }
            splinted = true;
            GameEvents.Message(Loc.Get("msg.splinted"), MessageKind.Event);
            return true;
        }

        private void TickBreathing(float dt)
        {
            IsHeadUnderwater = RiverWater.HasWater && ctx.Camera != null &&
                               ctx.Camera.transform.position.y < RiverWater.Level;
            if (!IsHeadUnderwater)
            {
                AirRemaining = Mathf.Min(settings.breathSeconds, AirRemaining + settings.breathRecoveryPerSecond * dt);
                drowningDamageTimer = 0f;
                return;
            }
            AirRemaining = Mathf.Max(0f, AirRemaining - dt);
            if (AirRemaining > 0f) return;
            drowningDamageTimer += dt;
            while (drowningDamageTimer >= 1f && !IsDead)
            {
                drowningDamageTimer -= 1f;
                TakeDamage(settings.drowningDamagePerSecond, DamageType.Drowning);
            }
        }

        // Poison makes you vomit every half hour. Not saved: after loading a save, the next message waits for the next half hour.
        private void WarnVomit()
        {
            if (!Model.IsPoisoned) { vomitStage = -1; return; }
            int stage = Mathf.CeilToInt(Model.PoisonHoursLeft / settings.poisonVomitIntervalHours);
            if (vomitStage < 0) { vomitStage = stage; return; }
            if (stage >= vomitStage) return;
            vomitStage = stage;
            GameEvents.Message(Loc.Get("msg.vomit"), MessageKind.WarnSick);
        }

        private void WarnLowVitals(float dt)
        {
            lowWarnCooldown -= dt;
            if (lowWarnCooldown > 0f) return;
            float low = settings.lowThreshold;
            if (Model.Warmth < low && !warnedCold) { warnedCold = true; GameEvents.Message(Loc.Get("msg.cold"), MessageKind.WarnCold); lowWarnCooldown = 4f; }
            else if (Model.Hunger < low && !warnedHunger) { warnedHunger = true; GameEvents.Message(Loc.Get("msg.hungry"), MessageKind.WarnHunger); lowWarnCooldown = 4f; }
            else if (Model.Thirst < low && !warnedThirst) { warnedThirst = true; GameEvents.Message(Loc.Get("msg.thirsty"), MessageKind.WarnThirst); lowWarnCooldown = 4f; }
            else if (Model.Rest < low && !warnedTired && !Sleeping) { warnedTired = true; GameEvents.Message(Loc.Get("msg.tired"), MessageKind.Ambient); lowWarnCooldown = 4f; }
            if (Model.Rest > low + 15f) warnedTired = false;
            if (Model.Warmth > low + 15f) warnedCold = false;
            if (Model.Hunger > low + 15f) warnedHunger = false;
            if (Model.Thirst > low + 15f) warnedThirst = false;
        }

        public void TakeDamage(float amount, DamageType type, string attacker = null)
        {
            if (IsDead || amount <= 0f || GameSession.LocalSafe) return;
            Model.Damage(amount);
            if (Immortal && Model.Health < 1f) Model.Health = 1f;
            LastDamageType = type;
            LastAttacker = attacker;
            GameEvents.PlayerDamaged(amount, type);
            if (type == DamageType.Animal || type == DamageType.Fall) ctx.Look.Shake(Mathf.Clamp(amount / 40f, 0.08f, 0.35f));
            if (Model.IsDead) Die();
            else if (type == DamageType.Animal && Model.Wound(amount))
                GameEvents.Message(Loc.Get("msg.wounded"), MessageKind.WarnSick);
        }

        /// <summary>Chewing or pressing a healing plant. A body that heals fast gets more out of it.</summary>
        public void UseHerb(ItemDefinition herb)
        {
            bool wound = herb.treatsWounds && Model.IsWounded;
            bool infection = herb.curesInfection && Model.IsInfected;
            Model.Treat(herb.treatsWounds, herb.curesInfection);
            if (infection) GameEvents.Message(Loc.Get("msg.infectioncured"), MessageKind.Event);
            else if (wound) GameEvents.Message(Loc.Get("msg.woundtreated"), MessageKind.Event);
        }

        /// <summary>Standing in a lit fire burns: damage each second, with a warning line every few seconds.</summary>
        private void Burn(float dt)
        {
            TakeDamage(settings.fireBurnDamagePerSecond * dt, DamageType.Burn);
            burnMessageCooldown -= dt;
            if (burnMessageCooldown > 0f || IsDead) return;
            burnMessageCooldown = settings.fireMessageCooldown;
            GameEvents.Message(Loc.Get("msg.burn"), MessageKind.Denied);
        }

        /// <summary>Burning clothes keep burning after leaving the fire, until they burn out or the player gets into water.</summary>
        private void BurnOn(float dt)
        {
            if (ctx.Motor.WaterDepth > settings.douseDepth || InHotSpring())
            {
                onFireLeft = 0f;
                GameEvents.Message(Loc.Get("msg.doused"), MessageKind.Event);
                return;
            }
            onFireLeft -= dt;
            TakeDamage(settings.onFireDamagePerSecond * dt, DamageType.Burn);
            burnMessageCooldown -= dt;
            if (burnMessageCooldown > 0f || IsDead) return;
            burnMessageCooldown = settings.fireMessageCooldown;
            GameEvents.Message(Loc.Get("msg.onfire"), MessageKind.Denied);
        }

        // Hot springs are not part of the river water level the motor measures.
        private bool InHotSpring()
        {
            var w = LastEmber.World.WorldStreamer.Instance;
            if (w == null || w.Noise == null) return false;
            var feet = transform.position;
            return LastEmber.World.HotSprings.TryGet(w.Noise, w.Settings,
                       Mathf.FloorToInt(feet.x / w.Settings.chunkSize), Mathf.FloorToInt(feet.z / w.Settings.chunkSize), out var c)
                   && LastEmber.World.HotSprings.InWater(w.Settings, c, feet, settings.douseDepth);
        }

        private float onFireLeft;
        public bool IsOnFire => onFireLeft > 0f;
        public float OnFireSecondsLeft => onFireLeft;
        public float DefaultOnFireSeconds => settings.onFireSeconds;
        /// <summary>Debug: set the player's clothes alight for this many seconds (0 puts the fire out).</summary>
        public void SetOnFire(float seconds) => onFireLeft = Mathf.Max(0f, seconds);

        public void OnLanded(float landSpeed, float fallHeight, bool intoWater)
        {
            if (intoWater) return;
            float over = landSpeed - settings.safeFallSpeed;
            if (over > 0f) TakeDamage(over * settings.fallDamagePerSpeed, DamageType.Fall);
            if (fallHeight > brokenLegFallHeight && !IsDead) BreakLeg();
        }

        public void Eat(float hunger, float thirst, float poisonChance, float health = 0f)
        {
            Model.Eat(hunger, thirst, health);
            GameEvents.PlayerAte();
            if (poisonChance > 0f && Random.value < poisonChance)
            {
                Model.Poison();
                GameEvents.PlayerIll();
                GameEvents.Message(Loc.Get("msg.sick"), MessageKind.WarnSick);
            }
        }

        /// <summary>A deadly mushroom: hours of nothing, then a bad poisoning. You learn what it was when it starts.</summary>
        public void PoisonLater(ItemDefinition item)
        {
            Model.PoisonLater(item.poisonDelayHours, item.poisonStrength);
            pendingPoisonItem = item.id;
        }

        public void DrinkWater(WaterSource source)
        {
            Model.Drink(settings.riverWaterThirst);
            GameEvents.PlayerDrank();
            RiskWaterSickness(source);
        }

        /// <summary>Unboiled water, drunk by hand or from a cup.</summary>
        public void RiskWaterSickness(WaterSource source)
        {
            float perception = TryGetComponent<PlayerSkills>(out var skills) ? skills.Model.Perception01 : 0f;
            if (Random.value >= settings.WaterSicknessChance(source, GameSession.Human.healMultiplier, perception)) return;
            Model.Poison(source == WaterSource.Bog ? settings.bogSicknessStrength : 1f);
            GameEvents.PlayerIll();
            GameEvents.Message(Loc.Get("msg.sick"), MessageKind.WarnSick);
        }

        private void Die()
        {
            if (IsDead) return;
            IsCoveredWithHide = false;
            IsDead = true;
            GameEvents.PlayerDied();
        }

        public void Capture(PlayerSave s)
        {
            s.hunger = Model.Hunger; s.thirst = Model.Thirst; s.warmth = Model.Warmth;
            s.health = Model.Health; s.stamina = Model.Stamina; s.wetness = Model.Wetness;
            s.poisonHoursLeft = Model.PoisonHoursLeft;
            s.poisonDelayHoursLeft = Model.PoisonDelayHoursLeft;
            s.pendingPoisonStrength = Model.PendingPoisonStrength;
            s.pendingPoisonItem = pendingPoisonItem;
            s.brokenLegHoursLeft = brokenLegHoursLeft;
            s.brokenLegSplinted = splinted;
            s.isCoveredWithHide = IsCoveredWithHide;
            s.wornBody = wornBody; s.wornHead = wornHead; s.wornNeck = wornNeck;
            s.woundHoursLeft = Model.WoundHoursLeft;
            s.infectionHoursLeft = Model.InfectionHoursLeft;
            s.rest = Model.Rest;
            s.hasSleepSpot = HasSleepSpot;
            s.sleepSpot = RespawnPoint;
            s.sleepSpots = new List<Vector3>(sleepSpots);
        }

        public void Restore(PlayerSave s)
        {
            // above Max only when a debug command put it there; it is kept, as in the game
            float Level(float v) => Mathf.Clamp(v, 0f, VitalsModel.DebugLimit);
            Model.Hunger = Level(s.hunger); Model.Thirst = Level(s.thirst); Model.Warmth = Level(s.warmth);
            Model.Health = Mathf.Clamp(s.health, 1f, VitalsModel.DebugLimit); Model.Stamina = Mathf.Clamp(s.stamina, 0f, VitalsModel.Max);
            Model.Wetness = s.wetness; Model.PoisonHoursLeft = s.poisonHoursLeft;
            Model.PoisonDelayHoursLeft = s.poisonDelayHoursLeft; Model.PendingPoisonStrength = s.pendingPoisonStrength;
            pendingPoisonItem = s.pendingPoisonItem;
            brokenLegHoursLeft = s.brokenLegHoursLeft;
            splinted = s.brokenLegSplinted;
            IsCoveredWithHide = s.isCoveredWithHide && ctx.Bag.Inventory.Count("hide") > 0;
            wornBody = s.wornBody; wornHead = s.wornHead; wornNeck = s.wornNeck;
            ValidateClothes();
            Model.Rest = Level(s.rest);
            Model.WoundHoursLeft = s.woundHoursLeft;
            Model.InfectionHoursLeft = s.infectionHoursLeft;
            HasSleepSpot = s.hasSleepSpot;
            if (HasSleepSpot) RespawnPoint = s.sleepSpot;
            sleepSpots.Clear();
            if (s.sleepSpots != null && s.sleepSpots.Count > 0) sleepSpots.AddRange(s.sleepSpots);
            else if (HasSleepSpot) sleepSpots.Add(s.sleepSpot); // saves from before the bed list
            IsDead = false;
        }

        public void Respawn()
        {
            Model.ResetForRespawn();
            AirRemaining = settings.breathSeconds;
            drowningDamageTimer = 0f;
            IsHeadUnderwater = false;
            HealLeg();
            IsCoveredWithHide = false;
            IsDead = false;
            PickBed();
            ctx.Motor.Teleport(RespawnPoint);
            GameEvents.PlayerRespawned();
        }
    }
}

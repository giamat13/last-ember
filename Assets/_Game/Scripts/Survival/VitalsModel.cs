using System;
using UnityEngine;

namespace LastEmber.Survival
{
    /// <summary>
    /// Pure survival simulation (no MonoBehaviour) so it can be unit tested.
    /// All vitals are 0-100. Time inputs are in game hours except stamina (real seconds).
    /// </summary>
    [Serializable]
    public class VitalsModel
    {
        public const float Max = 100f;
        /// <summary>Highest a debug command may set a need to (far above Max).</summary>
        public const float DebugLimit = 100000f;

        public float Hunger = Max;   // 100 = full
        public float Thirst = Max;   // 100 = not thirsty
        public float Warmth = 70f;   // 100 = warm
        public float Health = Max;
        public float Stamina = Max;
        public float Rest = Max;     // 100 = rested, 0 = falling asleep on your feet
        public float Wetness;        // 0 = dry
        public float PoisonHoursLeft;
        public float PoisonDelayHoursLeft;   // a deadly mushroom was eaten: nothing happens yet
        public float PendingPoisonStrength;  // how bad it will be, times a normal food poisoning
        public float WoundHoursLeft;         // an open wound: game hours until it gets infected
        public float InfectionHoursLeft;     // fever until this runs out, or a healing herb

        [NonSerialized] public float StaminaRegenCooldown;

        /// <summary>Body type: scales how fast warmth is lost in the cold and how fast hunger drains. 1 = Homo sapiens.</summary>
        [NonSerialized] public float ColdLossScale = 1f;
        [NonSerialized] public float HungerScale = 1f;
        /// <summary>Body type: sprint stamina cost, stamina regrowth, damage taken (toughness) and resting heal speed. 1 = Homo sapiens.</summary>
        [NonSerialized] public float StaminaDrainScale = 1f;
        [NonSerialized] public float StaminaRegenScale = 1f;
        [NonSerialized] public float DamageTakenScale = 1f;
        [NonSerialized] public float HealScale = 1f;
        /// <summary>Body type: how fast rest runs out while awake. 1 = Homo sapiens' table value.</summary>
        [NonSerialized] public float RestDrainScale = 1f;

        public bool IsDead => Health <= 0f;
        public bool IsPoisoned => PoisonHoursLeft > 0f;
        public bool IsWounded => WoundHoursLeft > 0f;
        public bool IsInfected => InfectionHoursLeft > 0f;
        /// <summary>0 above the low-thirst threshold, rising smoothly to 1 when thirst is empty.</summary>
        public float DehydrationBlur01 => Mathf.InverseLerp(s.lowThreshold, 0f, Thirst);
        /// <summary>Tired eyes: 0 above the low threshold, up to tiredBlurMax at rest 0.</summary>
        public float TiredBlur01 => Mathf.InverseLerp(s.lowThreshold, 0f, Rest) * s.tiredBlurMax;
        public bool IsTired => Rest < s.lowThreshold;

        private readonly SurvivalSettings s;

        public enum SleepTrouble { None, Cold, Hunger, Thirst, Wet, Pain, Exposed }

        /// <summary>How deep you can sleep right now (0..1, before the bed), and what spoils it most.
        /// Body type moves it through warmth (cold-adapted bodies stay warmer); Perception makes you a lighter sleeper in the open.</summary>
        public float SleepComfort(bool byFire, bool sheltered, float perception01, out SleepTrouble worst)
        {
            float low = s.lowThreshold;
            var worstSoFar = SleepTrouble.None;
            float best = 1f, total = 1f;
            void Factor(float f, SleepTrouble t) { total *= f; if (f < best) { best = f; worstSoFar = t; } }
            Factor(Mathf.Lerp(s.coldSleepFactor, 1f, Mathf.InverseLerp(0f, low * 2f, Warmth)), SleepTrouble.Cold);
            Factor(Mathf.Lerp(s.needSleepFactor, 1f, Mathf.InverseLerp(0f, low, Hunger)), SleepTrouble.Hunger);
            Factor(Mathf.Lerp(s.needSleepFactor, 1f, Mathf.InverseLerp(0f, low, Thirst)), SleepTrouble.Thirst);
            Factor(Mathf.Lerp(1f, s.wetSleepFactor, Wetness / Max), SleepTrouble.Wet);
            Factor(Mathf.Lerp(s.painSleepFactor, 1f, Mathf.InverseLerp(0f, low * 2f, Health)), SleepTrouble.Pain);
            if (!byFire && !sheltered)
                Factor(s.exposedSleepFactor * (1f - (1f - s.exposedSleepFactor) * s.perceptionLightSleep * perception01), SleepTrouble.Exposed);
            worst = worstSoFar;
            return total;
        }

        public VitalsModel(SurvivalSettings settings) { s = settings; }

        public struct TickInput
        {
            public float GameHours;            // game hours elapsed
            public float EffectiveTemperatureC; // ambient + heat sources + insulation
            public bool HardWork;               // sprinting / chopping
            public bool InWater;
            public bool NearFire;
            public bool CoveredWithHide;
            public float Rain;                  // 0..1 falling on you (0 under a roof)
            public float RealSeconds;           // for wetness in water
            public bool InSun;                  // daytime under open sky
            public bool Sleeping;
            public bool Seated;                 // sitting rests you a little: rest drains slower
            public float SleepQuality;          // 0-1, how well rest comes back while asleep
        }

        public struct TickResult
        {
            public float StarvationDamage, DehydrationDamage, ColdDamage, PoisonDamage;
            public bool DelayedPoisonStarted;
            public bool InfectionStarted, InfectionPassed;
            public float Total => StarvationDamage + DehydrationDamage + ColdDamage + PoisonDamage;
        }

        /// <summary>Clothes keep the cold off (#110): they lift a below-comfort temperature by their insulation, never past comfort. A soaked piece keeps only part.</summary>
        public float WithClothing(float effectiveC, float insulationC)
        {
            if (insulationC <= 0f || effectiveC >= s.comfortTemperatureC) return effectiveC;
            float kept = insulationC * Mathf.Lerp(1f, s.wetInsulationShare, Wetness / Max);
            return Mathf.Min(effectiveC + kept, s.comfortTemperatureC);
        }

        public TickResult Tick(TickInput input)
        {
            var r = new TickResult();
            float h = Mathf.Max(0f, input.GameHours);
            if (IsDead) return r;

            // Hunger
            float needs = input.Sleeping ? s.sleepNeedsMultiplier : 1f;
            float hungerRate = needs * s.hungerDrainPerHour * HungerScale * (input.HardWork ? s.hungerHardWorkMultiplier : 1f);
            Hunger = Cap(Hunger - hungerRate * h, Hunger);

            // Thirst
            float thirstRate = needs * s.thirstDrainPerHour * (input.EffectiveTemperatureC >= s.hotTemperatureC ? s.thirstHotMultiplier : 1f);
            if (IsPoisoned) thirstRate += s.poisonThirstDrainPerHour;
            Thirst = Cap(Thirst - thirstRate * h, Thirst);

            // Rest
            Rest = input.Sleeping
                ? Cap(Rest + s.sleepRestPerHour * Mathf.Clamp01(input.SleepQuality) * h, Rest)
                : Cap(Rest - s.restDrainPerHour * RestDrainScale * (input.HardWork ? s.restHardWorkMultiplier : input.Seated ? s.seatedRestDrainFactor : 1f) * h, Rest);

            // Wetness
            if (input.InWater) Wetness = Mathf.Min(Max, Wetness + s.wetnessGainInWaterPerSecond * input.RealSeconds);
            else
            {
                // rain soaks you unless a hide covers you; only a fire dries you while it falls (#123)
                float rain = input.CoveredWithHide ? 0f : input.Rain;
                float dry = input.NearFire ? s.wetnessDryNearFirePerHour : rain > 0f ? 0f : input.InSun ? s.wetnessDryInSunPerHour : s.wetnessDryPerHour;
                Wetness = Mathf.Clamp(Wetness + (rain * s.wetnessGainInRainPerHour - dry) * h, 0f, Max);
            }

            // Warmth moves with the effective temperature.
            float delta = input.EffectiveTemperatureC - s.comfortTemperatureC;
            float change = delta >= 0f
                ? delta * s.warmthGainPerDegreeHour
                : delta * s.warmthLossPerDegreeHour * ColdLossScale * Mathf.Lerp(1f, s.wetColdMultiplier, Wetness / Max);
            change = Mathf.Clamp(change, -s.maxWarmthChangePerHour, s.maxWarmthChangePerHour);
            if (input.CoveredWithHide)
            {
                // a soaked hide keeps only part of its insulation (#111)
                float keep = Mathf.Lerp(1f, s.wetInsulationShare, Wetness / Max);
                change *= 1f - (1f - Mathf.Clamp01(s.hideCoverWarmthRateMultiplier)) * keep;
            }
            Warmth = Cap(Warmth + change * h, Warmth);
            TickWound(h, ref r);

            // Damage from empty vitals
            if (Hunger <= 0f) r.StarvationDamage = s.starvationDamagePerHour * h;
            if (Thirst <= 0f) r.DehydrationDamage = s.dehydrationDamagePerHour * h;
            if (Warmth <= 0f) r.ColdDamage = s.hypothermiaDamagePerHour * h;
            if (PoisonDelayHoursLeft > 0f)
            {
                PoisonDelayHoursLeft -= h;
                if (PoisonDelayHoursLeft <= 0f)
                {
                    PoisonDelayHoursLeft = 0f;
                    Poison(PendingPoisonStrength);
                    PendingPoisonStrength = 0f;
                    r.DelayedPoisonStarted = true;
                }
            }
            if (IsPoisoned)
            {
                float ph = Mathf.Min(h, PoisonHoursLeft);
                r.PoisonDamage = s.poisonHealthDamageTotal / Mathf.Max(0.01f, s.poisonDurationHours) * ph;
                PoisonHoursLeft = Mathf.Max(0f, PoisonHoursLeft - h);
            }
            Health = Cap(Health - r.Total * DamageTakenScale, Health);

            // Rest healing
            if (r.Total <= 0f && Hunger > s.restHealThreshold && Thirst > s.restHealThreshold &&
                Warmth > s.restHealThreshold && !IsPoisoned)
                Health = Cap(Health + s.restHealPerHour * HealScale * (input.Sleeping ? s.sleepHealMultiplier : 1f)
                    * (input.NearFire ? s.fireHealMultiplier : 1f) * (input.Seated ? s.seatedHealMultiplier : 1f) * h, Health);

            return r;
        }

        /// <summary>Stamina runs in real time. Returns true if the requested drain was available.</summary>
        public void TickStamina(float realSeconds, bool sprinting)
        {
            if (sprinting)
            {
                Stamina = Mathf.Max(0f, Stamina - s.sprintStaminaPerSecond * StaminaDrainScale * realSeconds);
                StaminaRegenCooldown = s.staminaRegenDelay;
                return;
            }
            if (StaminaRegenCooldown > 0f) { StaminaRegenCooldown -= realSeconds; return; }
            float regen = s.staminaRegenPerSecond * (Hunger < s.lowThreshold ? s.hungryRegenMultiplier : 1f);
            if (Health < s.lowThreshold) regen *= 0.6f;
            if (IsTired) regen *= s.tiredStaminaRegenMultiplier;
            regen *= StaminaRegenScale;
            Stamina = Mathf.Min(Max, Stamina + regen * realSeconds);
        }

        public bool TrySpendStamina(float amount)
        {
            if (Stamina < amount * 0.5f) return false;
            Stamina = Mathf.Max(0f, Stamina - amount);
            StaminaRegenCooldown = s.staminaRegenDelay;
            return true;
        }

        public bool CanSprint => Stamina > 1f && Health >= s.lowThreshold * 0.5f;

        public void Eat(float hunger, float thirst = 0f, float health = 0f)
        {
            Hunger = Cap(Hunger + hunger, Hunger);
            Thirst = Cap(Thirst + thirst, Thirst);
            if (health >= 0f && hunger > 0f) health += hunger * s.foodHealPerHunger * HealScale;
            Health = Cap(Health + health, Health);
        }

        public void Drink(float amount) => Thirst = Cap(Thirst + amount, Thirst);

        /// <summary>Food poisoning; a stronger one lasts longer (same harm per hour), never cut short by a weaker one.</summary>
        public void Poison(float strength = 1f) =>
            PoisonHoursLeft = Mathf.Max(PoisonHoursLeft, s.poisonDurationHours * Mathf.Max(0.01f, strength));

        /// <summary>A poisoning that starts after some hours (death cap). A second dose keeps the sooner start and the worse strength.</summary>
        public void PoisonLater(float hours, float strength)
        {
            PoisonDelayHoursLeft = PoisonDelayHoursLeft > 0f ? Mathf.Min(PoisonDelayHoursLeft, hours) : Mathf.Max(0.01f, hours);
            PendingPoisonStrength = Mathf.Max(PendingPoisonStrength, strength);
        }

        public void Damage(float amount) => Health = Cap(Health - amount * DamageTakenScale, Health);

        /// <summary>A hit hard enough leaves an open wound. A tougher body has longer before it turns bad.</summary>
        public bool Wound(float damage)
        {
            if (damage * DamageTakenScale < s.woundMinDamage || IsWounded || IsInfected) return false;
            WoundHoursLeft = s.woundInfectionDelayHours / Mathf.Max(0.1f, DamageTakenScale);
            return true;
        }

        /// <summary>A healing plant: cleans an open wound and, if strong enough, ends an infection.</summary>
        public void Treat(bool wound, bool infection)
        {
            if (wound) WoundHoursLeft = 0f;
            if (infection) InfectionHoursLeft = 0f;
        }

        private void TickWound(float h, ref TickResult r)
        {
            if (IsWounded)
            {
                WoundHoursLeft -= h;
                if (WoundHoursLeft > 0f) return;
                WoundHoursLeft = 0f;
                InfectionHoursLeft = s.infectionHours * DamageTakenScale;
                r.InfectionStarted = true;
            }
            else if (IsInfected)
            {
                // fever and chills: warmth swings up and down around where it would be
                Warmth = Cap(Warmth + s.feverWarmthPerHour * Mathf.Cos(InfectionHoursLeft * 2f * Mathf.PI / s.feverCycleHours) * h, Warmth);
                InfectionHoursLeft = Mathf.Max(0f, InfectionHoursLeft - h);
                if (!IsInfected) r.InfectionPassed = true;
            }
        }

        /// <summary>
        /// Keeps a value from 0 to Max, except that a value already above Max (set by a debug command) may stay there:
        /// it only goes down from it, never up past it.
        /// </summary>
        private static float Cap(float value, float before) => Mathf.Clamp(value, 0f, Mathf.Max(Max, before));

        public void ResetForRespawn()
        {
            Health = Hunger = Thirst = Warmth = Stamina = Rest = Max;
            Wetness = PoisonHoursLeft = PoisonDelayHoursLeft = PendingPoisonStrength = 0f;
            WoundHoursLeft = InfectionHoursLeft = 0f;
        }
    }
}

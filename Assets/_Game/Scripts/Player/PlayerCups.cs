using System.Collections;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using LastEmber.Survival;

namespace LastEmber.Player
{
    /// <summary>
    /// Cups in the bag (#28): drinks cool toward the air around you (frost freezes them, a fire thaws them), wet clay
    /// dries, unfired clay softens and falls apart. LMB drinks the held cup, RMB blows on it, a hot one warms the hands.
    /// </summary>
    public class PlayerCups : MonoBehaviour
    {
        /// <summary>0..1 steam over the eyes just after a hot drink (the HUD fogs the screen).</summary>
        public static float SteamFog { get; private set; }

        private PlayerContext ctx;
        private TeaSettings settings;
        private bool blowing;
        private float blowSound;

        public bool Blowing => blowing;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private TeaSettings Settings => settings != null ? settings : settings = ctx.Bag.Database != null ? ctx.Bag.Database.Tea : null;

        private double lastHour = double.NaN;

        private void Update()
        {
            SteamFog = Mathf.MoveTowards(SteamFog, 0f, Time.deltaTime * 0.5f);
            var s = Settings;
            if (s == null || ctx.Vitals.IsDead) return;
            // from the clock itself, so a time skip (sleep, the time command) also cools and dries the cups
            double nowHour = GameClock.TotalHours;
            float minutes = double.IsNaN(lastHour) ? 0f : (float)Mathf.Max(0f, (float)(nowHour - lastHour)) * 60f;
            lastHour = nowHour;
            var held = ctx.Equipment.HeldStack;
            bool canBlow = held != null && held.item.isCup && held.cup.filled && held.cup.ice01 < 1f && held.cup.heatC > s.warmAboveC;
            blowing = canBlow && !ctx.InputBlocked && ctx.Controls.Aim.IsPressed();
            if (blowing && (blowSound -= Time.deltaTime) <= 0f) { blowSound = 1.1f; PlayerAudio.Play(PlayerAudio.Sfx.Swing, 0.12f); }
            if (ctx.Equipment.HeldVisual != null && ctx.Equipment.HeldVisual.TryGetComponent<CupVisual>(out var look)) look.Blown = blowing;

            float air = ctx.Vitals.EffectiveTemperature;
            float wind = ctx.Vitals.Sheltered ? 0f : WindSystem.Strength;
            var inv = ctx.Bag.Inventory;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                var st = inv[i];
                if (st == null || st.item == null) continue;
                if (st.item.driesInto != null) { Dry(i, st, minutes, s); continue; }
                if (!st.item.isCup || !st.cup.filled) continue;
                TeaModel.Cool(st.cup, minutes, air, st.item.cupCoolMinutes, wind, blowing && st == held, s);
                if (st.item.cupSoftensMinutes > 0f && (st.cup.softMinutes += minutes) >= st.item.cupSoftensMinutes)
                {
                    // unfired clay drinks the water in and slumps: the cup is gone and the drink spills
                    inv.PutInSlot(i, null);
                    PlayerAudio.PlayNamed("pour", 0.5f);
                    GameEvents.Message(Loc.Get("msg.cup.slumped"), MessageKind.Denied);
                }
            }
            // a hot cup in the hand warms the fingers a little
            if (held != null && held.item.isCup && held.cup.filled && held.cup.heatC > s.holdWarmAboveC)
                ctx.Vitals.Model.Warmth = Mathf.Min(VitalsModel.Max, ctx.Vitals.Model.Warmth + s.holdWarmthPerHour * minutes / 60f);
        }

        private void Dry(int slot, ItemStack st, float minutes, TeaSettings s)
        {
            st.cup.dryMinutes += TeaModel.DryStep(minutes, ctx.Vitals.NearFire, ctx.Vitals.Sheltered ? 0f : Weather.Rain, s);
            if (st.cup.dryMinutes < st.item.dryMinutes) return;
            ctx.Bag.Inventory.PutInSlot(slot, new ItemStack(st.item.driesInto, 1, GameClock.TotalHours));
            GameEvents.Message(Loc.Get("msg.cup.dry"));
        }

        /// <summary>Fills the held empty cup (river/lake water, ice-cold water, or a warm spring).</summary>
        public bool Fill(float waterC)
        {
            var held = ctx.Equipment.HeldStack;
            if (held == null || !held.item.isCup || held.cup.filled) return false;
            held.cup.Empty();
            held.cup.filled = true;
            held.cup.heatC = waterC;
            PlayerAudio.PlayNamed("pour", 0.5f);
            GameEvents.Message(Loc.Get(held.item.cupSoftensMinutes > 0f ? "msg.cup.filled.unfired" : "msg.cup.filled"));
            GameEvents.InventoryChanged();
            return true;
        }

        /// <summary>LMB with a cup: drink it (a boiling one only burns the tongue).</summary>
        public void Drink(int slot)
        {
            var s = Settings;
            var st = ctx.Bag.Inventory[slot];
            if (s == null || st == null || !st.item.isCup) return;
            var c = st.cup;
            if (!c.filled) { GameEvents.Message(Loc.Get("msg.cup.empty"), MessageKind.Denied); return; }
            if (c.Frozen) { GameEvents.Message(Loc.Get("msg.tea.frozen"), MessageKind.Denied); return; }
            var hands = GetComponentInChildren<FirstPersonHands>();
            if (hands != null && hands.Drinking) return;
            var stage = TeaModel.Stage(c, s);
            bool burnt = stage == TeaStage.Boiling;
            hands?.PlayDrink(burnt);
            StartCoroutine(Swallow(st, burnt, stage));
        }

        private IEnumerator Swallow(ItemStack st, bool burnt, TeaStage stage)
        {
            yield return new WaitForSeconds(burnt ? 0.3f : 0.45f);
            var s = Settings;
            var c = st.cup;
            if (!c.filled || ctx.Vitals.IsDead) yield break;
            PlayerAudio.PlayNamed("sip", 0.55f);
            SteamFog = Mathf.Max(SteamFog, Mathf.InverseLerp(s.warmAboveC, s.boilingAboveC + 10f, c.heatC));
            if (burnt)
            {
                // a sip too hot: the tongue burns and the cup stays full (blow on it or wait)
                ctx.Vitals.TakeDamage(s.burnDamage, DamageType.Burn);
                ctx.Look.Shake(0.08f);
                GameEvents.Message(Loc.Get("msg.tea.burn"), MessageKind.Denied);
                yield break;
            }
            var ids = TeaModel.Parse(c.contents);
            float steeped = c.HasTea ? (float)(GameClock.TotalHours - c.brewedAtHour) * 60f : 0f;
            var e = TeaModel.Effect(ids, stage, steeped, s);
            var h = GameSession.Human;
            var m = ctx.Vitals.Model;
            // a body that keeps its heat gets less from the warmth; one that heals fast gets more from the herbs
            m.Warmth = Mathf.Min(VitalsModel.Max, m.Warmth + e.warmth * h.coldLossMultiplier);
            m.Eat(e.hunger, e.thirst, e.health * h.healMultiplier);
            m.Rest = Mathf.Clamp(m.Rest + e.rest, 0f, VitalsModel.Max);
            m.Stamina = Mathf.Clamp(m.Stamina + e.stamina, 0f, VitalsModel.Max);
            GameEvents.PlayerDrank();
            if (c.HasTea) GameEvents.TeaDrunk();
            bool wound = e.treatsWounds && m.IsWounded, infection = e.curesInfection && m.IsInfected;
            m.Treat(e.treatsWounds, e.curesInfection);
            bool settled = e.stomachHours > 0f && m.IsPoisoned;
            if (settled) m.PoisonHoursLeft = Mathf.Max(0f, m.PoisonHoursLeft - e.stomachHours);
            foreach (var p in e.poisons) Poison(p);
            if (!c.boiled && Random.value < ctx.Vitals.Settings.riverWaterSicknessChance)
            {
                m.Poison();
                GameEvents.Message(Loc.Get("msg.sick"), MessageKind.WarnSick);
            }
            foreach (var id in ids)
            {
                var ing = s.Find(id);
                if (ing != null && !string.IsNullOrEmpty(ing.item.unknownName)) ItemKnowledge.Learn(id);
                ItemKnowledge.Learn(TeaKnowledgeId(id));
            }
            string what = infection ? "msg.infectioncured" : wound ? "msg.tea.wound" : settled ? "msg.tea.stomach"
                : e.bitter ? "msg.tea.bitter" : !c.HasTea ? "msg.cup.water." + stage.ToString().ToLowerInvariant()
                : "msg.tea.drunk." + stage.ToString().ToLowerInvariant();
            GameEvents.Message(Loc.Get(what), infection || wound || settled ? MessageKind.Event : MessageKind.Ambient);
            c.Empty();
            GameEvents.InventoryChanged();
        }

        /// <summary>The herb's own poison: boiling does not clean it.</summary>
        private void Poison(ItemDefinition item)
        {
            if (item.poisonDelayHours > 0f) ctx.Vitals.PoisonLater(item);
            if (item.vision && TryGetComponent<PlayerVision>(out var vision)) vision.Begin();
            if (item.poisonChance > 0f && Random.value < item.poisonChance)
            {
                ctx.Vitals.Model.Poison();
                GameEvents.Message(Loc.Get("msg.sick"), MessageKind.WarnSick);
            }
            if (item.healthChange < 0f) ctx.Vitals.TakeDamage(-item.healthChange, DamageType.Poison);
        }

        /// <summary>Known once drunk in a tea: the brewing screen shows its effect instead of "?".</summary>
        public static string TeaKnowledgeId(string id) => "tea:" + id;
    }
}

using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Crafting
{
    public enum TeaStage { Boiling, Perfect, Warm, Cold, Frozen }

    /// <summary>What drinking a cup does, before body type and the player's state.</summary>
    public struct TeaEffect
    {
        public float warmth, thirst, hunger, health, rest, stamina, stomachHours;
        public bool treatsWounds, curesInfection, bitter, burns;
        public string blendKey;
        public List<ItemDefinition> poisons;
    }

    /// <summary>
    /// Tea and cup rules (#28), pure so they can be tested: cooling toward the air (Newton), freezing and thawing,
    /// drying clay, and what a brew does by its ingredients, how long it steeped and how hot it is.
    /// </summary>
    public static class TeaModel
    {
        public static List<string> Parse(string contents) =>
            string.IsNullOrEmpty(contents) ? new List<string>() : new List<string>(contents.Split(','));

        public static string Join(IEnumerable<string> ids) => string.Join(",", ids);

        public static TeaStage Stage(CupState c, TeaSettings s)
        {
            if (c.ice01 >= 1f) return TeaStage.Frozen;
            if (c.heatC > s.boilingAboveC) return TeaStage.Boiling;
            if (c.heatC > s.perfectAboveC) return TeaStage.Perfect;
            if (c.heatC > s.warmAboveC) return TeaStage.Warm;
            return TeaStage.Cold;
        }

        /// <summary>
        /// One step of game minutes in air of airC. coolMinutes: the cup's cooling time (bigger keeps heat longer).
        /// Wind and blowing make it cool faster. At 0°C it freezes (from the rim in) or thaws before its heat moves on.
        /// </summary>
        public static void Cool(CupState c, float minutes, float airC, float coolMinutes, float wind01, bool blowing, TeaSettings s)
        {
            if (!c.filled || minutes <= 0f) return;
            float tau = Mathf.Max(1f, coolMinutes) * Mathf.Lerp(1f, s.windCoolFactor, Mathf.Clamp01(wind01)) * (blowing ? s.blowCoolFactor : 1f);
            // ice melting or water freezing holds the cup at 0°C until it is done
            if (c.ice01 > 0f && c.ice01 < 1f || c.heatC <= 0f && airC < 0f && c.ice01 < 1f || c.ice01 >= 1f && airC > 0f && c.heatC >= 0f)
            {
                c.heatC = 0f;
                if (airC < 0f)
                {
                    c.ice01 = Mathf.Min(1f, c.ice01 + minutes * -airC / (15f * Mathf.Max(1f, s.freezeMinutesAtMinus15)));
                    return;
                }
                if (airC > 0f)
                {
                    c.ice01 = Mathf.Max(0f, c.ice01 - minutes * airC / (15f * Mathf.Max(1f, s.thawMinutesAt15)));
                    if (c.ice01 > 0f) return;
                }
                else return;
            }
            float t = airC + (c.heatC - airC) * Mathf.Exp(-minutes / tau);
            // liquid water stops at 0 and starts to freeze; solid ice warms only up to 0 and then melts
            if (c.ice01 <= 0f && airC < 0f && t < 0f) t = 0f;
            if (c.ice01 >= 1f && airC > 0f && t > 0f) t = 0f;
            c.heatC = t;
        }

        /// <summary>Game minutes of drying this step: faster by a fire, slower in rain.</summary>
        public static float DryStep(float minutes, bool nearFire, float rain01, TeaSettings s) =>
            minutes * (nearFire ? s.dryFireFactor : 1f) * Mathf.Lerp(1f, s.dryRainFactor, Mathf.Clamp01(rain01));

        /// <summary>Skilled hands crack fewer pots.</summary>
        public static float CrackChance(float baseChance, float hands01, TeaSettings s) =>
            Mathf.Clamp01(baseChance * (1f - s.handsCrackReduction * Mathf.Clamp01(hands01)));

        /// <summary>How much of the herbs is in the water after this many game minutes of steeping.</summary>
        public static float Steep(float steepedMinutes, TeaSettings s) =>
            Mathf.Lerp(s.steepFloor, 1f, s.steepMinutes <= 0f ? 1f : Mathf.Clamp01(steepedMinutes / s.steepMinutes));

        /// <summary>
        /// The effect of drinking it. Several of one ingredient make it stronger; different ones each count less.
        /// Unknown ids (an item removed from the game) are ignored.
        /// </summary>
        public static TeaEffect Effect(IList<string> ids, TeaStage stage, float steepedMinutes, TeaSettings s)
        {
            var e = new TeaEffect { poisons = new List<ItemDefinition>() };
            var parts = new List<TeaIngredient>();
            var kinds = new HashSet<string>();
            foreach (var id in ids) { var ing = s.Find(id); if (ing == null) continue; parts.Add(ing); kinds.Add(id); }
            float dose = kinds.Count == 0 ? 0f : s.doseByKinds[Mathf.Clamp(kinds.Count, 1, s.doseByKinds.Length) - 1];
            float steep = Steep(steepedMinutes, s) * dose;
            foreach (var p in parts)
            {
                e.warmth += p.warmth * steep; e.thirst += p.thirst * steep; e.hunger += p.hunger * steep;
                e.health += p.health * steep; e.rest += p.rest * steep; e.stamina += p.stamina * steep;
                e.stomachHours += p.stomachHours * steep;
                e.treatsWounds |= p.treatsWounds; e.curesInfection |= p.curesInfection;
                if (p.bitterAfterMinutes > 0f && steepedMinutes > p.bitterAfterMinutes) e.bitter = true;
                if (p.keepsPoison && p.item.Poisonous && !e.poisons.Contains(p.item)) e.poisons.Add(p.item);
            }
            foreach (var b in s.blends)
            {
                if (b.a == null || b.b == null || !kinds.Contains(b.a.id) || !kinds.Contains(b.b.id)) continue;
                float f = Steep(steepedMinutes, s);
                e.health += b.health * f; e.rest += b.rest * f; e.warmth += b.warmth * f;
                e.treatsWounds |= b.treatsWounds; e.curesInfection |= b.curesInfection;
                e.blendKey ??= b.nameKey;
            }
            e.thirst += s.waterThirst;
            if (e.bitter) e.thirst *= s.bitterThirstFactor;
            e.warmth += stage == TeaStage.Boiling || stage == TeaStage.Perfect ? s.hotWarmth : stage == TeaStage.Warm ? s.hotWarmth * s.warmFraction : 0f;
            e.burns = stage == TeaStage.Boiling;
            return e;
        }

        /// <summary>A line on how the cup is now (no numbers): empty, steaming, just right, frozen; or how dry wet clay is.</summary>
        public static string State(ItemStack stack)
        {
            if (stack == null || stack.item == null) return null;
            if (stack.item.driesInto != null && stack.item.dryMinutes > 0f)
                return Loc.Format("tea.state.drying", Mathf.RoundToInt(100f * Mathf.Clamp01(stack.cup.dryMinutes / stack.item.dryMinutes)));
            if (!stack.item.isCup) return null;
            var s = TeaSettings.Current;
            if (!stack.cup.filled || s == null) return Loc.Get("tea.state.empty");
            if (stack.cup.ice01 > 0f && stack.cup.ice01 < 1f) return Loc.Get("tea.state.icing");
            return Loc.Get("tea.state." + Stage(stack.cup, s).ToString().ToLowerInvariant());
        }

        /// <summary>Name in the bag: "Tea: Yarrow + Nettle", "Wound tea: ...", "Cup of water", "Frozen ...".</summary>
        public static string Name(ItemStack stack)
        {
            if (stack == null || stack.item == null) return "";
            var c = stack.cup;
            if (!stack.item.isCup || c == null || !c.filled) return ItemKnowledge.Name(stack.item);
            var s = TeaSettings.Current;
            string name;
            if (!c.HasTea || s == null) name = Loc.Get("tea.name.water");
            else
            {
                var names = new List<string>();
                var ids = Parse(c.contents);
                string blend = null;
                foreach (var id in ids)
                {
                    var ing = s.Find(id);
                    string n = ing != null ? ItemKnowledge.Name(ing.item) : id;
                    if (!names.Contains(n)) names.Add(n);
                }
                foreach (var b in s.blends)
                    if (b.a != null && b.b != null && ids.Contains(b.a.id) && ids.Contains(b.b.id)) { blend = b.nameKey; break; }
                name = Loc.Format(blend != null ? blend : "tea.name.tea", string.Join(" + ", names));
            }
            return c.Frozen ? Loc.Format("tea.name.frozen", name) : name;
        }
    }
}

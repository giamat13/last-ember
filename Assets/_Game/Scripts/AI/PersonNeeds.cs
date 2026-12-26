using LastEmber.Core;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>Hunger, healing and patience of a person over game time. No scene needed, so it is tested.</summary>
    public static class PersonNeeds
    {
        /// <summary>Works the needs out up to now. True when they have had enough and leave.</summary>
        public static bool Advance(PersonSave p, double now, bool cold, TribeSettings s)
        {
            float hours = Mathf.Max(0f, (float)(now - p.needsHour));
            p.needsHour = now;
            if (!p.joined || hours <= 0f) return false;
            Tick(p, hours, 0f, s);
            if (p.fed <= 0f || cold) p.miseryHours += hours;
            else p.miseryHours = Mathf.Max(0f, p.miseryHours - hours * 2f);
            return p.miseryHours >= Patience(p, s);
        }

        /// <summary>Hours of hunger or cold they stand before leaving: a close one holds on longer.</summary>
        public static float Patience(PersonSave p, TribeSettings s) => s.leaveAfterHours * (1f + p.trust / 100f * s.trustPatience);

        /// <summary>Time spent far from you: they feed and warm themselves, just well enough.</summary>
        public static void AdvanceAway(PersonSave p, double now, TribeSettings s)
        {
            float hours = Mathf.Max(0f, (float)(now - p.needsHour));
            p.needsHour = now;
            if (p.joined) Tick(p, hours, Mathf.Min(p.fed, s.ownForagingFed), s);
        }

        private static void Tick(PersonSave p, float hours, float leastFed, TribeSettings s)
        {
            var human = HumanTypes.Get(HumanTypes.Parse(p.species));
            p.fed = Mathf.Max(leastFed, p.fed - hours * s.hungerPerHour * human.hungerMultiplier);
            if (p.fed > 0f) p.health = Mathf.Min(s.maxHealth, p.health + hours * s.healPerHour * human.healMultiplier);
        }

        /// <summary>Air (C) below which this kind of person freezes.</summary>
        public static float FreezesBelow(PersonSave p, TribeSettings s, float clothesC = 0f) =>
            s.coldBelowC - clothesC - s.coldBodyC * (1f - HumanTypes.Get(HumanTypes.Parse(p.species)).coldLossMultiplier);

        public static float FedToJoin(float perception01, TribeSettings s) => s.fedToJoin - s.perceptionJoinBonus * Mathf.Clamp01(perception01);
    }
}

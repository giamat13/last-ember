using System;
using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>What two people of the tribe would swap: one needs something the other can spare, and gives back what suits them best.</summary>
    public static class Barter
    {
        public struct Trader
        {
            public Inventory Bag;
            public bool Hungry, Hurt;
            /// <summary>How good a bargain they get (0..1).</summary>
            public float Creativity01;
        }

        private const float LifeNeed = 3f; // food and healing are given for nothing in return

        public static bool Weapon(ItemDefinition i) => i.shoots == null && !i.IsArrow && i.extraSlots == 0 && i.toolType != ToolType.None && i.damage > 0f;
        public static bool Torch(ItemDefinition i) => i.burnMinutes > 0f && !i.smoulders;

        /// <summary>What <paramref name="a"/> gives and takes, or null when there is nothing worth swapping.</summary>
        public static PersonBrain.Deal Find(Trader a, Trader b, TribeSettings s, double now)
        {
            ItemDefinition wanted = null;
            float need = 0f;
            foreach (var x in Kinds(b.Bag, now))
            {
                float n = Need(a, x, now);
                if (n > need && Spare(b, x, now) > 0) { need = n; wanted = x; }
            }
            if (wanted == null) return null;
            var deal = new PersonBrain.Deal();
            int count = wanted.IsFood ? Mathf.Min(2, Spare(b, wanted, now)) : 1;
            deal.take.Add(new StackSave { item = wanted.id, count = count });

            ItemDefinition back = null;
            float best = 0f, price = s.Worth(wanted) * count * (1f - s.bargain * Mathf.Clamp01(a.Creativity01)), off = 0.6f;
            int backCount = 1;
            foreach (var y in Kinds(a.Bag, now))
            {
                int spare = y == wanted ? 0 : Spare(a, y, now);
                if (spare <= 0) continue;
                float n = Need(b, y, now);
                if (n > best) { best = n; back = y; backCount = y.IsFood ? Mathf.Min(2, spare) : 1; }
                if (best > 0f) continue;
                // nothing they need: something of about the same worth
                int many = Mathf.Clamp(Mathf.RoundToInt(price / Mathf.Max(0.1f, s.Worth(y))), 1, Mathf.Min(5, spare));
                float miss = Mathf.Abs(s.Worth(y) * many - price) / Mathf.Max(0.1f, price);
                if (miss < off) { off = miss; back = y; backCount = many; }
            }
            if (back != null) deal.give.Add(new StackSave { item = back.id, count = backCount });
            else if (need < LifeNeed) return null;
            return deal;
        }

        private static IEnumerable<ItemDefinition> Kinds(Inventory bag, double now)
        {
            var seen = new HashSet<ItemDefinition>();
            foreach (var s in bag.Slots) if (s != null && s.item != null && s.count > 0 && !s.IsSpoiled(now) && seen.Add(s.item)) yield return s.item;
        }

        private static float Need(Trader t, ItemDefinition i, double now)
        {
            if (t.Hurt && i.treatsWounds) return Any(t, x => x.treatsWounds, now) ? 0f : 4f;
            if (PersonBrain.Edible(i)) return t.Hungry && !Any(t, PersonBrain.Edible, now) ? LifeNeed : 0f;
            if (Weapon(i)) return i.damage > Most(t, x => Weapon(x) ? x.damage : 0f, now) * 1.2f ? 2f : 0f;
            if (i.clothingSlot == ClothingSlot.Head || i.clothingSlot == ClothingSlot.Body)
                return i.insulationC > Most(t, x => x.clothingSlot == i.clothingSlot ? x.insulationC : 0f, now) + 0.5f ? 2f : 0f;
            return Torch(i) && !Any(t, Torch, now) ? 1f : 0f;
        }

        /// <summary>How many they can do without: the one they use themselves stays.</summary>
        private static int Spare(Trader t, ItemDefinition i, double now)
        {
            if (i.extraSlots > 0) return 0; // what is in it would spill
            int count = 0;
            foreach (var s in t.Bag.Slots) if (s != null && s.item == i && !s.lit && !s.IsSpoiled(now)) count += s.count;
            if (PersonBrain.Edible(i)) return t.Hungry ? 0 : count - 1;
            bool uses = t.Hurt && i.treatsWounds || Torch(i)
                || Weapon(i) && i.damage >= Most(t, x => Weapon(x) ? x.damage : 0f, now)
                || i.toolType != ToolType.None && !Weapon(i) || i.shoots != null
                || i.clothingSlot != ClothingSlot.None && i.insulationC >= Most(t, x => x.clothingSlot == i.clothingSlot ? x.insulationC : 0f, now);
            // the only one of a tool is kept too, or they would just make another
            uses |= i.maxStack == 1 && i.clothingSlot == ClothingSlot.None
                && !Any(t, x => x != i && i.toolType != ToolType.None && x.toolType == i.toolType && x.damage >= i.damage, now);
            return uses ? count - 1 : count;
        }

        private static bool Any(Trader t, Predicate<ItemDefinition> fits, double now)
        {
            foreach (var i in Kinds(t.Bag, now)) if (fits(i)) return true;
            return false;
        }

        private static float Most(Trader t, Func<ItemDefinition, float> score, double now)
        {
            float most = 0f;
            foreach (var i in Kinds(t.Bag, now)) most = Mathf.Max(most, score(i));
            return most;
        }
    }
}

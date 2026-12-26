using System;
using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Crafting
{
    [Serializable]
    public class ItemStack
    {
        public ItemDefinition item;
        public int count;
        public int durabilityLeft;
        [Tooltip("Game hour the oldest item in the stack was collected (for spoiling).")]
        public double collectedAtHour;
        [Tooltip("Torch: game minutes it has burnt, and whether it is burning now.")]
        public float burnedMinutes;
        public bool lit;
        [Tooltip("Cup (#28): the water or tea in it, its heat and ice; a wet clay cup's drying.")]
        public CupState cup = new CupState();
        [Tooltip("Christmas figurine: the real year it was given (0 = none).")]
        public int year;

        public ItemStack(ItemDefinition item, int count, double now)
        {
            this.item = item; this.count = count; collectedAtHour = now;
            durabilityLeft = item != null ? item.durability : 0;
        }

        public float Weight => item != null ? item.weightKg * count : 0f;

        public bool IsSpoiled(double now) =>
            item != null && item.spoilDays > 0f && now - collectedAtHour > item.spoilDays * 24.0;
    }

    /// <summary>
    /// Slot inventory with a weight limit. Pure C# so it can be tested. Slots 0..HotbarSize-1 are the hotbar.
    /// </summary>
    public class Inventory
    {
        public const int HotbarSize = 6;

        private ItemStack[] slots;
        private readonly List<ItemStack> groups = new List<ItemStack>();
        private readonly List<ItemStack> spilled = new List<ItemStack>();
        public float MaxWeightKg { get; set; }
        public event Action Changed;

        /// <summary>Slots the bag has without a basket; slots past these are the basket's.</summary>
        public int BaseSlots { get; }
        public Inventory(int slotCount, float maxWeightKg)
        {
            BaseSlots = slotCount;
            slots = new ItemStack[slotCount];
            MaxWeightKg = maxWeightKg;
        }

        public int SlotCount => slots.Length;
        public ItemStack this[int i] => slots[i];
        public IReadOnlyList<ItemStack> Slots => slots;

        /// <summary>Weight against carrying: a basket and its slots count by its carryFactor.</summary>
        public float TotalWeight
        {
            get
            {
                float w = 0f;
                for (int i = 0; i < BaseSlots; i++)
                    if (slots[i] != null) w += slots[i].Weight * (IsContainer(slots[i]) ? slots[i].item.carryFactor : 1f);
                int at = BaseSlots;
                foreach (var g in groups)
                {
                    for (int k = 0; k < g.item.extraSlots; k++) if (slots[at + k] != null) w += slots[at + k].Weight * g.item.carryFactor;
                    at += g.item.extraSlots;
                }
                return w;
            }
        }

        /// <summary>Real weight of what is in the slots of the basket in a bag slot (0 when it is not a basket).</summary>
        public float ContentsWeight(int slotIndex)
        {
            if (!TryGetGroup(slotIndex, out int start, out int count)) return 0f;
            float w = 0f;
            for (int k = start; k < start + count; k++) if (slots[k] != null) w += slots[k].Weight;
            return w;
        }

        /// <summary>0 when light, 1 when at max weight (used to slow the player).</summary>
        public float Load01 => MaxWeightKg <= 0f ? 0f : Mathf.Clamp01(TotalWeight / MaxWeightKg);

        public int Count(ItemDefinition item)
        {
            int n = 0;
            foreach (var s in slots) if (s != null && s.item == item) n += s.count;
            return n;
        }

        public int Count(string itemId)
        {
            int n = 0;
            foreach (var s in slots) if (s != null && s.item != null && s.item.id == itemId) n += s.count;
            return n;
        }

        public bool Has(ItemDefinition item, int count = 1) => Count(item) >= count;

        /// <summary>Every skin in the bag, whatever animal it came from (hide, bear fur, pelts...).</summary>
        public int CountSkins()
        {
            int n = 0;
            foreach (var s in slots) if (s != null && s.item != null && s.item.isSkin) n += s.count;
            return n;
        }

        /// <summary>Removes count skins of any kind. Returns false if not enough.</summary>
        public bool RemoveSkins(int count)
        {
            if (CountSkins() < count) return false;
            int left = count;
            for (int i = slots.Length - 1; i >= 0 && left > 0; i--)
            {
                var s = slots[i];
                if (s == null || s.item == null || !s.item.isSkin) continue;
                int n = Mathf.Min(left, s.count);
                s.count -= n; left -= n;
                if (s.count <= 0) slots[i] = null;
            }
            Touch();
            return true;
        }

        /// <summary>How many of the item would fit (by slots and weight).</summary>
        public int SpaceFor(ItemDefinition item)
        {
            if (item == null) return 0;
            float freeWeight = MaxWeightKg - TotalWeight;
            // a store or basket has no weight limit (float.MaxValue), which does not fit in an int
            int byWeight = item.weightKg <= 0f || freeWeight / item.weightKg >= 1e9f ? int.MaxValue : Mathf.FloorToInt(freeWeight / item.weightKg + 0.0001f);
            int bySlots = 0;
            foreach (var s in slots)
            {
                if (s == null) bySlots += item.maxStack;
                else if (s.item == item) bySlots += Mathf.Max(0, item.maxStack - s.count);
            }
            return Mathf.Max(0, Mathf.Min(byWeight, bySlots));
        }

        /// <summary>Adds up to count items. Returns how many were added.</summary>
        public int Add(ItemDefinition item, int count, double now)
        {
            if (item == null || count <= 0) return 0;
            int toAdd = Mathf.Min(count, SpaceFor(item));
            int left = toAdd;
            // Fill existing stacks first (durable tools never stack).
            if (item.maxStack > 1)
            {
                for (int i = 0; i < slots.Length && left > 0; i++)
                {
                    var s = slots[i];
                    if (s == null || s.item != item || s.count >= item.maxStack) continue;
                    int n = Mathf.Min(left, item.maxStack - s.count);
                    s.count += n; left -= n;
                    // Merged stack takes the oldest time so spoiling is never hidden.
                    s.collectedAtHour = Math.Min(s.collectedAtHour, now);
                }
            }
            for (int i = 0; i < slots.Length && left > 0; i++)
            {
                if (slots[i] != null) continue;
                int n = Mathf.Min(left, item.maxStack);
                slots[i] = new ItemStack(item, n, now);
                left -= n;
            }
            int added = toAdd - left;
            if (added > 0) Touch();
            return added;
        }

        /// <summary>Adds a stack as it is: worn tools stay worn, a burning torch burns, food keeps its age. Returns how many went in.</summary>
        public int AddStack(ItemStack s)
        {
            if (s == null || s.item == null) return 0;
            if (s.item.maxStack > 1) return Add(s.item, s.count, s.collectedAtHour);
            int free = Array.IndexOf(slots, null);
            if (free < 0 || SpaceFor(s.item) < 1) return 0;
            PutInSlot(free, s);
            return s.count;
        }

        /// <summary>Removes count items (oldest stacks are not prioritised). Returns false if not enough.</summary>
        public bool Remove(ItemDefinition item, int count)
        {
            if (Count(item) < count) return false;
            int left = count;
            for (int i = slots.Length - 1; i >= 0 && left > 0; i--)
            {
                var s = slots[i];
                if (s == null || s.item != item) continue;
                int n = Mathf.Min(left, s.count);
                s.count -= n; left -= n;
                if (s.count <= 0) slots[i] = null;
            }
            Touch();
            return true;
        }

        public ItemStack TakeSlot(int index, int count)
        {
            var s = slots[index];
            if (s == null) return null;
            int n = Mathf.Clamp(count, 1, s.count);
            var taken = new ItemStack(s.item, n, s.collectedAtHour) { durabilityLeft = s.durabilityLeft, burnedMinutes = s.burnedMinutes, lit = s.lit, cup = s.cup.Clone(), year = s.year };
            s.count -= n;
            if (s.count <= 0) slots[index] = null;
            Touch();
            return taken;
        }

        /// <summary>Uses one durability point of the stack in a slot. Returns true if it broke.</summary>
        public bool WearSlot(int index)
        {
            var s = slots[index];
            if (s == null || s.item.durability <= 0) return false;
            s.durabilityLeft--;
            if (s.durabilityLeft > 0) { Changed?.Invoke(); return false; }
            s.count--;
            if (s.count <= 0) slots[index] = null; else s.durabilityLeft = s.item.durability;
            Touch();
            return true;
        }

        public void Swap(int a, int b)
        {
            (slots[a], slots[b]) = (slots[b], slots[a]);
            Touch();
        }

        public void PutInSlot(int index, ItemStack stack)
        {
            slots[index] = stack;
            Touch();
        }

        private static bool IsContainer(ItemStack s) => s != null && s.item != null && s.item.extraSlots > 0;

        /// <summary>The slots a basket in a bag slot adds. Baskets carried in basket slots add none.</summary>
        public bool TryGetGroup(int slotIndex, out int start, out int count)
        {
            start = BaseSlots; count = 0;
            if (slotIndex < 0 || slotIndex >= BaseSlots || !IsContainer(slots[slotIndex])) return false;
            foreach (var g in groups)
            {
                if (g == slots[slotIndex]) { count = g.item.extraSlots; return true; }
                start += g.item.extraSlots;
            }
            return false;
        }

        /// <summary>Stacks that fell out when a basket left the bag and found no free slot; the owner drops them.</summary>
        public List<ItemStack> TakeSpilled()
        {
            var s = new List<ItemStack>(spilled);
            spilled.Clear();
            return s;
        }

        private void Touch()
        {
            while (Relayout()) { }
            Changed?.Invoke();
        }

        /// <summary>
        /// Every basket in a bag slot adds its slots after the bag's, in the order of the baskets' slots, and keeps
        /// what is in them when baskets move. When a basket leaves, its things go to free bag slots or spill.
        /// Returns true when it changed (a spilled basket may then need slots of its own).
        /// </summary>
        private bool Relayout()
        {
            var want = new List<ItemStack>();
            for (int i = 0; i < BaseSlots; i++) if (IsContainer(slots[i])) want.Add(slots[i]);
            bool same = want.Count == groups.Count;
            for (int i = 0; same && i < want.Count; i++) same = want[i] == groups[i];
            if (same) return false;
            var oldStart = new Dictionary<ItemStack, int>();
            var loose = new List<ItemStack>();
            int at = BaseSlots;
            foreach (var g in groups)
            {
                oldStart[g] = at;
                if (!want.Contains(g))
                    for (int k = 0; k < g.item.extraSlots; k++) if (slots[at + k] != null) loose.Add(slots[at + k]);
                at += g.item.extraSlots;
            }
            var next = new List<ItemStack>(slots.Length);
            for (int i = 0; i < BaseSlots; i++) next.Add(slots[i]);
            foreach (var w in want)
                for (int k = 0; k < w.item.extraSlots; k++)
                    next.Add(oldStart.TryGetValue(w, out int s) ? slots[s + k] : null);
            foreach (var l in loose)
            {
                int free = next.IndexOf(null);
                if (free >= 0) next[free] = l; else spilled.Add(l);
            }
            slots = next.ToArray();
            groups.Clear();
            groups.AddRange(want);
            return true;
        }

        public void Clear()
        {
            for (int i = 0; i < slots.Length; i++) slots[i] = null;
            Touch();
        }
    }
}

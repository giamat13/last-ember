using System;
using System.Collections.Generic;
using UnityEngine;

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
        public float MaxWeightKg { get; set; }
        public event Action Changed;

        public Inventory(int slotCount, float maxWeightKg)
        {
            slots = new ItemStack[slotCount];
            MaxWeightKg = maxWeightKg;
        }

        public int SlotCount => slots.Length;
        public ItemStack this[int i] => slots[i];
        public IReadOnlyList<ItemStack> Slots => slots;

        public float TotalWeight
        {
            get { float w = 0f; foreach (var s in slots) if (s != null) w += s.Weight; return w; }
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

        /// <summary>How many of the item would fit (by slots and weight).</summary>
        public int SpaceFor(ItemDefinition item)
        {
            if (item == null) return 0;
            float freeWeight = MaxWeightKg - TotalWeight;
            int byWeight = item.weightKg <= 0f ? int.MaxValue : Mathf.FloorToInt(freeWeight / item.weightKg + 0.0001f);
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
            if (added > 0) Changed?.Invoke();
            return added;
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
            Changed?.Invoke();
            return true;
        }

        public ItemStack TakeSlot(int index, int count)
        {
            var s = slots[index];
            if (s == null) return null;
            int n = Mathf.Clamp(count, 1, s.count);
            var taken = new ItemStack(s.item, n, s.collectedAtHour) { durabilityLeft = s.durabilityLeft };
            s.count -= n;
            if (s.count <= 0) slots[index] = null;
            Changed?.Invoke();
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
            Changed?.Invoke();
            return true;
        }

        public void Swap(int a, int b)
        {
            (slots[a], slots[b]) = (slots[b], slots[a]);
            Changed?.Invoke();
        }

        public void PutInSlot(int index, ItemStack stack)
        {
            slots[index] = stack;
            Changed?.Invoke();
        }

        /// <summary>Changes the slot count. Stacks in removed slots move to free kept slots; what does not fit is returned.</summary>
        public List<ItemStack> Resize(int count)
        {
            var overflow = new List<ItemStack>();
            if (count == slots.Length) return overflow;
            for (int i = count; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                int free = Array.IndexOf(slots, null);
                if (free >= 0 && free < count) slots[free] = slots[i]; else overflow.Add(slots[i]);
            }
            Array.Resize(ref slots, count);
            Changed?.Invoke();
            return overflow;
        }

        public void Clear()
        {
            for (int i = 0; i < slots.Length; i++) slots[i] = null;
            Changed?.Invoke();
        }
    }
}

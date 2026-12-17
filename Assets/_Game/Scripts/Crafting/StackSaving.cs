using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Crafting
{
    /// <summary>Item stacks to and from a save file, where items are known by their id.</summary>
    public static class StackSaving
    {
        public static StackSave ToSave(this ItemStack s) => new StackSave
        {
            item = s.item.id, count = s.count, durabilityLeft = s.durabilityLeft, collectedAtHour = s.collectedAtHour,
            burnedMinutes = s.burnedMinutes, lit = s.lit, cup = s.cup.Clone(), year = s.year,
        };

        /// <summary>Null if the item no longer exists or the stack is empty.</summary>
        public static ItemStack ToStack(this StackSave s, ItemDatabase database)
        {
            var item = database != null ? database.Get(s.item) : null;
            if (item == null || s.count <= 0) return null;
            return new ItemStack(item, Mathf.Min(s.count, Mathf.Max(1, item.maxStack)), s.collectedAtHour)
            {
                durabilityLeft = Mathf.Clamp(s.durabilityLeft, 0, item.durability),
                burnedMinutes = Mathf.Max(0f, s.burnedMinutes),
                lit = s.lit && item.burnMinutes > 0f,
                cup = s.cup != null && (item.isCup || item.driesInto != null) ? s.cup.Clone() : new CupState(),
                year = Mathf.Max(0, s.year),
            };
        }
    }
}

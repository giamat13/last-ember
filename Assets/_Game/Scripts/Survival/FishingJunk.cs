using System;
using System.Collections.Generic;
using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Survival
{
    /// <summary>Something that fell in the water and can come up on a hook instead of a fish.</summary>
    [Serializable]
    public struct JunkCatch
    {
        public ItemDefinition item;
        [Tooltip("In the fishing list: how common it is. In a biome list: extra chance near that biome (2 = up to 3x as common).")]
        public float weight;
    }

    /// <summary>Picks what a hook brings up when it is not a fish. Plain C# for tests.</summary>
    public static class FishingJunk
    {
        /// <summary>
        /// Every item in <paramref name="all"/> can come up anywhere; each place's bonus list raises its items by
        /// share × bonus. Returns null when nothing can come up.
        /// </summary>
        public static ItemDefinition Pick(IReadOnlyList<JunkCatch> all, IReadOnlyList<JunkCatch[]> bonuses, IReadOnlyList<float> shares, float r01)
        {
            float total = 0f;
            foreach (var j in all) total += Weight(j, bonuses, shares);
            if (total <= 0f) return null;
            float t = r01 * total;
            ItemDefinition last = null;
            foreach (var j in all)
            {
                float w = Weight(j, bonuses, shares);
                if (w <= 0f) continue;
                last = j.item;
                t -= w;
                if (t < 0f) return j.item;
            }
            return last;
        }

        private static float Weight(JunkCatch j, IReadOnlyList<JunkCatch[]> bonuses, IReadOnlyList<float> shares)
        {
            if (j.item == null || j.weight <= 0f) return 0f;
            float m = 1f;
            for (int i = 0; i < bonuses.Count; i++)
                if (bonuses[i] != null)
                    foreach (var b in bonuses[i])
                        if (b.item == j.item) m += shares[i] * b.weight;
            return j.weight * m;
        }

        /// <summary>Food out of the water is never fresh: the game hour that makes it already spoiled.</summary>
        public static double CollectedAt(ItemDefinition item, double now) =>
            item != null && item.spoilDays > 0f ? now - item.spoilDays * 24.0 - 1.0 : now;
    }
}

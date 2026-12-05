using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Building
{
    /// <summary>Everything the player has built, with the recipe it came from (for saving).</summary>
    public static class PlacedStructures
    {
        public struct Entry
        {
            public GameObject Instance;
            public string RecipeId;
        }

        private static readonly List<Entry> entries = new List<Entry>();

        public static IReadOnlyList<Entry> All
        {
            get { entries.RemoveAll(e => e.Instance == null); return entries; }
        }

        public static void Register(GameObject go, string recipeId) =>
            entries.Add(new Entry { Instance = go, RecipeId = recipeId });

        /// <summary>Takes away what another player took apart: the same kind standing at that spot.</summary>
        public static void RemoveAt(string recipeId, Vector3 at, float tolerance = 0.5f)
        {
            foreach (var e in All)
                if (e.RecipeId == recipeId && (e.Instance.transform.position - at).sqrMagnitude < tolerance * tolerance)
                {
                    Object.Destroy(e.Instance);
                    entries.Remove(e);
                    return;
                }
        }

        public static void Clear()
        {
            foreach (var e in entries) if (e.Instance != null) Object.Destroy(e.Instance);
            entries.Clear();
        }
    }
}

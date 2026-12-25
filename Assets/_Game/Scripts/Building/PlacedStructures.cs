using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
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
            public string By; // who built it, as GameSession.MyKey says it
        }

        private static readonly List<Entry> entries = new List<Entry>();

        public static IReadOnlyList<Entry> All
        {
            get { entries.RemoveAll(e => e.Instance == null); return entries; }
        }

        public static void Register(GameObject go, string recipeId, string by = null) =>
            entries.Add(new Entry { Instance = go, RecipeId = recipeId, By = by ?? "" });

        /// <summary>May this player take apart what that one built? Who may use cheats may always.</summary>
        public static bool MayTakeApart(bool protectedWorld, string builtBy, string me, bool admin) =>
            !protectedWorld || admin || (builtBy ?? "") == (me ?? "");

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

        /// <summary>True while a change from another player (or a save) is put in: not sent out again.</summary>
        public static bool ApplyingRemote { get; set; }

        /// <summary>Another player changed what stands at this spot (fire, basket, rack): the same here.</summary>
        public static void ApplyState(StructureSave s, ItemDatabase database, float tolerance = 0.5f)
        {
            foreach (var e in All)
            {
                if ((e.Instance.transform.position - s.position).sqrMagnitude > tolerance * tolerance) continue;
                ApplyingRemote = true;
                try
                {
                    if (e.Instance.TryGetComponent<Campfire>(out var fire)) fire.Restore(s);
                    else if (e.Instance.TryGetComponent<Basket>(out var basket)) basket.SetFrom(s, database);
                    else if (e.Instance.TryGetComponent<SmokingRack>(out var rack)) rack.SetFrom(s, database);
                    else if (e.Instance.TryGetComponent<Trap>(out var trap)) trap.Restore(s);
                    else continue;
                }
                finally { ApplyingRemote = false; }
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

using System.Collections.Generic;

namespace LastEmber.Crafting
{
    /// <summary>
    /// Which unknown-looking things (mushrooms) the player has eaten and so knows by name and effect.
    /// One player per game; saved with the player, cleared for a new game.
    /// </summary>
    public static class ItemKnowledge
    {
        private static readonly HashSet<string> known = new HashSet<string>();

        public static IEnumerable<string> Known => known;

        /// <summary>Raised when something new is learned or the whole memory is replaced (load, new game).</summary>
        public static event System.Action Changed;

        public static bool IsKnown(ItemDefinition item) =>
            item == null || string.IsNullOrEmpty(item.unknownName) || known.Contains(item.id);

        /// <summary>The name to show: the real one once known, else what it looks like.</summary>
        public static string Name(ItemDefinition item) =>
            item == null ? "" : IsKnown(item) ? item.displayName : item.unknownName;

        /// <summary>Known, and known to hurt you: the eye now sees it as poison.</summary>
        public static bool KnownPoisonous(ItemDefinition item) =>
            item != null && !string.IsNullOrEmpty(item.unknownName) && known.Contains(item.id) && item.Poisonous;

        /// <summary>Returns true the first time.</summary>
        public static bool Learn(string id)
        {
            if (string.IsNullOrEmpty(id) || !known.Add(id)) return false;
            Changed?.Invoke();
            return true;
        }

        public static void Restore(IEnumerable<string> ids)
        {
            known.Clear();
            if (ids != null) foreach (var id in ids) if (!string.IsNullOrEmpty(id)) known.Add(id);
            Changed?.Invoke();
        }
    }
}

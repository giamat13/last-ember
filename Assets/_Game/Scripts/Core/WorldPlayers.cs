using System;
using System.Collections.Generic;

namespace LastEmber.Core
{
    /// <summary>Someone who has joined this world: remembered so they can be banned while away.</summary>
    [Serializable]
    public class KnownPlayer
    {
        public string id; // Unity player id: the same computer is the same player
        public string name; // last user name they used here
        public bool owner; // proven to be the world's owner: never kicked or banned
        public bool banned;
        public string banMessage;
    }

    public enum PlayerLookup { Found, Unknown, Ambiguous }

    public static class WorldPlayers
    {
        public static KnownPlayer Get(List<KnownPlayer> players, string id) => players.Find(p => p.id == id);

        public static KnownPlayer Remember(List<KnownPlayer> players, string id, string name)
        {
            var player = Get(players, id);
            if (player == null) players.Add(player = new KnownPlayer { id = id });
            player.name = name;
            return player;
        }

        /// <summary>By name, any case. Of several with one name, the only one passing <paramref name="prefer"/> wins.</summary>
        public static PlayerLookup Find(List<KnownPlayer> players, string name, out KnownPlayer found, Predicate<KnownPlayer> prefer = null)
        {
            var matches = players.FindAll(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
            if (matches.Count > 1 && prefer != null)
            {
                var preferred = matches.FindAll(prefer);
                if (preferred.Count == 1) matches = preferred;
            }
            found = matches.Count == 1 ? matches[0] : null;
            return matches.Count == 0 ? PlayerLookup.Unknown : matches.Count == 1 ? PlayerLookup.Found : PlayerLookup.Ambiguous;
        }

        /// <summary>False when this player may not be banned (the owner).</summary>
        public static bool Ban(KnownPlayer player, string message)
        {
            if (player.owner) return false;
            player.banned = true;
            player.banMessage = message ?? "";
            return true;
        }

        public static void Unban(KnownPlayer player)
        {
            player.banned = false;
            player.banMessage = "";
        }
    }
}

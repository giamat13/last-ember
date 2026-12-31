using System.Collections.Generic;

namespace LastEmber.Core
{
    /// <summary>One achievement painted on the wall of your cave (#77).</summary>
    public class Painting
    {
        public readonly string Id;
        public readonly int Art;      // index of the drawing (ProcTextures.CavePaintNames)
        public readonly bool Hinted;  // shown as faint charcoal before it is earned
        public readonly System.Predicate<PlayerStats> Earned;
        public Painting(string id, int art, bool hinted, System.Predicate<PlayerStats> earned)
        { Id = id; Art = art; Hinted = hinted; Earned = earned; }
    }

    public static class Paintings
    {
        /// <summary>In wall order.</summary>
        public static readonly Painting[] All =
        {
            new Painting("mammoth", 1, true, s => Killed(s, "mammoth", "white_mammoth")),
            new Painting("winter", 5, true, s => s.winterSurvived || s.longestDays > 4 * GameClock.DaysPerSeason),
            new Painting("wolf", 6, true, s => s.wolfTamed),
            new Painting("bear", 7, false, s => Killed(s, "bear", "old_bear")),
            new Painting("sabre", 8, false, s => Killed(s, "smilodon")),
            new Painting("tribe", 3, false, s => s.joined > 0),
        };

        /// <summary>The local player's numbers (set by the statistics recorder).</summary>
        public static PlayerStats Current;

        public static bool IsEarned(Painting p, PlayerStats s) => s != null && (s.painted.Contains(p.Id) || p.Earned(s));

        private static bool Killed(PlayerStats s, params string[] ids)
        {
            foreach (var id in ids) if (PlayerStats.Count(s.kills, id) > 0) return true;
            return false;
        }
    }
}

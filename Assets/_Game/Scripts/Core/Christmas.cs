using System;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>Real-world Christmas, by the computer's local date: the festive menus and the figurine gift.</summary>
    public static class Christmas
    {
        public const int Month = 12;
        /// <summary>Menus are festive from this day to the end of December.</summary>
        public const int SeasonFirstDay = 20, SeasonLastDay = 31;
        /// <summary>The gift comes on a game morning during Christmas Eve or Christmas Day.</summary>
        public const int GiftFirstDay = 24, GiftLastDay = 25;
        public const string FigurineId = "christmas_figurine";

        public enum Mode { Auto, On, Off }
        private const string ModeKey = "christmas.mode";

        /// <summary>Debug override, kept between runs (the menus are built at start).</summary>
        public static Mode Override
        {
            get => (Mode)PlayerPrefs.GetInt(ModeKey, 0);
            set { PlayerPrefs.SetInt(ModeKey, (int)value); PlayerPrefs.Save(); }
        }

        public static bool IsSeason(DateTime d) => d.Month == Month && d.Day >= SeasonFirstDay && d.Day <= SeasonLastDay;
        public static bool IsGiftTime(DateTime d) => d.Month == Month && d.Day >= GiftFirstDay && d.Day <= GiftLastDay;

        /// <summary>Each player gets one figurine a year: the first game morning while it is Christmas Eve or Day.</summary>
        public static bool ShouldGive(DateTime now, int lastGiftYear, Mode mode = Mode.Auto) =>
            mode != Mode.Off && lastGiftYear != now.Year && (mode == Mode.On || IsGiftTime(now));

        /// <summary>The year of the gift this player gets this morning (0 = none). Someone who missed a Christmas
        /// the world already gave gifts for (a guest who was away, or a save from when only the host got one) still gets that one.</summary>
        public static int GiftYear(DateTime now, int playerYear, int worldYear, Mode mode = Mode.Auto) =>
            ShouldGive(now, playerYear, mode) ? now.Year : mode != Mode.Off && worldYear > playerYear ? worldYear : 0;

        private const string DateKey = "christmas.date";

        /// <summary>Debug: a pretend date used instead of the computer's (the clock keeps running from it). Null = real date.</summary>
        public static DateTime? FakeDate
        {
            get => DateTime.TryParse(PlayerPrefs.GetString(DateKey, ""), System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var d) ? d : (DateTime?)null;
            set
            {
                PlayerPrefs.SetString(DateKey, value.HasValue ? value.Value.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "");
                PlayerPrefs.SetString(DateSetKey, DateTime.Now.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
            }
        }

        private const string DateSetKey = "christmas.date.set";

        /// <summary>Today's date: the real one, or the debug pretend date. A pretend date with a time keeps running
        /// from when it was set (so "23:59" turns into midnight a minute later); one without takes today's time of day.</summary>
        public static DateTime Today
        {
            get
            {
                if (!(FakeDate is DateTime f)) return DateTime.Now;
                if (f.TimeOfDay == TimeSpan.Zero) return f.Date + DateTime.Now.TimeOfDay;
                long.TryParse(PlayerPrefs.GetString(DateSetKey, "0"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long setAt);
                var since = setAt > 0 ? DateTime.Now - new DateTime(setAt) : TimeSpan.Zero;
                return since > TimeSpan.Zero ? f + since : f;
            }
        }

        /// <summary>Christmas Eve evening or Christmas Day: the night the world turns to winter (once a year).</summary>
        public static bool WinterNightNow => Override == Mode.On || (Override == Mode.Auto && IsEve(Today));

        private static float cacheUntil = -1f;
        private static bool seasonCached, eveCached;
        /// <summary>Now and EveNow read once every half minute (for code that asks every frame).</summary>
        public static bool SeasonCached { get { Refresh(); return seasonCached; } }
        public static bool EveCached { get { Refresh(); return eveCached; } }
        private static void Refresh()
        {
            if (Time.unscaledTime < cacheUntil && cacheUntil >= 0f) return;
            cacheUntil = Time.unscaledTime + 30f;
            seasonCached = Now;
            eveCached = EveNow;
        }
        /// <summary>After the debug command: read the date again at once.</summary>
        public static void ForgetCache() => cacheUntil = -1f;

        public static bool Now => Override == Mode.On || (Override == Mode.Auto && IsSeason(Today));

        /// <summary>Christmas Eve (from late afternoon) and Christmas Day: the menus at their most festive.</summary>
        public const int EveStartHour = 16;
        public static bool IsEve(DateTime d) => d.Month == Month && ((d.Day == GiftFirstDay && d.Hour >= EveStartHour) || d.Day == GiftLastDay);
        public static bool EveNow => Override == Mode.On ? true : Override == Mode.Auto && IsEve(Today);

        /// <summary>The "christmas" debug command, the same in a world and in the main menu.
        /// giveGift is null where there is no world. Returns the message to show; ok = false for a usage error.</summary>
        public static string RunCommand(string[] parts, Func<bool> giveGift, out bool ok)
        {
            ok = true;
            string arg = parts.Length > 1 ? parts[1].ToLowerInvariant() : "status";
            switch (arg)
            {
                case "on": Override = Mode.On; break;
                case "off": Override = Mode.Off; break;
                case "auto": Override = Mode.Auto; break;
                case "reset": Override = Mode.Auto; FakeDate = null; break;
                case "date":
                    DateTime d;
                    if (parts.Length == 3 && parts[2].ToLowerInvariant() == "real") { FakeDate = null; break; }
                    if (parts.Length < 3 || !DateTime.TryParseExact(string.Join(" ", parts, 2, parts.Length - 2), new[] { "yyyy-MM-dd", "yyyy-MM-dd HH:mm" },
                            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d))
                    { ok = false; return Loc.Get("debug.command.christmas.usage"); }
                    FakeDate = d;
                    break;
                case "gift":
                    if (giveGift == null) { ok = false; return Loc.Get("debug.command.christmas.noworld"); }
                    if (!giveGift()) { ok = false; return Loc.Get("debug.command.christmas.nogift"); }
                    return Loc.Get("debug.command.christmas.given");
                case "status": break;
                default: ok = false; return Loc.Get("debug.command.christmas.usage");
            }
            ForgetCache();
            return Loc.Format("debug.command.christmas.status", Today.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                FakeDate.HasValue ? Loc.Get("debug.command.christmas.fake") : "", Override,
                Loc.Get(EveNow ? "debug.command.christmas.eve" : Now ? "debug.command.christmas.yes" : "debug.command.christmas.no"));
        }
    }
}

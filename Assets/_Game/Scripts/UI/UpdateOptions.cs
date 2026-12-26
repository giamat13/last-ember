using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>What the player chose about updates, and the window in the settings where it is chosen.</summary>
    public static class UpdateOptions
    {
        private const string OnQuitKey = "le.update.onquit";
        private const string HoursKey = "le.update.hours";       // only between two hours of the day
        private const string FromKey = "le.update.from";
        private const string UntilKey = "le.update.until";
        private const string SpeedKey = "le.update.speed";
        private const string SoundKey = "le.update.sound";
        private const int DefaultFrom = 22, DefaultUntil = 7;
        private const float RowWidth = 600f, RowHeight = 52f;

        /// <summary>Most kilobytes a second; 0 = no limit.</summary>
        public static readonly int[] Speeds = { 1000, 2000, 5000, 10000 };

        public static bool InstallOnQuit { get => Get(OnQuitKey, 0) == 1; set => Set(OnQuitKey, value ? 1 : 0); }
        public static bool OnlyInHours { get => Get(HoursKey, 0) == 1; set => Set(HoursKey, value ? 1 : 0); }
        public static int From { get => Get(FromKey, DefaultFrom); set => Set(FromKey, value % 24); }
        public static int Until { get => Get(UntilKey, DefaultUntil); set => Set(UntilKey, value % 24); }
        public static int Speed { get => Get(SpeedKey, 0); set { Set(SpeedKey, value); UpdateDownload.Limit = value * 1000; } }
        public static bool Sound { get => Get(SoundKey, 1) == 1; set => Set(SoundKey, value ? 1 : 0); }

        public static bool MayDownloadNow => !OnlyInHours || InHours(DateTime.Now.Hour, From, Until);

        /// <summary>True from the first hour until the second one, also over midnight. Two equal hours are the whole day.</summary>
        public static bool InHours(int hour, int from, int until) =>
            from == until || (from < until ? hour >= from && hour < until : hour >= from || hour < until);

        public static string Clock(int hour) => hour.ToString("00") + ":00";

        private static int Get(string key, int usual) => PlayerPrefs.GetInt(key, usual);
        private static void Set(string key, int value) { PlayerPrefs.SetInt(key, value); PlayerPrefs.Save(); }

        /// <summary>The choices, as a column of the versions page.</summary>
        public static void Fill(RectTransform column, RectTransform root, Action close)
        {
            UIStyle.Heading(column, Loc.Get("update.options")).Size(RowWidth, 40f);
            string[] offOn = { Loc.Get("settings.off"), Loc.Get("settings.on") };
            if (!GameVersions.Pinned) // a version kept as it is does not update
            {
                GameObject much = null;
                UIStyle.Choice(Line(column, "update.speed"), "Limit", new[] { Loc.Get("update.speed.none"), Loc.Get("update.speed.limited") },
                    () => Speed == 0 ? 0 : 1, i => { Speed = i == 0 ? 0 : Speed == 0 ? Speeds[1] : Speed; much.SetActive(i == 1); }, 140f);
                var row = Line(column, "update.speed.upto");
                much = row.gameObject;
                UIStyle.Choice(row, "Speed", Array.ConvertAll(Speeds, v => (v / 1000).ToString()), () => Array.IndexOf(Speeds, Speed), i => Speed = Speeds[i], 68f);
                much.SetActive(Speed != 0);

                GameObject hours = null;
                UIStyle.Choice(Line(column, "update.night"), "Night", offOn, () => OnlyInHours ? 1 : 0, i => { OnlyInHours = i == 1; hours.SetActive(i == 1); }, 90f);
                var between = Line(column, "update.hours.between");
                hours = between.gameObject;
                Clicker(between, () => Clock(From), () => From++);
                Clicker(between, () => Clock(Until), () => Until++);
                hours.SetActive(OnlyInHours);

                UIStyle.Choice(Line(column, "update.when"), "When", new[] { Loc.Get("update.when.now"), Loc.Get("update.when.quit") },
                    () => InstallOnQuit ? 1 : 0, i => InstallOnQuit = i == 1, 140f);
                UIStyle.Choice(Line(column, "update.sound"), "Sound", offOn, () => Sound ? 1 : 0, i => Sound = i == 1, 90f);
            }
            UIStyle.Choice(Line(column, "version.worlds.own"), "Own", offOn, () => GameVersions.OwnWorlds ? 1 : 0, i => GameVersions.OwnWorlds = i == 1, 90f);
            if (GameVersions.Pinned) return;
            var buttons = UIStyle.Row(column, RowWidth, 60f);
            UIStyle.BarkButton(buttons, "CheckUpdates", Loc.Get("update.check"), () => { close(); AutoUpdate.CheckNow(root); }, 260f);
            UIStyle.Plain(buttons, "GoBack", Loc.Get("update.back.button"), () => { close(); AutoUpdate.GoBack(root); }, 220f);
            if (AutoUpdate.Portable)
                UIStyle.Plain(column, "Move", Loc.Get("update.move.yes"), () => { close(); AutoUpdate.OfferInstalled(root); }, 220f);
        }

        private static RectTransform Line(RectTransform column, string key)
        {
            var row = UIStyle.Row(column, RowWidth, RowHeight, 6f);
            var label = UIStyle.Words(row, Loc.Get(key), 18f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft);
            label.Size(270f, RowHeight);
            label.textWrappingMode = TextWrappingModes.Normal;
            return row;
        }

        private static void Clicker(Transform row, Func<string> text, Action next)
        {
            Button button = null;
            button = UIStyle.Plain(row, "Hour", text(), () => { next(); button.SetLabel(text()); }, 110f);
        }
    }
}

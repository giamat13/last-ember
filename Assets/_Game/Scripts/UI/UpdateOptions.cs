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
        private const float RowWidth = 820f, ButtonWidth = 260f;

        /// <summary>Most kilobytes a second; 0 = no limit.</summary>
        public static readonly int[] Speeds = { 0, 5000, 2000, 1000, 500 };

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

        public static void Open(RectTransform root)
        {
            var overlay = UIFactory.Rect("UpdateOptions", root).Stretch();
            var shade = UIFactory.Image("Shade", overlay, new Color(0f, 0f, 0f, 0.85f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            var frame = UIFactory.Panel("Frame", overlay, new Vector2(900f, 640f), Loc.Get("update.options"));
            void Close() => UnityEngine.Object.Destroy(overlay.gameObject);

            var list = UIFactory.Rect("List", frame);
            list.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(RowWidth, 420f));
            UIFactory.VerticalList(list, 14f, TextAnchor.UpperCenter);

            Cycle(list, "update.when", () => Loc.Get(InstallOnQuit ? "update.when.quit" : "update.when.now"), () => InstallOnQuit = !InstallOnQuit);

            GameObject hours = null;
            Cycle(list, "update.hours", () => Loc.Get(OnlyInHours ? "update.hours.only" : "update.hours.any"),
                () => { OnlyInHours = !OnlyInHours; hours.SetActive(OnlyInHours); });
            var row = UIFactory.Row(list, Loc.Get("update.hours.between"), RowWidth);
            hours = row.parent.gameObject;
            Clicker(row, () => Clock(From), () => From++, 126f);
            Clicker(row, () => Clock(Until), () => Until++, 126f);
            hours.SetActive(OnlyInHours);

            Cycle(list, "update.speed", () => Speed == 0 ? Loc.Get("update.speed.none") : Loc.Format("update.speed.max", (Speed / 1000f).ToString("0.#")),
                () => Speed = Speeds[(Array.IndexOf(Speeds, Speed) + 1) % Speeds.Length]);
            Cycle(list, "update.sound", () => Loc.Get(Sound ? "settings.on" : "settings.off"), () => Sound = !Sound);

            var back = UIFactory.Row(list, Loc.Get("update.back"), RowWidth);
            UIFactory.Button("GoBack", back, Loc.Get("update.back.button"), () => { Close(); AutoUpdate.GoBack(root); }, ButtonWidth, 40f, 20f);
            if (AutoUpdate.Portable)
            {
                var move = UIFactory.Row(list, Loc.Get("update.move"), RowWidth);
                UIFactory.Button("Move", move, Loc.Get("update.move.yes"), () => { Close(); AutoUpdate.OfferInstalled(root); }, ButtonWidth, 40f, 20f);
            }

            WhatsNew.Place(UIFactory.Button("Close", frame, Loc.Get("menu.back"), Close, 260f, 56f, 22f), 0.5f, 0f, 30f, 260f);
            NewsGallery.Create(frame, Array.Empty<NewsPicture>(), Close); // Esc
        }

        private static void Cycle(Transform list, string labelKey, Func<string> text, Action next) =>
            Clicker(UIFactory.Row(list, Loc.Get(labelKey), RowWidth), text, next, ButtonWidth);

        private static void Clicker(Transform row, Func<string> text, Action next, float width)
        {
            Button button = null;
            button = UIFactory.Button("Choice", row, text(), () => { next(); button.SetLabel(text()); }, width, 40f, 20f);
        }
    }
}

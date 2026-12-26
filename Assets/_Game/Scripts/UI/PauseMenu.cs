using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.UI
{
    /// <summary>Esc menu. The world stays visible; a dark shade comes in from the left and the menu sits on it:
    /// the game's name, how long you have lasted, and plain text choices that light up like an ember.</summary>
    public class PauseMenu : MonoBehaviour
    {
        private RectTransform main;
        private SettingsPanel settings;
        private TextMeshProUGUI status;
        private StatsPanel stats;
        private BackupsWindow backups;
        private TextMeshProUGUI fire, air, people, food, backedUp;
        private RawImage picture;

        /// <summary>Settings, statistics or backups is open over the menu.</summary>
        public bool SettingsOpen => (settings != null && settings.gameObject.activeSelf) || (stats != null && stats.gameObject.activeSelf) || backups;

        public static PauseMenu Create(Transform parent, System.Action resume, TutorialPanel tutorial)
        {
            var root = UIFactory.Rect("Pause", parent).Stretch();
            var p = root.gameObject.AddComponent<PauseMenu>();
            p.main = UIFactory.Rect("Main", root).Stretch();
            UIStyle.ShadeLeft(p.main);
            if (UIFactory.FestiveEve) UISnow.Add(root); // Christmas Eve: snow over the pause screen too
            var stage = UIStyle.Stage(p.main);
            UIStyle.Head(stage, Loc.Get("pause.title"));
            p.status = UIStyle.Words(stage, "", 19f, UIStyle.Dim);
            p.status.At(64f, 100f, 800f, 30f);

            var list = UIStyle.Stack(UIStyle.Box("Buttons", stage, 64f, 230f, 520f, 520f), 8f);
            UIStyle.MenuLine(list, "Continue", Loc.Get("menu.continue"), resume);
            UIStyle.MenuLine(list, "Statistics", Loc.Get("menu.statistics"), p.ShowStats);
            UIStyle.MenuLine(list, "Settings", Loc.Get("menu.settings"), p.ShowSettings);
            // someone else's world is theirs to back up
            bool mine = !SaveService.SavingDisabled && WorldLibrary.ActiveRecord != null;
            if (mine) UIStyle.MenuLine(list, "Backups", Loc.Get("backup.button"), p.ShowBackups);
            UIStyle.MenuLine(list, "Leave", Loc.Get("menu.leave"), () => GameManager.Instance?.QuitToMenu()); // saves first

            p.BuildNow(stage, mine);
            UIStyle.Words(stage, Loc.Get("menu.pause.hint"), 17f, UIStyle.Dim).At(64f, 840f, 800f, 30f);

            p.settings = SettingsPanel.Create(root, p.HideSettings);
            p.settings.AddGuideRow(tutorial, resume);
            p.stats = StatsPanel.Create(root, p.HideSettings);
            root.gameObject.SetActive(false);
            return p;
        }

        // The skin on the right: how the camp is doing this moment.
        private void BuildNow(RectTransform stage, bool mine)
        {
            var hide = UIStyle.Hide(stage, 980f, 130f, 580f, 730f);
            picture = UIStyle.Picture(hide, LoadingInfo.LoadPicture(GameClock.Season, GameClock.Hour), 452f, 170f);
            UIStyle.Heading(hide, Loc.Get("pause.now")).Size(452f, 36f);
            fire = NowLine(hide, "pause.fire");
            air = NowLine(hide, "pause.air");
            people = NowLine(hide, "pause.people");
            food = NowLine(hide, "pause.food");
            if (!mine) return;
            var row = UIStyle.Row(hide, 452f, 52f);
            TextMeshProUGUI done = null;
            UIStyle.Plain(row, "BackUpNow", Loc.Get("backup.now"),
                () => done.text = GameManager.Instance.Autosave(BackupKind.Manual) ? Loc.Get("backup.done") : "", 220f);
            done = UIStyle.Words(row, "", 18f, UIStyle.Moss, TextAlignmentOptions.MidlineLeft);
            done.Size(200f, 44f);
            backedUp = done;
        }

        private static TextMeshProUGUI NowLine(Transform hide, string key)
        {
            var row = UIStyle.Row(hide, 452f, 38f);
            UIStyle.Words(row, Loc.Get(key), 19f, UIStyle.Dim, TextAlignmentOptions.MidlineLeft).Size(200f, 38f);
            var value = UIStyle.Words(row, "", 19f, UIStyle.Ink, TextAlignmentOptions.MidlineRight);
            value.Size(240f, 38f);
            value.enableAutoSizing = true;
            value.fontSizeMax = 19f * UIStyle.K;
            value.fontSizeMin = 12f;
            return value;
        }

        // Read once as the menu opens: nothing here moves fast enough to watch.
        private void RefreshNow()
        {
            var me = PlayerContext.Local;
            if (fire == null || me == null) return;
            var at = me.transform.position;
            if (backedUp != null) backedUp.text = "";
            var raw = picture.texture = LoadingInfo.LoadPicture(GameClock.Season, GameClock.Hour);
            picture.enabled = raw != null;

            Campfire near = null;
            foreach (var f in FindObjectsByType<Campfire>(FindObjectsSortMode.None))
                if (near == null || (f.transform.position - at).sqrMagnitude < (near.transform.position - at).sqrMagnitude) near = f;
            fire.text = near == null ? Loc.Get("pause.fire.none")
                : near.IsLit && near.Eternal ? Loc.Get("pause.fire.eternal")
                : near.IsLit && near.FuelMinutes >= 60f ? Loc.Format("pause.fire.hours", Mathf.RoundToInt(near.FuelMinutes / 60f))
                : near.IsLit ? Loc.Get("pause.fire.soon")
                : Loc.Get(near.IsHot ? "pause.fire.embers" : "pause.fire.out");

            float c = TemperatureService.AmbientAt(at);
            air.text = $"{InventoryPanel.Feel(c)}, {Mathf.RoundToInt(c)}°";

            int camp = 0;
            foreach (var person in PersonBrain.All) if (person.Data.joined && !person.IsDead) camp++;
            people.text = Loc.Format("pause.people.count", camp);

            float meals = 0f;
            foreach (var basket in FindObjectsByType<Basket>(FindObjectsSortMode.None))
                for (int i = 0; i < basket.Contents.SlotCount; i++)
                {
                    var stack = basket.Contents[i];
                    if (stack != null && stack.item != null) meals += Mathf.Max(0f, stack.item.hungerRestore) * stack.count;
                }
            // shortcut: days for one person resting; take the body and the work into account if players count on it
            float perDay = me.Vitals.Settings.hungerDrainPerHour * 24f;
            food.text = Loc.Format("pause.food.days", (meals / perDay).ToString("0.#"));
        }

        private void Update() => RefreshStatus();

        private void RefreshStatus()
        {
            if (status == null) return;
            var gm = GameManager.Instance;
            int days = gm != null ? gm.DaysSurvived + 1 : GameClock.Day + 1;
            var world = WorldLibrary.ActiveRecord;
            status.text = (world != null ? world.name + "  ·  " : "") + Loc.Format("menu.pause.status", days, Loc.Get("season." + GameClock.Season.ToString().ToLowerInvariant()), TimeWord(GameClock.Hour));
        }

        private static string TimeWord(float h) =>
            Loc.Get(h < 5f ? "time.night" : h < 8f ? "time.dawn" : h < 12f ? "time.morning" : h < 17f ? "time.afternoon" : h < 20f ? "time.evening" : "time.night");

        public void ShowSettings()
        {
            main.gameObject.SetActive(false);
            settings.gameObject.SetActive(true);
        }

        private void ShowStats()
        {
            main.gameObject.SetActive(false);
            stats.gameObject.SetActive(true);
        }

        private void ShowBackups()
        {
            var world = WorldLibrary.ActiveRecord;
            backups = BackupsWindow.Open(transform, world,
                () => GameManager.Instance.Autosave(BackupKind.Manual) ? SaveResult.Ok : SaveResult.Failed,
                path =>
                {
                    MainMenuUI.PendingRestore = (world.id, path); // leaving saves, so where you are now is backed up too
                    GameManager.Instance.QuitToMenu();
                });
        }

        /// <summary>Back from settings, statistics or backups to the menu.</summary>
        public void HideSettings()
        {
            if (backups) Destroy(backups.gameObject);
            settings.gameObject.SetActive(false);
            stats.gameObject.SetActive(false);
            main.gameObject.SetActive(true);
        }

        private void OnEnable()
        {
            if (main != null) HideSettings();
            RefreshStatus();
            RefreshNow();
        }
    }
}

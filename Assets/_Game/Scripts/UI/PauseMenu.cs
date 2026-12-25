using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;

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

        /// <summary>Settings, statistics or backups is open over the menu.</summary>
        public bool SettingsOpen => (settings != null && settings.gameObject.activeSelf) || (stats != null && stats.gameObject.activeSelf) || backups;

        public static PauseMenu Create(Transform parent, System.Action resume, TutorialPanel tutorial)
        {
            var root = UIFactory.Rect("Pause", parent).Stretch();
            var dim = UIFactory.Image("Dim", root, new Color(0f, 0f, 0f, 0.35f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;
            var p = root.gameObject.AddComponent<PauseMenu>();
            if (UIFactory.FestiveEve) UISnow.Add(root); // Christmas Eve: snow over the pause screen too

            p.main = UIFactory.Rect("Main", root);
            p.main.Anchor(Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(900f, 0f));
            UIFactory.Image("Shade", p.main, Color.white, UIFactory.SideShade).rectTransform.Stretch();

            // Title block, upper left third
            var title = UIFactory.Text("Title", p.main, Loc.Get("game.title"), 76f, new Color(0.96f, 0.9f, 0.8f), TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            title.characterSpacing = 14f;
            title.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(120f, 210f), new Vector2(760f, 90f));
            var glow = UIFactory.Image("Ember", p.main, UIFactory.Ember, UIFactory.Divider);
            glow.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(110f, 200f), new Vector2(420f, 3f));
            p.status = UIFactory.Text("Status", p.main, "", 24f, UIFactory.InkDim, TextAlignmentOptions.Left);
            p.status.fontStyle = FontStyles.SmallCaps;
            p.status.characterSpacing = 4f;
            p.status.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(122f, 186f), new Vector2(700f, 34f));

            // Choices
            var list = UIFactory.Rect("Buttons", p.main);
            list.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(116f, 140f), new Vector2(480f, 570f));
            UIFactory.VerticalList(list, 6f, TextAnchor.UpperLeft);
            MenuItem(list, Loc.Get("menu.continue"), resume, true);
            MenuItem(list, Loc.Get("menu.statistics"), p.ShowStats, false);
            MenuItem(list, Loc.Get("menu.settings"), p.ShowSettings, false);
            // someone else's world is theirs to back up
            if (!SaveService.SavingDisabled && WorldLibrary.ActiveRecord != null) MenuItem(list, Loc.Get("backup.button"), p.ShowBackups, false);
            MenuItem(list, Loc.Get("menu.leave"), () => GameManager.Instance?.QuitToMenu(), false); // saves first

            var hint = UIFactory.Text("Hint", p.main, Loc.Get("menu.pause.hint"), 20f, new Color(1f, 1f, 1f, 0.4f), TextAlignmentOptions.Left);
            hint.rectTransform.Anchor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(122f, 34f), new Vector2(700f, 30f));

            p.settings = SettingsPanel.Create(root, p.HideSettings);
            p.settings.AddGuideRow(tutorial, resume);
            p.stats = StatsPanel.Create(root, p.HideSettings);
            root.gameObject.SetActive(false);
            return p;
        }

        /// <summary>A text-only choice: warm white, glows ember and slides right a little when the mouse is on it.</summary>
        private static void MenuItem(Transform parent, string label, System.Action onClick, bool first)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(MenuItemHover));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 56f;
            le.preferredWidth = 480f;
            ((RectTransform)go.transform).sizeDelta = new Vector2(480f, 56f);
            var img = go.GetComponent<Image>();
            img.color = Color.clear;
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var marker = UIFactory.Image("Marker", go.transform, UIFactory.Ember);
            marker.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 34f));
            marker.raycastTarget = false;
            var t = UIFactory.Text("Label", go.transform, label, first ? 44f : 38f, new Color(0.88f, 0.84f, 0.77f), TextAlignmentOptions.Left);
            t.fontStyle = FontStyles.SmallCaps;
            t.characterSpacing = 5f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.Stretch();
            t.rectTransform.offsetMin = new Vector2(0f, 0f);
            t.rectTransform.offsetMax = new Vector2(0f, 0f);
            t.raycastTarget = false;
            go.GetComponent<MenuItemHover>().Init(t, marker);
        }

        private void Update() => RefreshStatus();

        private void RefreshStatus()
        {
            if (status == null) return;
            var gm = GameManager.Instance;
            int days = gm != null ? gm.DaysSurvived + 1 : GameClock.Day + 1;
            status.text = Loc.Format("menu.pause.status", days, Loc.Get("season." + GameClock.Season.ToString().ToLowerInvariant()), TimeWord(GameClock.Hour));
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
        }
    }
}

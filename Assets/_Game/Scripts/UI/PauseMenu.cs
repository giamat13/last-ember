using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Esc menu. The world stays visible; a dark shade comes in from the left and the menu sits on it:
    /// the game's name, how long you have lasted, and plain text choices that light up like an ember.</summary>
    public class PauseMenu : MonoBehaviour
    {
        private RectTransform main;
        private SettingsPanel settings;
        private TextMeshProUGUI status;
        private TextMeshProUGUI note;

        public bool SettingsOpen => settings != null && settings.gameObject.activeSelf;

        private TutorialPanel tutorial;
        private GameObject guideStart, guideNext, guideEnd;

        public static PauseMenu Create(Transform parent, System.Action resume, TutorialPanel tutorial)
        {
            var root = UIFactory.Rect("Pause", parent).Stretch();
            var dim = UIFactory.Image("Dim", root, new Color(0f, 0f, 0f, 0.35f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;
            var p = root.gameObject.AddComponent<PauseMenu>();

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
            // the guide: start it when it is off; skip a step or end it while it runs (the only way on a gamepad)
            p.tutorial = tutorial;
            p.guideStart = MenuItem(list, Loc.Get("menu.tutorial.start"), () => { tutorial.Begin(); resume?.Invoke(); }, false);
            p.guideNext = MenuItem(list, Loc.Get("menu.tutorial.next"), () => { tutorial.SkipStep(); resume?.Invoke(); }, false);
            p.guideEnd = MenuItem(list, Loc.Get("menu.tutorial.end"), () => { tutorial.End(); resume?.Invoke(); }, false);
            MenuItem(list, Loc.Get("menu.save"), p.SaveNow, false);
            MenuItem(list, Loc.Get("menu.export"), p.ExportSave, false);
            MenuItem(list, Loc.Get("menu.look"), () =>
            {
                resume?.Invoke();
                var ctx = LastEmber.Player.PlayerContext.Local;
                if (ctx != null && ctx.TryGetComponent<LastEmber.Player.PlayerAppearance>(out var look))
                    look.OpenCreator(LastEmber.Player.PlayerAppearance.Current ?? new CharacterLook());
            }, false);
            MenuItem(list, Loc.Get("menu.settings"), p.ShowSettings, false);
            MenuItem(list, Loc.Get("menu.mainmenu"), () => GameManager.Instance?.QuitToMenu(), false);
            MenuItem(list, Loc.Get("menu.quit"), GameManager.QuitGame, false);

            var hint = UIFactory.Text("Hint", p.main, Loc.Get("menu.pause.hint"), 20f, new Color(1f, 1f, 1f, 0.4f), TextAlignmentOptions.Left);
            hint.rectTransform.Anchor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(122f, 34f), new Vector2(700f, 30f));

            p.note = UIFactory.Text("SaveNote", p.main, "", 24f, UIFactory.Ember, TextAlignmentOptions.Left);
            p.note.rectTransform.Anchor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(122f, 70f), new Vector2(700f, 34f));

            p.settings = SettingsPanel.Create(root, p.HideSettings);
            root.gameObject.SetActive(false);
            return p;
        }

        /// <summary>A text-only choice: warm white, glows ember and slides right a little when the mouse is on it.</summary>
        private static GameObject MenuItem(Transform parent, string label, System.Action onClick, bool first)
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
            return go;
        }

        private void Update()
        {
            RefreshStatus();
            bool on = tutorial != null && tutorial.Active, tips = tutorial != null && tutorial.TipsOn;
            if (guideStart.activeSelf == on) { guideStart.SetActive(!on); guideNext.SetActive(on); }
            if (guideEnd.activeSelf != (on || tips)) guideEnd.SetActive(on || tips);
        }

        private void RefreshStatus()
        {
            if (status == null) return;
            var gm = GameManager.Instance;
            int days = gm != null ? gm.DaysSurvived + 1 : GameClock.Day + 1;
            status.text = Loc.Format("menu.pause.status", days, Loc.Get("season." + GameClock.Season.ToString().ToLowerInvariant()), TimeWord(GameClock.Hour));
        }

        private static string TimeWord(float h) =>
            Loc.Get(h < 5f ? "time.night" : h < 8f ? "time.dawn" : h < 12f ? "time.morning" : h < 17f ? "time.afternoon" : h < 20f ? "time.evening" : "time.night");

        public void SaveNow()
        {
            if (TrySave()) note.text = Loc.Get("save.saved");
        }

        /// <summary>Saves, then copies the save to a file the player chooses.</summary>
        public void ExportSave()
        {
            if (!TrySave()) return;
            string name = $"last-ember-day{GameClock.Day + 1}.{SaveStore.Extension}";
            var path = FileDialog.Save(Loc.Get("save.dialog.export"), SaveStore.Extension, name);
            if (path == null) return;
            var result = SaveService.Store.Export(path);
            note.text = Loc.Get(result == SaveResult.Ok ? "save.exported" : "save.error." + result);
        }

        private bool TrySave()
        {
            var player = PlayerContext.Local;
            if (player == null || player.Vitals.IsDead) { note.text = Loc.Get("save.dead"); return false; }
            var result = SaveService.SaveGame();
            if (result != SaveResult.Ok) note.text = Loc.Get("save.error." + result);
            if (result == SaveResult.Ok) GameManager.Instance?.NoteSaved();
            return result == SaveResult.Ok;
        }

        public void ShowSettings()
        {
            main.gameObject.SetActive(false);
            settings.gameObject.SetActive(true);
        }

        public void HideSettings()
        {
            settings.gameObject.SetActive(false);
            main.gameObject.SetActive(true);
        }

        private void OnEnable()
        {
            if (main != null) HideSettings();
            if (note != null) note.text = "";
            RefreshStatus();
        }
    }
}

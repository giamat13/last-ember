using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>
    /// Settings screen used by both the main menu and the pause menu: the four graphics levels, manual
    /// overrides for the heavy options, auto resolution, FPS counter, mouse sensitivity, look inversion and sound volumes.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        private readonly List<Button> levelButtons = new List<Button>();
        private Slider renderScale, viewDistance, grass;
        private LearnEmberSettingsPanel learnSettings;
        private TextMeshProUGUI renderScaleValue, viewDistanceValue, grassValue, info;
        private Action onBack;

        private readonly List<(Button button, Func<bool> on)> choices = new List<(Button, Func<bool>)>();
        private readonly List<(RectTransform page, Button tab)> pages = new List<(RectTransform, Button)>();
        private RectTransform stage, gamePage, tabs;
        private const float PageWidth = 1000f, RowHeight = 54f;

        public static SettingsPanel Create(Transform parent, Action onBack)
        {
            var root = UIFactory.Rect("Settings", parent).Stretch();
            UIStyle.ShadeFull(root);
            var panel = root.gameObject.AddComponent<SettingsPanel>();
            panel.onBack = onBack;
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            stage = UIStyle.Stage(root);
            UIStyle.Head(stage, Loc.Get("menu.settings"));
            UIStyle.Plain(stage, "Back", Loc.Get("menu.back"), () => { PlayerPrefs.Save(); onBack?.Invoke(); }, 140f).At(1396f, 48f, 140f, 44f);
            tabs = UIStyle.Stack(UIStyle.Box("Tabs", stage, 64f, 150f, 340f, 600f), 8f);

            var graphics = Page("settings.graphics");
            var levels = Line(graphics, "settings.graphics");
            for (int i = 0; i < 4; i++)
            {
                int level = i;
                var b = UIStyle.Plain(levels, "Level" + i, Loc.Get("quality." + QualityManager.LevelNames[i]), () => SetLevel(level), 110f);
                levelButtons.Add(b);
                choices.Add((b, () => Q.Level == level));
            }
            var rs = Line(graphics, "settings.renderscale");
            renderScale = UIFactory.Slider("RenderScale", rs, 0.5f, 1f, 1f, v => { Q.RenderScaleOverride = v; Refresh(); }, 360f);
            renderScaleValue = ValueLabel(rs);
            OnOff(graphics, "settings.adaptive", "Adaptive", () => Q.Adaptive, on => Q.Adaptive = on);
            OnOff(graphics, "settings.shadows", "Shadows", () => Q.ShadowsOn, on => Q.ShadowsOverride = on ? 1 : 0);
            OnOff(graphics, "settings.water", "WaterDetail", () => Q.WaterDetailOn, on => Q.WaterDetailOverride = on ? 1 : 0);
            var vd = Line(graphics, "settings.viewdistance");
            viewDistance = UIFactory.Slider("ViewDistance", vd, 120f, 600f, 250f, v => { Q.ViewDistanceOverride = Mathf.Round(v / 10f) * 10f; Refresh(); }, 360f);
            viewDistanceValue = ValueLabel(vd);
            var gr = Line(graphics, "settings.grass");
            grass = UIFactory.Slider("Grass", gr, 0f, 1f, 0.5f, v => { Q.GrassOverride = v; Refresh(); }, 360f);
            grassValue = ValueLabel(gr);
            OnOff(graphics, "settings.advanced", "AdvancedShaders", () => Q.AdvancedOn, on => Q.AdvancedOn = on);
            OnOff(graphics, "settings.fps", "Fps", () => Q.ShowFps, on => Q.ShowFps = on);
            info = UIStyle.Words(graphics, "", 17f, UIStyle.Dim);
            info.Size(PageWidth, 30f);

            var controls = Page("settings.tab.controls");
            UIFactory.Slider("Sensitivity", Line(controls, "settings.sensitivity"), 0.2f, 3f, PlayerPrefs.GetFloat("le.sensitivity", 1f), v =>
            {
                PlayerLook.SensitivityScale = v;
                PlayerPrefs.SetFloat("le.sensitivity", v);
            }, 360f);
            OnOff(controls, "settings.invert", "Invert", () => PlayerLook.InvertY, on =>
            {
                PlayerLook.InvertY = on;
                PlayerPrefs.SetInt("le.invertY", on ? 1 : 0);
            });

            var sound = Page("settings.tab.sound");
            UIFactory.Slider("Volume", Line(sound, "settings.volume"), 0f, 1f, PlayerPrefs.GetFloat("le.volume", 0.9f), v =>
            {
                AudioListener.volume = v;
                PlayerPrefs.SetFloat("le.volume", v);
            }, 360f);
            UIFactory.Slider("Effects", Line(sound, "settings.effects"), 0f, 1f, SoundSettings.Effects, v => SoundSettings.SetEffects(v), 360f);
            UIFactory.Slider("Ambience", Line(sound, "settings.ambience"), 0f, 1f, SoundSettings.Ambience, v => SoundSettings.SetAmbience(v), 360f);
            UIFactory.Slider("Music", Line(sound, "settings.music"), 0f, 1f, SoundSettings.Music, v => SoundSettings.SetMusic(v), 360f);

            gamePage = Page("settings.tab.game");
            OnOff(gamePage, "settings.newmarks", "NewMarks", () => NewThings.Marked, on => NewThings.Marked = on);
            OnOff(gamePage, "settings.stats", "Stats", () => Analytics.Allowed, Analytics.Choose);
            OnOff(gamePage, "settings.replay", "Replay", () => ReplayRecorder.Enabled, on => ReplayRecorder.Enabled = on);

            var learn = Page("settings.learn.ember");
            UIStyle.BarkButton(Line(learn, "settings.learn.ember"), "LearnEmberSettings", Loc.Get("settings.configure"),
                () => { stage.gameObject.SetActive(false); learnSettings.Open(); }, 240f);
            learnSettings = LearnEmberSettingsPanel.Create(root, () => stage.gameObject.SetActive(true));

            Show(0);
        }

        /// <summary>A kind of settings: its line on the left and its column on the right.</summary>
        private RectTransform Page(string key)
        {
            var page = UIStyle.Stack(UIStyle.Box("Page " + key, stage, 440f, 150f, PageWidth, 700f), 4f);
            int index = pages.Count;
            var tab = UIStyle.MenuLine(tabs, key, Loc.Get(key), () => Show(index), 340f, 50f, 30f);
            pages.Add((page, tab));
            return page;
        }

        private void Show(int index)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].page.gameObject.SetActive(i == index);
                pages[i].tab.GetComponent<UICoal>().Keep(i == index);
            }
        }

        /// <summary>A setting: its name, then what changes it.</summary>
        private static RectTransform Line(RectTransform page, string key)
        {
            var row = UIStyle.Row(page, PageWidth, RowHeight, 8f);
            var label = UIStyle.Words(row, Loc.Get(key), 21f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft);
            label.Size(480f, RowHeight);
            return row;
        }

        private void OnOff(RectTransform page, string key, string name, Func<bool> get, Action<bool> set)
        {
            var row = Line(page, key);
            foreach (bool value in new[] { false, true })
            {
                bool v = value;
                var b = UIStyle.Plain(row, name + (v ? "On" : "Off"), Loc.Get(v ? "settings.on" : "settings.off"), () => { set(v); Refresh(); }, 110f);
                choices.Add((b, () => get() == v));
            }
        }

        private TutorialPanel guide;
        private Button guideStart, guideNext, guideEnd;

        /// <summary>In game only: start, skip or end the beginner guide (the way to do it on a gamepad).</summary>
        public void AddGuideRow(TutorialPanel tutorial, Action done)
        {
            guide = tutorial;
            var row = Line(gamePage, "settings.guide");
            guideStart = UIStyle.Plain(row, "GuideStart", Loc.Get("settings.guide.start"), () => { guide.Begin(); done?.Invoke(); }, 160f);
            guideNext = UIStyle.Plain(row, "GuideNext", Loc.Get("settings.guide.next"), () => { guide.SkipStep(); done?.Invoke(); }, 160f);
            guideEnd = UIStyle.Plain(row, "GuideEnd", Loc.Get("settings.guide.end"), () => { guide.End(); done?.Invoke(); }, 160f);
            row.SetAsFirstSibling();
        }

        /// <summary>Main menu only, where the game updates itself: the version, a check now, and when to install.</summary>
        public void AddUpdateRows(Action check, Action options, Action choose)
        {
            var page = Page("settings.tab.updates");
            var version = UIStyle.Row(page, PageWidth, RowHeight, 8f);
            UIStyle.Words(version, Loc.Format("update.version", Application.version), 21f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft).Size(480f, RowHeight);
            UIStyle.Plain(version, "ChooseVersion", Loc.Get("version.change"), choose, 240f);
            if (check != null) // not a version kept as it is
            {
                UIStyle.Plain(version, "CheckUpdates", Loc.Get("update.check"), check, 260f);
                UIStyle.Plain(Line(page, "update.options"), "UpdateOptions", Loc.Get("settings.configure"), options, 240f);
            }
            Show(0);
        }

        private static TextMeshProUGUI ValueLabel(Transform row)
        {
            var t = UIStyle.Words(row, "", 19f, UIStyle.Dim, TextAlignmentOptions.MidlineLeft);
            t.Size(90f, 40f);
            return t;
        }

        private static QualityManager Q => QualityManager.Instance;

        private void SetLevel(int level)
        {
            Q.SetLevel(level);
            Refresh();
        }

        private void OnEnable()
        {
            if (learnSettings != null && learnSettings.gameObject.activeSelf)
                learnSettings.ReturnToSettings();
            if (stage != null) stage.gameObject.SetActive(true);
            Refresh();
        }

        private void Update()
        {
            if (guide != null)
            {
                guideStart.gameObject.SetActive(!guide.Active);
                guideNext.gameObject.SetActive(guide.Active);
                guideEnd.gameObject.SetActive(guide.Active || guide.TipsOn);
            }
            if (Q != null && info != null && Time.frameCount % 30 == 0) UpdateInfo();
        }

        public void Refresh()
        {
            if (Q == null || renderScale == null) return;
            foreach (var (button, on) in choices)
            {
                bool chosen = on();
                button.targetGraphic.color = chosen ? UIStyle.Chosen : new Color(1f, 1f, 1f, 0.2f);
                var tint = button.colors;
                tint.normalColor = chosen ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                button.colors = tint;
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                label.color = chosen ? UIStyle.BarkInk : UIStyle.Ink;
            }
            float rsv = Q.RenderScaleOverride > 0f ? Q.RenderScaleOverride : Q.Profile.renderScale;
            renderScale.SetValueWithoutNotify(rsv);
            renderScaleValue.text = Mathf.RoundToInt(rsv * 100f) + "%";
            viewDistance.SetValueWithoutNotify(Q.ViewDistance);
            viewDistanceValue.text = Mathf.RoundToInt(Q.ViewDistance) + " m";
            grass.SetValueWithoutNotify(Q.GrassDensity);
            grassValue.text = Mathf.RoundToInt(Q.GrassDensity * 100f) + "%";
            UpdateInfo();
        }

        private void UpdateInfo()
        {
            info.text = $"{SystemInfo.graphicsDeviceName}  ·  {Q.AverageFps:0} FPS  ·  render {Mathf.RoundToInt(Q.EffectiveRenderScale * 100f)}%";
        }
    }
}

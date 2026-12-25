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
        private Button shadows, water, adaptive, fps, invert, advanced;
        private LearnEmberSettingsPanel learnSettings;
        private RectTransform listRoot;
        private TextMeshProUGUI renderScaleValue, viewDistanceValue, grassValue, info;
        private Action onBack;

        public static SettingsPanel Create(Transform parent, Action onBack)
        {
            var root = UIFactory.Rect("Settings", parent).Stretch();
            var bg = UIFactory.Image("Bg", root, new Color(0f, 0f, 0f, 0.6f));
            bg.rectTransform.Stretch();
            bg.raycastTarget = true;
            UIFactory.Panel("Frame", root, new Vector2(880f, 980f), null);
            var panel = root.gameObject.AddComponent<SettingsPanel>();
            panel.onBack = onBack;
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            var frame = root.Find("Frame").GetComponent<RectTransform>();
            UIFactory.Button("Close", frame, Loc.Get("ui.close"),
                () => { PlayerPrefs.Save(); onBack?.Invoke(); }, 116f, 36f, 16f)
                .GetComponent<RectTransform>().Anchor(
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-24f, -22f), new Vector2(116f, 36f));

            var viewport = UIFactory.Rect("ListViewport", root);
            viewport.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 900f));
            viewport.gameObject.AddComponent<RectMask2D>();

            var list = UIFactory.Rect("List", viewport);
            listRoot = list;
            list.anchorMin = new Vector2(0.5f, 1f);
            list.anchorMax = new Vector2(0.5f, 1f);
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            list.sizeDelta = new Vector2(800f, 900f);
            UIFactory.VerticalList(list, 10f, TextAnchor.UpperCenter);
            var contentSize = list.gameObject.AddComponent<ContentSizeFitter>();
            contentSize.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentSize.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
            scroll.verticalNormalizedPosition = 1f;

            var title = UIFactory.Text("Title", list, Loc.Get("menu.settings"), 40f, UIFactory.Ink);
            title.fontStyle = FontStyles.SmallCaps;
            title.characterSpacing = 6f;
            title.rectTransform.sizeDelta = new Vector2(760f, 64f);
            var line = UIFactory.Image("Divider", list, new Color(1f, 0.6f, 0.28f, 0.8f), UIFactory.Divider);
            line.rectTransform.sizeDelta = new Vector2(480f, 3f);

            var levels = UIFactory.Row(list, Loc.Get("settings.graphics"));
            for (int i = 0; i < 4; i++)
            {
                int level = i;
                var b = UIFactory.Button("Level" + i, levels, Loc.Get("quality." + QualityManager.LevelNames[i]), () => SetLevel(level), 98f, 40f, 20f);
                levelButtons.Add(b);
            }

            var rs = UIFactory.Row(list, Loc.Get("settings.renderscale"));
            renderScale = UIFactory.Slider("RenderScale", rs, 0.5f, 1f, 1f, v => { Q.RenderScaleOverride = v; Refresh(); }, 300f);
            renderScaleValue = ValueLabel(rs);

            var sh = UIFactory.Row(list, Loc.Get("settings.shadows"));
            shadows = UIFactory.Button("Shadows", sh, "", () => { Q.ShadowsOverride = Q.ShadowsOn ? 0 : 1; Refresh(); }, 140f, 40f, 22f);

            var wd = UIFactory.Row(list, Loc.Get("settings.water"));
            water = UIFactory.Button("WaterDetail", wd, "", () => { Q.WaterDetailOverride = Q.WaterDetailOn ? 0 : 1; Refresh(); }, 140f, 40f, 22f);

            var av = UIFactory.Row(list, Loc.Get("settings.advanced"));
            advanced = UIFactory.Button("AdvancedShaders", av, "", () => { Q.AdvancedOn = !Q.AdvancedOn; Refresh(); }, 140f, 40f, 22f);

            var vd = UIFactory.Row(list, Loc.Get("settings.viewdistance"));
            viewDistance = UIFactory.Slider("ViewDistance", vd, 120f, 600f, 250f, v => { Q.ViewDistanceOverride = Mathf.Round(v / 10f) * 10f; Refresh(); }, 300f);
            viewDistanceValue = ValueLabel(vd);

            var gr = UIFactory.Row(list, Loc.Get("settings.grass"));
            grass = UIFactory.Slider("Grass", gr, 0f, 1f, 0.5f, v => { Q.GrassOverride = v; Refresh(); }, 300f);
            grassValue = ValueLabel(gr);

            var ad = UIFactory.Row(list, Loc.Get("settings.adaptive"));
            adaptive = UIFactory.Button("Adaptive", ad, "", () => { Q.Adaptive = !Q.Adaptive; Refresh(); }, 140f, 40f, 22f);

            var fp = UIFactory.Row(list, Loc.Get("settings.fps"));
            fps = UIFactory.Button("Fps", fp, "", () => { Q.ShowFps = !Q.ShowFps; Refresh(); }, 140f, 40f, 22f);

            var se = UIFactory.Row(list, Loc.Get("settings.sensitivity"));
            UIFactory.Slider("Sensitivity", se, 0.2f, 3f, PlayerPrefs.GetFloat("le.sensitivity", 1f), v =>
            {
                PlayerLook.SensitivityScale = v;
                PlayerPrefs.SetFloat("le.sensitivity", v);
            }, 300f);

            var inv = UIFactory.Row(list, Loc.Get("settings.invert"));
            invert = UIFactory.Button("Invert", inv, "", () =>
            {
                PlayerLook.InvertY = !PlayerLook.InvertY;
                PlayerPrefs.SetInt("le.invertY", PlayerLook.InvertY ? 1 : 0);
                Refresh();
            }, 140f, 40f, 22f);

            OnOffRow(list, "settings.stats", "Stats", () => Analytics.Allowed, Analytics.Choose);
            OnOffRow(list, "settings.newmarks", "NewMarks", () => NewThings.Marked, on => NewThings.Marked = on);
            OnOffRow(list, "settings.replay", "Replay", () => ReplayRecorder.Enabled, on => ReplayRecorder.Enabled = on);

            var vo = UIFactory.Row(list, Loc.Get("settings.volume"));
            UIFactory.Slider("Volume", vo, 0f, 1f, PlayerPrefs.GetFloat("le.volume", 0.9f), v =>
            {
                AudioListener.volume = v;
                PlayerPrefs.SetFloat("le.volume", v);
            }, 300f);

            var fx = UIFactory.Row(list, Loc.Get("settings.effects"));
            UIFactory.Slider("Effects", fx, 0f, 1f, SoundSettings.Effects, v => SoundSettings.SetEffects(v), 300f);

            var amb = UIFactory.Row(list, Loc.Get("settings.ambience"));
            UIFactory.Slider("Ambience", amb, 0f, 1f, SoundSettings.Ambience, v => SoundSettings.SetAmbience(v), 300f);

            var mus = UIFactory.Row(list, Loc.Get("settings.music"));
            UIFactory.Slider("Music", mus, 0f, 1f, SoundSettings.Music, v => SoundSettings.SetMusic(v), 300f);

            var le = UIFactory.Row(list, Loc.Get("settings.learn.ember"));
            UIFactory.Button("LearnEmberSettings", le, Loc.Get("settings.configure"),
                () => { list.gameObject.SetActive(false); learnSettings.Open(); }, 190f, 40f, 18f);

            learnSettings = LearnEmberSettingsPanel.Create(root, () => list.gameObject.SetActive(true));

            info = UIFactory.Text("Info", list, "", 20f, UIFactory.InkDim);
            info.rectTransform.sizeDelta = new Vector2(760f, 60f);

            UIFactory.Button("Back", list, Loc.Get("menu.back"), () => { PlayerPrefs.Save(); onBack?.Invoke(); });
        }

        private TutorialPanel guide;
        private Button guideStart, guideNext, guideEnd;

        /// <summary>In game only: start, skip or end the beginner guide (the way to do it on a gamepad).</summary>
        public void AddGuideRow(TutorialPanel tutorial, Action done)
        {
            guide = tutorial;
            var row = UIFactory.Row(listRoot, Loc.Get("settings.guide"));
            guideStart = UIFactory.Button("GuideStart", row, Loc.Get("settings.guide.start"), () => { guide.Begin(); done?.Invoke(); }, 140f, 40f, 20f);
            guideNext = UIFactory.Button("GuideNext", row, Loc.Get("settings.guide.next"), () => { guide.SkipStep(); done?.Invoke(); }, 140f, 40f, 20f);
            guideEnd = UIFactory.Button("GuideEnd", row, Loc.Get("settings.guide.end"), () => { guide.End(); done?.Invoke(); }, 140f, 40f, 20f);
            row.parent.SetSiblingIndex(info.transform.GetSiblingIndex());
        }

        /// <summary>Main menu only, where the game updates itself: the version, a check now, and when to install.</summary>
        public void AddUpdateRows(Action check, Action options, Action choose)
        {
            var version = UIFactory.Row(listRoot, Loc.Format("update.version", Application.version));
            UIFactory.Button("ChooseVersion", version, Loc.Get("version.change"), choose, 200f, 40f, 20f);
            if (check == null) // a version kept as it is
            {
                version.parent.SetSiblingIndex(info.transform.GetSiblingIndex());
                return;
            }
            UIFactory.Button("CheckUpdates", version, Loc.Get("update.check"), check, 260f, 40f, 20f);
            var when = UIFactory.Row(listRoot, Loc.Get("update.options"));
            UIFactory.Button("UpdateOptions", when, Loc.Get("settings.configure"), options, 260f, 40f, 20f);
            version.parent.SetSiblingIndex(info.transform.GetSiblingIndex());
            when.parent.SetSiblingIndex(info.transform.GetSiblingIndex());
        }

        private static void OnOffRow(Transform list, string labelKey, string name, Func<bool> get, Action<bool> set)
        {
            var row = UIFactory.Row(list, Loc.Get(labelKey));
            Button button = null;
            button = UIFactory.Button(name, row, Loc.Get(get() ? "settings.on" : "settings.off"), () =>
            {
                set(!get());
                button.GetComponentInChildren<TextMeshProUGUI>().text = Loc.Get(get() ? "settings.on" : "settings.off");
            }, 140f, 40f, 22f);
        }

        private static TextMeshProUGUI ValueLabel(Transform row)
        {
            var t = UIFactory.Text("Value", row, "", 22f, UIFactory.InkDim, TextAlignmentOptions.MidlineLeft);
            t.rectTransform.sizeDelta = new Vector2(90f, 40f);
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
            if (listRoot != null) listRoot.gameObject.SetActive(true);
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
            for (int i = 0; i < levelButtons.Count; i++)
            {
                var img = levelButtons[i].targetGraphic as Image;
                if (img != null) img.color = i == Q.Level ? new Color(1f, 0.62f, 0.32f, 1f) : Color.white;
            }
            float rsv = Q.RenderScaleOverride > 0f ? Q.RenderScaleOverride : Q.Profile.renderScale;
            renderScale.SetValueWithoutNotify(rsv);
            renderScaleValue.text = Mathf.RoundToInt(rsv * 100f) + "%";
            viewDistance.SetValueWithoutNotify(Q.ViewDistance);
            viewDistanceValue.text = Mathf.RoundToInt(Q.ViewDistance) + " m";
            grass.SetValueWithoutNotify(Q.GrassDensity);
            grassValue.text = Mathf.RoundToInt(Q.GrassDensity * 100f) + "%";
            shadows.SetLabel(Loc.Get(Q.ShadowsOn ? "settings.on" : "settings.off"));
            water.SetLabel(Loc.Get(Q.WaterDetailOn ? "settings.on" : "settings.off"));
            advanced.SetLabel(Loc.Get(Q.AdvancedOn ? "settings.on" : "settings.off"));
            adaptive.SetLabel(Loc.Get(Q.Adaptive ? "settings.on" : "settings.off"));
            fps.SetLabel(Loc.Get(Q.ShowFps ? "settings.on" : "settings.off"));
            invert.SetLabel(Loc.Get(PlayerLook.InvertY ? "settings.on" : "settings.off"));
            UpdateInfo();
        }

        private void UpdateInfo()
        {
            info.text = $"{SystemInfo.graphicsDeviceName}  ·  {Q.AverageFps:0} FPS  ·  render {Mathf.RoundToInt(Q.EffectiveRenderScale * 100f)}%";
        }
    }
}

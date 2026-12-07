using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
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
        private Button shadows, adaptive, fps, invert;
        private TextMeshProUGUI renderScaleValue, viewDistanceValue, grassValue, info, depthDescription;
        private RectTransform settingsList, learnScreen;
        private Button learnEnabledButton, learnScreenEnableButton;
        private readonly Button[] topicButtons = new Button[6];
        private readonly Button[] depthButtons = new Button[3];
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
            var list = settingsList = UIFactory.Rect("List", root);
            list.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 900f));
            UIFactory.VerticalList(list, 6f, TextAnchor.UpperCenter);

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

            var learnRow = UIFactory.Row(list, Loc.Get("learn.title"));
            learnEnabledButton = UIFactory.Button("LearnEmberToggle", learnRow, "", ToggleLearnEmber, 150f, 40f, 18f);
            UIFactory.Button("LearnEmberTopics", learnRow, Loc.Get("learn.configure"), ShowLearnSettings, 150f, 40f, 17f);

            info = UIFactory.Text("Info", list, "", 20f, UIFactory.InkDim);
            info.rectTransform.sizeDelta = new Vector2(760f, 44f);

            UIFactory.Button("Back", list, Loc.Get("menu.back"), () => { PlayerPrefs.Save(); onBack?.Invoke(); });
            BuildLearnSettings(root);
        }


        private void BuildLearnSettings(RectTransform root)
        {
            learnScreen = UIFactory.Rect("LearnEmberSettingsScreen", root).Stretch();
            var backdrop = UIFactory.Image("OpaqueSettingsBackdrop", learnScreen, new Color(0.012f, 0.01f, 0.008f, 1f));
            backdrop.rectTransform.Stretch();
            backdrop.raycastTarget = true;

            var frame = UIFactory.Image("LearnSettingsFrame", learnScreen,
                new Color(0.055f, 0.047f, 0.038f, 1f), UIFactory.PanelFrame).rectTransform;
            frame.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 900f));

            var title = UIFactory.Text("LearnSettingsTitle", frame, Loc.Get("learn.settings.title"),
                36f, UIFactory.Ink, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            title.characterSpacing = 5f;
            title.rectTransform.Anchor(new Vector2(0.05f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(0f, 50f));

            var description = UIFactory.Text("LearnSettingsDescription", frame,
                Loc.Get("learn.settings.description"), 19f, UIFactory.InkDim, TextAlignmentOptions.Center);
            description.rectTransform.Anchor(new Vector2(0.08f, 1f), new Vector2(0.92f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -91f), new Vector2(0f, 52f));

            var enabledLabel = UIFactory.Text("LearnEnabledLabel", frame, Loc.Get("learn.title"),
                23f, UIFactory.Ink, TextAlignmentOptions.Left);
            enabledLabel.rectTransform.Anchor(new Vector2(0.12f, 1f), new Vector2(0.56f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, -165f), new Vector2(0f, 45f));
            learnScreenEnableButton = UIFactory.Button("LearnEnabledInConfig", frame, "", ToggleLearnEmber, 170f, 46f, 19f);
            learnScreenEnableButton.GetComponent<RectTransform>().Anchor(new Vector2(0.66f, 1f),
                new Vector2(0.66f, 1f), new Vector2(0f, 1f), new Vector2(0f, -163f), new Vector2(170f, 46f));

            var depthTitle = UIFactory.Text("LearningDepthTitle", frame, Loc.Get("learn.settings.depth"),
                22f, UIFactory.Ember, TextAlignmentOptions.Left);
            depthTitle.rectTransform.Anchor(new Vector2(0.12f, 1f), new Vector2(0.9f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, -232f), new Vector2(0f, 30f));

            string[] depthLabels = { Loc.Get("learn.depth.deep"), Loc.Get("learn.depth.balanced"), Loc.Get("learn.depth.game") };
            for (int i = 0; i < depthButtons.Length; i++)
            {
                int level = i;
                depthButtons[i] = UIFactory.Button("LearnDepth" + i, frame, depthLabels[i],
                    () => { LearnEmberSettings.Depth = (LearnDepth)level; RefreshLearningSettings(); },
                    235f, 50f, 17f);
                depthButtons[i].GetComponent<RectTransform>().Anchor(new Vector2(0.12f + i * 0.26f, 1f),
                    new Vector2(0.12f + i * 0.26f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, -272f), new Vector2(235f, 50f));
            }

            depthDescription = UIFactory.Text("LearningDepthDescription", frame, "", 17f, UIFactory.InkDim, TextAlignmentOptions.Left);
            depthDescription.rectTransform.Anchor(new Vector2(0.12f, 1f), new Vector2(0.9f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, -326f), new Vector2(0f, 34f));

            var topicsTitle = UIFactory.Text("LearningTopicsTitle", frame, Loc.Get("learn.settings.topics"),
                22f, UIFactory.Ember, TextAlignmentOptions.Left);
            topicsTitle.rectTransform.Anchor(new Vector2(0.12f, 1f), new Vector2(0.9f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, -370f), new Vector2(0f, 30f));

            for (int i = 0; i < topicButtons.Length; i++)
            {
                var topic = (LearnTopic)i;
                float y = -410f - i * 52f;
                var label = UIFactory.Text("TopicLabel" + i, frame, Loc.Get(LearnEmberSettings.TopicLocalizationKey(topic)),
                    21f, UIFactory.Ink, TextAlignmentOptions.Left);
                label.rectTransform.Anchor(new Vector2(0.12f, 1f), new Vector2(0.72f, 1f),
                    new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(0f, 38f));
                topicButtons[i] = UIFactory.Button("TopicToggle" + i, frame, "",
                    () => { LearnEmberSettings.SetTopicEnabled(topic, !LearnEmberSettings.TopicEnabled(topic)); RefreshLearningSettings(); },
                    150f, 40f, 18f);
                topicButtons[i].GetComponent<RectTransform>().Anchor(new Vector2(0.76f, 1f),
                    new Vector2(0.76f, 1f), new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(150f, 40f));
            }

            UIFactory.Button("BackFromLearnSettings", frame, Loc.Get("menu.back"), HideLearnSettings, 220f, 52f, 20f)
                .GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(220f, 52f));

            learnScreen.gameObject.SetActive(false);
            RefreshLearningSettings();
        }

        private void ToggleLearnEmber()
        {
            LearnEmberSettings.Enabled = !LearnEmberSettings.Enabled;
            RefreshLearningSettings();
        }

        private void ShowLearnSettings()
        {
            settingsList.gameObject.SetActive(false);
            learnScreen.gameObject.SetActive(true);
            RefreshLearningSettings();
        }

        private void HideLearnSettings()
        {
            learnScreen.gameObject.SetActive(false);
            settingsList.gameObject.SetActive(true);
        }

        private void RefreshLearningSettings()
        {
            if (learnEnabledButton != null)
                learnEnabledButton.SetLabel(Loc.Get(LearnEmberSettings.Enabled ? "learn.on" : "learn.off"));
            if (learnScreenEnableButton != null)
                learnScreenEnableButton.SetLabel(Loc.Get(LearnEmberSettings.Enabled ? "learn.on" : "learn.off"));

            for (int i = 0; i < topicButtons.Length; i++)
            {
                if (topicButtons[i] == null) continue;
                bool on = LearnEmberSettings.TopicEnabled((LearnTopic)i);
                topicButtons[i].SetLabel(Loc.Get(on ? "learn.on" : "learn.off"));
                var image = topicButtons[i].targetGraphic as Image;
                if (image != null) image.color = on ? new Color(1f, 0.68f, 0.39f) : Color.white;
            }

            for (int i = 0; i < depthButtons.Length; i++)
            {
                if (depthButtons[i] == null) continue;
                var image = depthButtons[i].targetGraphic as Image;
                if (image != null) image.color = (int)LearnEmberSettings.Depth == i
                    ? new Color(1f, 0.68f, 0.39f) : Color.white;
            }
            if (depthDescription != null)
            {
                string key = LearnEmberSettings.Depth == LearnDepth.DeepStudy ? "learn.depth.description.deep" :
                    LearnEmberSettings.Depth == LearnDepth.Balanced ? "learn.depth.description.balanced" :
                    "learn.depth.description.game";
                depthDescription.text = Loc.Get(key);
            }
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

        private void OnEnable() => Refresh();

        private void Update()
        {
            if (Q != null && info != null && Time.frameCount % 30 == 0) UpdateInfo();
        }

        public void Refresh()
        {
            RefreshLearningSettings();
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

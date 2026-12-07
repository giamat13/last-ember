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
        private TextMeshProUGUI renderScaleValue, viewDistanceValue, grassValue, info;
        private Action onBack;
        private Button learnEnabled, learnMode, learnOpen;
        private LearnEmberPanel learnPanel;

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
            panel.learnPanel = LearnEmberPanel.Create(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            var list = UIFactory.Rect("List", root);
            list.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 900f));
            UIFactory.VerticalList(list, 10f, TextAnchor.UpperCenter);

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

            var learn = UIFactory.Row(list, Loc.Get("settings.learnember"));
            learnEnabled = UIFactory.Button("LearnEnabled", learn, "", ToggleLearn, 112f, 40f, 18f);
            learnMode = UIFactory.Button("LearnMode", learn, "", CycleLearnMode, 150f, 40f, 16f);
            learnOpen = UIFactory.Button("LearnOpen", learn, Loc.Get("settings.learn.open"), OpenLearn, 120f, 40f, 16f);

            info = UIFactory.Text("Info", list, "", 20f, UIFactory.InkDim);
            info.rectTransform.sizeDelta = new Vector2(760f, 60f);

            UIFactory.Button("Back", list, Loc.Get("menu.back"), () => { PlayerPrefs.Save(); onBack?.Invoke(); });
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
            bool enabled = PlayerPrefs.GetInt("le.learn.enabled", 0) == 1;
            int mode = Mathf.Clamp(PlayerPrefs.GetInt("le.learn.mode", 0), 0, 2);
            if (learnEnabled != null) learnEnabled.SetLabel(Loc.Get(enabled ? "settings.on" : "settings.off"));
            if (learnMode != null) learnMode.SetLabel(Loc.Get("settings.learn.mode." + mode));
            if (learnOpen != null) learnOpen.interactable = enabled;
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

        public bool LearnOpen => learnPanel != null && learnPanel.Showing;

        public void CloseLearn() => learnPanel?.CloseFromOwner();

        private void ToggleLearn()
        {
            PlayerPrefs.SetInt("le.learn.enabled", PlayerPrefs.GetInt("le.learn.enabled", 0) == 1 ? 0 : 1);
            PlayerPrefs.Save();
            Refresh();
        }

        private void CycleLearnMode()
        {
            int mode = (PlayerPrefs.GetInt("le.learn.mode", 0) + 1) % 3;
            PlayerPrefs.SetInt("le.learn.mode", mode);
            PlayerPrefs.Save();
            Refresh();
        }

        private void OpenLearn()
        {
            if (PlayerPrefs.GetInt("le.learn.enabled", 0) != 1 || learnPanel == null) return;
            learnPanel.Open();
        }

        private void UpdateInfo()
        {
            info.text = $"{SystemInfo.graphicsDeviceName}  ·  {Q.AverageFps:0} FPS  ·  render {Mathf.RoundToInt(Q.EffectiveRenderScale * 100f)}%";
        }
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>Preferences for automatic learning: master switch, learning/game balance and topic selection.</summary>
    public class LearnEmberSettingsPanel : MonoBehaviour
    {
        private readonly List<Button> topicButtons = new List<Button>();
        private readonly List<string> topicIds = new List<string>();
        private LearnEmberPanel.Bank bank;
        private RectTransform topicContent;
        private TextMeshProUGUI enableLabel;
        private TextMeshProUGUI balanceLabel;
        private TextMeshProUGUI summary;
        private Button enableButton;
        private Button calculatorButton;
        private TextMeshProUGUI calculatorLabel;
        private Slider balance;
        private System.Action onBack;

        public static LearnEmberSettingsPanel Create(Transform parent, System.Action back)
        {
            var root = UIFactory.Rect("LearnEmberSettings", parent).Stretch();
            var page = root.gameObject.AddComponent<LearnEmberSettingsPanel>();
            page.onBack = back;
            page.Build(root);
            root.gameObject.SetActive(false);
            return page;
        }

        private void Build(RectTransform root)
        {
            var shade = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.72f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;

            var frame = UIFactory.Panel("Frame", root, new Vector2(900f, 900f), Loc.Get("learn.settings.title"));
            UIFactory.Button("Close", frame, Loc.Get("ui.close"), Back,
                116f, 36f, 16f).GetComponent<RectTransform>().Anchor(
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-24f, -22f), new Vector2(116f, 36f));

            var intro = UIFactory.Text("Intro", frame, Loc.Get("learn.settings.intro"),
                17f, UIFactory.InkDim, TextAlignmentOptions.Center);
            intro.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(-80f, 34f));

            var enableCaption = UIFactory.Text("EnabledCaption", frame,
                Loc.Get("learn.settings.enabled"), 21f, UIFactory.Ink, TextAlignmentOptions.Left);
            enableCaption.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(0f, 1f), new Vector2(54f, -126f), new Vector2(0f, 40f));
            enableButton = UIFactory.Button("Enabled", frame, "", ToggleEnabled, 170f, 42f, 20f);
            enableButton.GetComponent<RectTransform>().Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-54f, -126f), new Vector2(170f, 42f));
            enableLabel = enableButton.GetComponentInChildren<TextMeshProUGUI>();

            var ratioTitle = UIFactory.Text("BalanceTitle", frame, Loc.Get("learn.settings.balance"),
                21f, UIFactory.Ink, TextAlignmentOptions.Left);
            ratioTitle.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            ratioTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(54f, -180f), new Vector2(-108f, 30f));

            balance = UIFactory.Slider("Balance", frame, 0f, 1f, LearnEmberSettings.LearningRatio,
                SetBalance, 580f);
            balance.GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(580f, 34f));

            balanceLabel = UIFactory.Text("BalanceValue", frame, "", 18f, UIFactory.Ember, TextAlignmentOptions.Center);
            balanceLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -264f), new Vector2(-100f, 28f));

            var calculatorCaption = UIFactory.Text("CalculatorCaption", frame,
                Loc.Get("learn.settings.calculator"), 21f, UIFactory.Ink, TextAlignmentOptions.Left);
            calculatorCaption.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(0f, 1f), new Vector2(54f, -306f), new Vector2(0f, 38f));
            calculatorButton = UIFactory.Button("AllowCalculator", frame, "", ToggleCalculator,
                170f, 42f, 20f);
            calculatorButton.GetComponent<RectTransform>().Anchor(
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-54f, -302f), new Vector2(170f, 42f));
            calculatorLabel = calculatorButton.GetComponentInChildren<TextMeshProUGUI>();

            var topicTitle = UIFactory.Text("TopicTitle", frame, Loc.Get("learn.settings.topics"),
                21f, UIFactory.Ink, TextAlignmentOptions.Left);
            topicTitle.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            topicTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(54f, -366f), new Vector2(-108f, 32f));

            var viewport = UIFactory.Rect("TopicViewport", frame);
            viewport.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -410f), new Vector2(-108f, 340f));
            viewport.gameObject.AddComponent<RectMask2D>();

            topicContent = UIFactory.Rect("TopicContent", viewport);
            topicContent.anchorMin = new Vector2(0f, 1f);
            topicContent.anchorMax = new Vector2(1f, 1f);
            topicContent.pivot = new Vector2(0.5f, 1f);

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = topicContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
            scroll.verticalNormalizedPosition = 1f;

            summary = UIFactory.Text("TopicSummary", frame, "", 15f, UIFactory.InkDim, TextAlignmentOptions.Center);
            summary.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(-100f, 26f));

            UIFactory.Button("Back", frame, Loc.Get("menu.back"), Back,
                220f, 52f, 20f).GetComponent<RectTransform>().Anchor(
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(220f, 52f));

            LoadTopics();
            Refresh();
        }

        private void LoadTopics()
        {
            bank = LearnEmberPanel.LoadCatalog();
            if (bank == null || bank.topics == null)
            {
                summary.text = Loc.Get("learn.load.error");
                return;
            }

            foreach (Transform child in topicContent) Destroy(child.gameObject);
            topicButtons.Clear();
            topicIds.Clear();
            topicContent.sizeDelta = new Vector2(0f, Mathf.Max(390f, bank.topics.Length * 62f));

            for (int i = 0; i < bank.topics.Length; i++)
            {
                var topic = bank.topics[i];
                if (topic == null || string.IsNullOrWhiteSpace(topic.id)) continue;
                string id = topic.id;
                var button = UIFactory.Button("Topic_" + id, topicContent, "",
                    () => ToggleTopic(id), 680f, 52f, 18f);
                button.GetComponent<RectTransform>().Anchor(
                    new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, 1f), new Vector2(0f, -i * 62f), new Vector2(680f, 52f));
                topicButtons.Add(button);
                topicIds.Add(id);
            }
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Refresh();
        }

        private void Refresh()
        {
            if (enableLabel == null) return;
            if (bank == null || bank.topics == null)
            {
                summary.text = Loc.Get("learn.load.error");
                return;
            }
            bool enabled = LearnEmberSettings.Enabled;
            enableLabel.text = Loc.Get(enabled ? "settings.on" : "settings.off");
            enableButton.interactable = true;
            var graphic = enableButton.targetGraphic as Image;
            if (graphic != null) graphic.color = enabled ? UIFactory.Ember : Color.white;

            float ratio = LearnEmberSettings.LearningRatio;
            balance.SetValueWithoutNotify(ratio);
            balanceLabel.text = Mathf.RoundToInt(ratio * 100f) + "% " +
                Loc.Get("learn.settings.learning") + "  ·  " +
                Mathf.RoundToInt((1f - ratio) * 100f) + "% " + Loc.Get("learn.settings.game");

            bool calculatorEnabled = LearnEmberSettings.ALLOW_CALC;
            calculatorLabel.text = Loc.Get(calculatorEnabled ? "settings.on" : "settings.off");
            var calculatorGraphic = calculatorButton.targetGraphic as Image;
            if (calculatorGraphic != null)
                calculatorGraphic.color = calculatorEnabled ? UIFactory.Ember : Color.white;

            for (int i = 0; i < topicButtons.Count; i++)
            {
                string id = topicIds[i];
                var topic = FindTopic(id);
                if (topic == null) continue;
                bool selected = LearnEmberSettings.TopicEnabled(id);
                topicButtons[i].SetLabel((string.IsNullOrWhiteSpace(topic.symbol) ? "•" : topic.symbol) +
                    "   " + topic.title + "   ·   " + Loc.Get(selected ? "settings.on" : "settings.off"));
                var image = topicButtons[i].targetGraphic as Image;
                if (image != null) image.color = selected ? new Color(1f, 0.72f, 0.42f, 1f) : Color.white;
            }

            int selectedCount = 0;
            foreach (var topic in bank.topics)
                if (topic != null && LearnEmberSettings.TopicEnabled(topic.id)) selectedCount++;
            summary.text = Loc.Format("learn.settings.selected", selectedCount, bank.topics.Length);
        }

        private LearnEmberPanel.Topic FindTopic(string id)
        {
            if (bank == null || bank.topics == null) return null;
            foreach (var topic in bank.topics)
                if (topic != null && topic.id == id) return topic;
            return null;
        }

        private void ToggleEnabled()
        {
            LearnEmberSettings.Enabled = !LearnEmberSettings.Enabled;
            Refresh();
        }

        private void SetBalance(float value)
        {
            LearnEmberSettings.LearningRatio = value;
            Refresh();
        }

        private void ToggleCalculator()
        {
            LearnEmberSettings.ALLOW_CALC = !LearnEmberSettings.ALLOW_CALC;
            Refresh();
        }

        private void ToggleTopic(string id)
        {
            LearnEmberSettings.SetTopicEnabled(id, !LearnEmberSettings.TopicEnabled(id));
            Refresh();
        }

        public void ReturnToSettings()
        {
            gameObject.SetActive(false);
            onBack?.Invoke();
        }

        private void Back()
        {
            gameObject.SetActive(false);
            onBack?.Invoke();
        }
    }
}

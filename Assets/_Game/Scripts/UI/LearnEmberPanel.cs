using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>
    /// Automatically opens a fresh, generated exercise when a selected game event occurs.
    /// The bank contains topic metadata and trigger links; numbers and questions are generated at runtime.
    /// </summary>
    public class LearnEmberPanel : MonoBehaviour
    {
        [Serializable]
        public sealed class Bank
        {
            public int version;
            public Topic[] topics;
        }

        [Serializable]
        public sealed class Topic
        {
            public string id;
            public string title;
            public string subtitle;
            public string symbol;
            public string generator;
            public string[] cues;
            public string[] events;
        }

        [Serializable]
        public sealed class Question
        {
            public string id;
            public string prompt;
            public float answer;
            public string unit;
            public float tolerance = 0.05f;
            public string hint;
            public string explanation;
        }

        private const string SolvedPrefix = "learn-ember.solved.";
        private static readonly Color Card = new Color(0.12f, 0.105f, 0.09f, 0.97f);
        private static readonly Color Good = new Color(0.58f, 0.78f, 0.48f, 1f);

        private Bank bank;
        private int topicIndex = -1;
        private Question currentQuestion;
        private int attempts;
        private bool currentQuestionSolved;
        private Action closeRequested;
        private string pendingTopicId;
        private float pendingExpiresAt;
        private float nextTriggerAllowedAt;
        private RectTransform topicArea;
        private TextMeshProUGUI topicHeading, topicSubheading, questionCounter, prompt;
        private TextMeshProUGUI hintText, feedback, progressText, answerUnit;
        private Image progressFill;
        private TMP_InputField answerInput;

        public bool Showing => gameObject.activeSelf;
        public bool HasPending => !string.IsNullOrEmpty(pendingTopicId);

        public static LearnEmberPanel Create(Transform parent, Action onClose)
        {
            var root = UIFactory.Rect("LearnEmber", parent).Stretch();
            var panel = root.gameObject.AddComponent<LearnEmberPanel>();
            panel.closeRequested = onClose;
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        public static Bank LoadCatalog()
        {
            var asset = Resources.Load<TextAsset>("learn-ember");
            if (asset == null)
            {
                Debug.LogError("Learn Ember: Resources/learn-ember.json was not found.");
                return null;
            }

            try
            {
                var loaded = JsonUtility.FromJson<Bank>(asset.text);
                if (loaded == null || loaded.version < 2 || loaded.topics == null)
                {
                    Debug.LogError("Learn Ember: question bank is missing version 2 topics.");
                    return null;
                }
                if (!ValidateBank(loaded, out string validationError))
                {
                    Debug.LogError("Learn Ember: invalid question bank. " + validationError);
                    return null;
                }
                return loaded;
            }
            catch (Exception ex)
            {
                Debug.LogError("Learn Ember: could not read learn-ember.json. " + ex.Message);
                return null;
            }
        }

        private static bool ValidateBank(Bank source, out string error)
        {
            var topicIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (Topic topic in source.topics)
            {
                if (topic == null || string.IsNullOrWhiteSpace(topic.id) ||
                    string.IsNullOrWhiteSpace(topic.generator))
                {
                    error = "Every topic must have an id and a generator.";
                    return false;
                }
                if (!LearnEmberQuestionGenerator.IsSupported(topic.generator))
                {
                    error = "Unknown question generator '" + topic.generator + "' on topic " + topic.id + ".";
                    return false;
                }
                if (!topicIds.Add(topic.id))
                {
                    error = "Duplicate topic id: " + topic.id;
                    return false;
                }
                if (topic.cues == null) topic.cues = Array.Empty<string>();
                if (topic.events == null) topic.events = Array.Empty<string>();
            }
            error = "";
            return true;
        }

        private void Build(RectTransform root)
        {
            var shade = UIFactory.Image("Backdrop", root, new Color(0.015f, 0.012f, 0.01f, 0.84f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;

            var frame = UIFactory.Panel("LearnFrame", root, new Vector2(1510f, 840f), Loc.Get("learn.title"));
            var subtitle = UIFactory.Text("Subtitle", frame, Loc.Get("learn.subtitle"),
                16f, UIFactory.InkDim, TextAlignmentOptions.Center);
            subtitle.fontStyle = FontStyles.SmallCaps;
            subtitle.characterSpacing = 2.2f;
            subtitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(-120f, 28f));

            UIFactory.Button("Close", frame, Loc.Get("learn.close"), Close,
                132f, 44f, 18f).GetComponent<RectTransform>().Anchor(
                    new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(1f, 1f), new Vector2(-28f, -22f), new Vector2(132f, 44f));

            var left = UIFactory.Image("TopicPanel", frame, Card, UIFactory.SlotFrame);
            left.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(34f, -140f), new Vector2(392f, 650f));

            var leftTitle = UIFactory.Text("TopicHeader", left.transform, Loc.Get("learn.topics"),
                20f, UIFactory.Ink, TextAlignmentOptions.Left);
            leftTitle.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            leftTitle.characterSpacing = 2f;
            leftTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(-48f, 32f));

            var topicViewport = UIFactory.Rect("TopicViewport", left.transform);
            topicViewport.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(16f, -68f), new Vector2(-32f, 450f));
            topicViewport.gameObject.AddComponent<RectMask2D>();

            topicArea = UIFactory.Rect("TopicChoices", topicViewport);
            topicArea.anchorMin = new Vector2(0f, 1f);
            topicArea.anchorMax = new Vector2(1f, 1f);
            topicArea.pivot = new Vector2(0.5f, 1f);

            var scroll = topicViewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = topicViewport;
            scroll.content = topicArea;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 34f;
            scroll.verticalNormalizedPosition = 1f;

            progressText = UIFactory.Text("OverallProgress", left.transform, "",
                15f, UIFactory.InkDim, TextAlignmentOptions.Left);
            progressText.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(24f, 66f), new Vector2(-48f, 24f));

            var track = UIFactory.Image("ProgressTrack", left.transform,
                new Color(1f, 1f, 1f, 0.1f), UIFactory.SlotFrame);
            track.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(-48f, 8f));
            progressFill = UIFactory.Image("ProgressFill", track.transform, UIFactory.Ember);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFill.rectTransform.Stretch();

            var right = UIFactory.Image("QuestionPanel", frame, Card, UIFactory.SlotFrame);
            right.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(448f, -140f), new Vector2(-482f, 650f));

            topicHeading = UIFactory.Text("TopicTitle", right.transform, "",
                30f, UIFactory.Ember, TextAlignmentOptions.Left);
            topicHeading.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            topicHeading.characterSpacing = 2f;
            topicHeading.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0.7f, 1f),
                new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(0f, 42f));

            topicSubheading = UIFactory.Text("TopicSubtitle", right.transform, "",
                15f, UIFactory.InkDim, TextAlignmentOptions.Left);
            topicSubheading.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0.72f, 1f),
                new Vector2(0f, 1f), new Vector2(30f, -64f), new Vector2(0f, 26f));

            questionCounter = UIFactory.Text("QuestionCounter", right.transform, "",
                16f, UIFactory.InkDim, TextAlignmentOptions.Right);
            questionCounter.rectTransform.Anchor(new Vector2(0.7f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-28f, -30f), new Vector2(0f, 28f));

            var questionCard = UIFactory.Image("QuestionCard", right.transform,
                new Color(0.055f, 0.05f, 0.045f, 0.78f), UIFactory.PanelFrame);
            questionCard.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(-56f, 180f));

            prompt = UIFactory.Text("Question", questionCard.transform, "",
                26f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            prompt.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(-56f, 132f));
            prompt.lineSpacing = 8f;

            var answerLabel = UIFactory.Text("AnswerLabel", right.transform, Loc.Get("learn.answer"),
                17f, UIFactory.InkDim, TextAlignmentOptions.Left);
            answerLabel.fontStyle = FontStyles.SmallCaps;
            answerLabel.characterSpacing = 1.5f;
            answerLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(34f, -316f), new Vector2(190f, 24f));

            answerInput = UIFactory.InputField("AnswerInput", right.transform,
                Loc.Get("learn.answer.placeholder"), 470f, 60f, 26f);
            answerInput.contentType = TMP_InputField.ContentType.DecimalNumber;
            answerInput.characterLimit = 18;
            answerInput.targetGraphic = answerInput.GetComponent<Image>();
            ((RectTransform)answerInput.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(30f, -350f), new Vector2(470f, 60f));
            answerInput.onSubmit.AddListener(_ => CheckAnswer());

            answerUnit = UIFactory.Text("AnswerUnit", right.transform, "",
                20f, UIFactory.InkDim, TextAlignmentOptions.MidlineLeft);
            answerUnit.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(516f, -365f), new Vector2(230f, 36f));

            UIFactory.Button("HintButton", right.transform, Loc.Get("learn.hint.button"),
                ShowHint, 190f, 50f, 18f).GetComponent<RectTransform>().Anchor(
                    new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, 1f), new Vector2(30f, -440f), new Vector2(190f, 50f));

            hintText = UIFactory.Text("HintText", right.transform, "",
                16f, new Color(0.95f, 0.72f, 0.43f, 1f), TextAlignmentOptions.TopLeft);
            hintText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(246f, -436f), new Vector2(-276f, 62f));

            feedback = UIFactory.Text("Feedback", right.transform, "",
                16f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            feedback.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(30f, -518f), new Vector2(-60f, 58f));

            UIFactory.Button("CheckAnswer", right.transform, Loc.Get("learn.check"),
                CheckAnswer, 250f, 54f, 19f).GetComponent<RectTransform>().Anchor(
                    new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(0f, 0f), new Vector2(30f, 26f), new Vector2(250f, 54f));

            UIFactory.Button("ReturnToGame", right.transform, Loc.Get("learn.return"),
                Close, 250f, 54f, 19f).GetComponent<RectTransform>().Anchor(
                    new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(0f, 0f), new Vector2(300f, 26f), new Vector2(250f, 54f));

            var footnote = UIFactory.Text("Footnote", frame, Loc.Get("learn.pause.note"),
                14f, UIFactory.InkDim, TextAlignmentOptions.Center);
            footnote.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(-80f, 22f));
        }

        /// <summary>Receives any existing game cue or event tag, chooses an enabled matching topic, and queues one question.</summary>
        public bool QueueTrigger(string trigger)
        {
            if (!LearnEmberSettings.Enabled || string.IsNullOrWhiteSpace(trigger) || Showing || HasPending)
                return false;
            if (Time.unscaledTime < nextTriggerAllowedAt) return false;

            float ratio = LearnEmberSettings.LearningRatio;
            if (ratio <= 0f || UnityEngine.Random.value > ratio) return false;

            if (bank == null) bank = LoadCatalog();
            if (bank == null || bank.topics == null) return false;

            var candidates = new List<Topic>();
            foreach (Topic topic in bank.topics)
            {
                if (topic == null || !LearnEmberSettings.TopicEnabled(topic.id)) continue;
                if (Matches(topic.cues, trigger) || Matches(topic.events, trigger))
                    candidates.Add(topic);
            }
            if (candidates.Count == 0) return false;

            Topic chosen = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            pendingTopicId = chosen.id;
            pendingExpiresAt = Time.unscaledTime + 180f;
            // 80% learning gives frequent prompts but still leaves uninterrupted play between them.
            nextTriggerAllowedAt = Time.unscaledTime + Mathf.Lerp(150f, 45f, ratio);
            return true;
        }

        private static bool Matches(string[] values, string trigger)
        {
            if (values == null) return false;
            foreach (string value in values)
                if (string.Equals(value, trigger, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Called by UIRoot only when no other screen is open.</summary>
        public bool TryOpenPending()
        {
            if (!HasPending) return false;
            if (!LearnEmberSettings.Enabled || Time.unscaledTime > pendingExpiresAt)
            {
                pendingTopicId = null;
                return false;
            }

            string id = pendingTopicId;
            pendingTopicId = null;
            if (bank == null) bank = LoadCatalog();
            if (bank == null) return false;

            for (int i = 0; i < bank.topics.Length; i++)
            {
                Topic topic = bank.topics[i];
                if (topic == null || !string.Equals(topic.id, id, StringComparison.Ordinal)) continue;
                if (!LearnEmberSettings.TopicEnabled(topic.id)) return false;

                topicIndex = i;
                currentQuestion = LearnEmberQuestionGenerator.Generate(topic.generator);
                if (currentQuestion == null) return false;
                OpenQuestion(topic);
                return true;
            }
            return false;
        }

        private void OpenQuestion(Topic topic)
        {
            currentQuestionSolved = false;
            attempts = 0;

            // Freeze the world before showing the exercise. The close callback resumes it.
            GameManager.Instance?.SetPaused(true);
            gameObject.SetActive(true);
            topicHeading.text = topic.title;
            topicSubheading.text = topic.subtitle;
            questionCounter.text = Loc.Get("learn.question.new");
            prompt.text = currentQuestion.prompt;
            answerInput.SetTextWithoutNotify("");
            answerInput.interactable = true;
            answerUnit.text = currentQuestion.unit ?? "";
            hintText.text = "";
            feedback.text = "";
            feedback.color = UIFactory.InkDim;
            RebuildTopicNotes();
            UpdateProgress();
        }

        public void Close()
        {
            Hide();
            closeRequested?.Invoke();
        }

        public void Hide()
        {
            pendingTopicId = null;
            if (answerInput != null) answerInput.DeactivateInputField();
            gameObject.SetActive(false);
        }

        private void RebuildTopicNotes()
        {
            foreach (Transform child in topicArea) Destroy(child.gameObject);
            if (bank == null || bank.topics == null) return;

            int count = 0;
            foreach (Topic topic in bank.topics)
                if (topic != null) count++;

            topicArea.sizeDelta = new Vector2(0f, Mathf.Max(450f, count * 72f));
            int row = 0;
            foreach (Topic topic in bank.topics)
            {
                if (topic == null) continue;
                bool selected = LearnEmberSettings.TopicEnabled(topic.id);
                string label = (string.IsNullOrWhiteSpace(topic.symbol) ? "•" : topic.symbol) +
                    "   " + topic.title + "   ·   " +
                    PlayerPrefs.GetInt(SolvedPrefix + topic.id, 0) + " " + Loc.Get("learn.solved");
                var button = UIFactory.Button("Topic_" + topic.id, topicArea, label,
                    null, 344f, 62f, 17f);
                button.interactable = false;
                var image = button.targetGraphic as Image;
                if (image != null)
                    image.color = selected ? new Color(1f, 0.72f, 0.42f, 1f) : new Color(0.52f, 0.5f, 0.47f, 0.65f);
                button.GetComponent<RectTransform>().Anchor(
                    new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, 1f), new Vector2(0f, -row * 72f), new Vector2(344f, 62f));
                row++;
            }
        }

        private void CheckAnswer()
        {
            if (currentQuestion == null || answerInput == null || currentQuestionSolved) return;

            string typed = (answerInput.text ?? "").Trim().Replace(',', '.');
            if (!double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                double.IsNaN(value) || double.IsInfinity(value))
            {
                feedback.text = Loc.Get("learn.answer.invalid");
                feedback.color = UIFactory.Bad;
                return;
            }

            if (Math.Abs(value - currentQuestion.answer) <= Math.Max(0.0001f, currentQuestion.tolerance))
            {
                currentQuestionSolved = true;
                string id = bank.topics[topicIndex].id;
                PlayerPrefs.SetInt(SolvedPrefix + id, PlayerPrefs.GetInt(SolvedPrefix + id, 0) + 1);
                PlayerPrefs.Save();
                feedback.text = Loc.Format("learn.answer.correct", currentQuestion.explanation ?? "");
                feedback.color = Good;
                answerInput.interactable = false;
                RebuildTopicNotes();
                UpdateProgress();
                return;
            }

            attempts++;
            feedback.color = UIFactory.Bad;
            feedback.text = attempts >= 2
                ? Loc.Format("learn.answer.reveal",
                    currentQuestion.answer.ToString("0.##", CultureInfo.InvariantCulture),
                    currentQuestion.unit ?? "", currentQuestion.explanation ?? "")
                : Loc.Get("learn.answer.wrong");
        }

        private void ShowHint()
        {
            if (currentQuestion == null) return;
            hintText.text = Loc.Format("learn.hint.prefix", currentQuestion.hint ?? "");
        }

        private void UpdateProgress()
        {
            if (bank == null || bank.topics == null) return;
            int solved = 0;
            foreach (Topic topic in bank.topics)
                if (topic != null) solved += PlayerPrefs.GetInt(SolvedPrefix + topic.id, 0);
            progressText.text = Loc.Format("learn.progress", solved);
            // The ember fills one segment for every 10 solved challenges.
            progressFill.fillAmount = (solved % 10) / 10f;
        }
    }
}

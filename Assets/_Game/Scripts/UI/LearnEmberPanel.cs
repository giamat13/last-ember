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
        private static readonly Color Card = new Color(0.075f, 0.062f, 0.052f, 0.99f);
        private static readonly Color Good = new Color(0.55f, 0.86f, 0.42f, 1f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.35f, 1f);
        private const float PopSeconds = 0.25f;

        private Bank bank;
        private int topicIndex = -1;
        private int variant = -1;
        private Question currentQuestion;
        private int attempts;
        private bool currentQuestionSolved;
        private bool missed;
        private float resultShownAt;
        private Action closeRequested;
        private string pendingTopicId;
        private float pendingExpiresAt;
        private float nextTriggerAllowedAt;
        private RectTransform pips, result, resultCard;
        private TextMeshProUGUI topicHeading, topicSubheading, badge, prompt, hintText, notice, answerUnit;
        private TextMeshProUGUI streakText, sparksText, rankText, owedText;
        private TextMeshProUGUI resultTitle, resultReward, resultBody;
        private Image rankFill, flame, resultEdge;
        private Button resultButton;
        private TMP_InputField answerInput;
        private LearnEmberCalculator calculator;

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
            var shade = UIFactory.Image("Backdrop", root, new Color(0.015f, 0.012f, 0.01f, 0.92f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;

            var frame = UIFactory.Image("LearnFrame", root, Card, UIFactory.PanelFrame).rectTransform;
            Middle(frame, 0f, 0f, 1080f, 800f);

            // Top bar: streak flame, sparks and the next rank.
            flame = UIFactory.Image("Flame", frame, UIFactory.Ember, UIFactory.Circle);
            Place(flame.rectTransform, 52f, 40f, 34f, 34f);
            streakText = Label(frame, 98f, 30f, 300f, 54f, 30f, UIFactory.Ember);
            sparksText = Label(frame, 640f, 24f, 400f, 36f, 26f, Gold, TextAlignmentOptions.Right);
            rankText = Label(frame, 640f, 60f, 400f, 24f, 15f, UIFactory.InkDim, TextAlignmentOptions.Right);
            var track = UIFactory.Image("RankTrack", frame, new Color(1f, 1f, 1f, 0.1f));
            Place(track.rectTransform, 40f, 96f, 1000f, 8f);
            rankFill = UIFactory.Image("RankFill", track.transform, Gold);
            rankFill.rectTransform.Stretch();

            topicHeading = Label(frame, 40f, 126f, 700f, 40f, 30f, UIFactory.Ink);
            topicHeading.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            topicSubheading = Label(frame, 40f, 168f, 700f, 26f, 17f, UIFactory.InkDim);
            badge = Label(frame, 640f, 130f, 400f, 30f, 20f, UIFactory.Ember, TextAlignmentOptions.Right);
            pips = UIFactory.Rect("Mastery", frame);
            Place(pips, 640f, 172f, 400f, 14f);

            var questionCard = UIFactory.Image("QuestionCard", frame, new Color(1f, 1f, 1f, 0.05f), UIFactory.SlotFrame);
            Place(questionCard.rectTransform, 40f, 208f, 1000f, 126f);
            prompt = Label(questionCard.transform, 26f, 12f, 948f, 102f, 27f, UIFactory.Ink, TextAlignmentOptions.MidlineLeft);
            prompt.enableAutoSizing = true;
            prompt.fontSizeMin = 18f;
            prompt.fontSizeMax = 28f;

            // y = 350 matches the calculator button, which positions itself in this frame.
            answerInput = UIFactory.InputField("AnswerInput", frame, Loc.Get("learn.answer.placeholder"), 470f, 60f, 30f);
            answerInput.contentType = TMP_InputField.ContentType.DecimalNumber;
            answerInput.characterLimit = 18;
            answerInput.targetGraphic = answerInput.GetComponent<Image>();
            Place((RectTransform)answerInput.transform, 40f, 350f, 470f, 60f);
            answerInput.onSubmit.AddListener(_ => CheckAnswer());
            answerUnit = Label(frame, 528f, 362f, 230f, 36f, 22f, UIFactory.InkDim);

            notice = Label(frame, 40f, 424f, 700f, 30f, 19f, UIFactory.Bad);
            var hint = UIFactory.Button("HintButton", frame, Loc.Get("learn.hint.button"), ShowHint, 220f, 52f, 19f);
            Place((RectTransform)hint.transform, 40f, 466f, 220f, 52f);
            hintText = Label(frame, 40f, 532f, 580f, 120f, 20f, Gold, TextAlignmentOptions.TopLeft);

            var check = UIFactory.Button("Check", frame, Loc.Get("learn.check"), CheckAnswer, 360f, 72f, 28f);
            Place((RectTransform)check.transform, 40f, 664f, 360f, 72f);
            owedText = Label(frame, 430f, 686f, 350f, 30f, 17f, UIFactory.InkDim);
            var footnote = Label(frame, 40f, 756f, 1000f, 24f, 15f, UIFactory.InkDim, TextAlignmentOptions.Center);
            footnote.text = Loc.Get("learn.pause.note");

            calculator = LearnEmberCalculator.Create(frame, answerInput);
            BuildResult(frame);
        }

        private void BuildResult(RectTransform frame)
        {
            var cover = UIFactory.Image("Result", frame, new Color(0.02f, 0.016f, 0.012f, 0.96f));
            cover.raycastTarget = true;
            result = cover.rectTransform.Stretch(6f);

            resultEdge = UIFactory.Image("ResultEdge", result, Good, UIFactory.SlotFrame);
            resultCard = resultEdge.rectTransform;
            Middle(resultCard, 0f, 0f, 920f, 620f);
            var inner = UIFactory.Image("ResultInner", resultCard, Card, UIFactory.SlotFrame);
            inner.rectTransform.Stretch(5f);

            resultTitle = Label(resultCard, 30f, 34f, 860f, 90f, 72f, Good, TextAlignmentOptions.Center);
            resultTitle.fontStyle = FontStyles.Bold;
            resultReward = Label(resultCard, 30f, 132f, 860f, 76f, 28f, Gold, TextAlignmentOptions.Center);
            resultBody = Label(resultCard, 50f, 220f, 820f, 270f, 25f, UIFactory.Ink, TextAlignmentOptions.Top);
            resultBody.enableAutoSizing = true;
            resultBody.fontSizeMin = 16f;
            resultBody.fontSizeMax = 26f;
            resultButton = UIFactory.Button("ResultContinue", resultCard, "", ContinueAfterResult, 440f, 76f, 26f);
            Place((RectTransform)resultButton.transform, 240f, 512f, 440f, 76f);
        }

        private static void Place(RectTransform rt, float x, float y, float width, float height) =>
            rt.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, height));

        private static void Middle(RectTransform rt, float x, float y, float width, float height)
        {
            var half = new Vector2(0.5f, 0.5f);
            rt.Anchor(half, half, half, new Vector2(x, y), new Vector2(width, height));
        }

        private static TextMeshProUGUI Label(Transform parent, float x, float y, float width, float height, float size,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var text = UIFactory.Text("Text", parent, "", size, color, align);
            Place(text.rectTransform, x, y, width, height);
            return text;
        }

        private void Update()
        {
            // The world is paused, so animate on unscaled time.
            float flicker = 1f + Mathf.Sin(Time.unscaledTime * 7f) * 0.08f;
            float size = 0.7f + Mathf.Min(LearnEmberMemory.Streak, 10) * 0.08f;
            flame.rectTransform.localScale = Vector3.one * (size * flicker);
            if (result.gameObject.activeSelf)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - resultShownAt) / PopSeconds);
                resultCard.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, Mathf.SmoothStep(0f, 1f, t));
            }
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
                OpenQuestion(topic);
                return true;
            }
            return false;
        }

        private void OpenQuestion(Topic topic)
        {
            // Freeze the world before showing the exercise. The close callback resumes it.
            GameManager.Instance?.SetPaused(true);
            gameObject.SetActive(true);
            currentQuestionSolved = false;
            missed = false;
            topicHeading.text = topic.title;
            topicSubheading.text = topic.subtitle;
            variant = LearnEmberMemory.Pick(topic.id, VariantCount(topic), variant,
                LearnEmberQuestionGenerator.VariantCount(topic.generator));
            NewNumbers(topic);
        }

        /// <summary>Shows the current pattern with fresh numbers.</summary>
        private void NewNumbers(Topic topic)
        {
            int generic = LearnEmberQuestionGenerator.VariantCount(topic.generator);
            currentQuestion = variant >= generic && LearnEmberGameQuestions.World.TryRead(out var world)
                ? LearnEmberGameQuestions.Generate(topic.generator, variant - generic, world)
                : LearnEmberQuestionGenerator.Generate(topic.generator, variant % generic);
            attempts = 0;
            result.gameObject.SetActive(false);
            calculator?.SetAvailable(LearnEmberSettings.ALLOW_CALC);
            prompt.text = currentQuestion.prompt;
            badge.text = LearnEmberMemory.Owed(topic.id, variant) > 0 ? Loc.Get("learn.badge.mistake")
                : LearnEmberMemory.Mastered(topic.id, variant) ? Loc.Get("learn.badge.review")
                : Loc.Get("learn.question.new");
            answerInput.SetTextWithoutNotify("");
            answerInput.interactable = true;
            answerUnit.text = currentQuestion.unit ?? "";
            hintText.text = "";
            notice.text = "";
            RefreshStats(topic);
        }

        private static int VariantCount(Topic topic) => LearnEmberQuestionGenerator.VariantCount(topic.generator) +
            (topic.generator != "literature" && LearnEmberGameQuestions.World.TryRead(out _) ? LearnEmberGameQuestions.PerTopic : 0);

        private void RefreshStats(Topic topic)
        {
            int sparks = LearnEmberMemory.Sparks;
            int step = LearnEmberMemory.SparksPerRank;
            streakText.text = Loc.Format("learn.streak", LearnEmberMemory.Streak, LearnEmberMemory.Best);
            sparksText.text = Loc.Format("learn.sparks", sparks);
            rankText.text = Loc.Format("learn.rank", sparks / step + 1, step - sparks % step);
            // Anchors, not Image.Filled: the plain white sprite stretches reliably.
            rankFill.rectTransform.anchorMax = new Vector2(sparks % step / (float)step, 1f);

            foreach (Transform child in pips) Destroy(child.gameObject);
            int count = VariantCount(topic);
            int owed = 0;
            for (int i = 0; i < count; i++)
            {
                bool wrong = LearnEmberMemory.Owed(topic.id, i) > 0;
                if (wrong) owed++;
                var pip = UIFactory.Image("Pip", pips, wrong ? UIFactory.Bad
                    : LearnEmberMemory.Mastered(topic.id, i) ? Good : new Color(1f, 1f, 1f, 0.16f), UIFactory.Circle);
                Place(pip.rectTransform, 400f - (count - i) * 18f, 0f, 14f, 14f);
            }
            owedText.text = owed > 0 ? Loc.Format("learn.owed", owed) : "";
        }

        public bool CanReturnToGame => currentQuestionSolved;

        public void Close()
        {
            if (!currentQuestionSolved) return;
            Hide();
            closeRequested?.Invoke();
        }

        public void Hide()
        {
            if (Showing && !currentQuestionSolved) return;
            pendingTopicId = null;
            if (answerInput != null) answerInput.DeactivateInputField();
            gameObject.SetActive(false);
        }

        private void CheckAnswer()
        {
            if (currentQuestion == null || currentQuestionSolved || result.gameObject.activeSelf) return;

            string typed = (answerInput.text ?? "").Trim().Replace(',', '.');
            if (!double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                double.IsNaN(value) || double.IsInfinity(value))
            {
                notice.text = Loc.Get("learn.answer.invalid");
                return;
            }

            Topic topic = bank.topics[topicIndex];
            if (Math.Abs(value - currentQuestion.answer) <= Math.Max(0.0001f, currentQuestion.tolerance))
            {
                currentQuestionSolved = true;
                PlayerPrefs.SetInt(SolvedPrefix + topic.id, PlayerPrefs.GetInt(SolvedPrefix + topic.id, 0) + 1);
                int sparks = LearnEmberMemory.RecordCorrect(topic.id, variant, !missed, out bool lucky, out bool mended);
                string reward = Loc.Format(lucky ? "learn.reward.lucky" : "learn.reward", sparks);
                if (mended) reward += "\n" + Loc.Get("learn.reward.mended");
                else if (!missed && LearnEmberMemory.Streak > 1)
                    reward += "\n" + Loc.Format("learn.reward.streak", LearnEmberMemory.Streak);
                ShowResult(topic, Good, Loc.Get("learn.result.correct"), reward,
                    currentQuestion.explanation, "learn.result.return");
                return;
            }

            attempts++;
            missed = true;
            LearnEmberMemory.RecordMistake(topic.id, variant);
            bool usesPi = currentQuestion.prompt.Contains("π");
            // Multiple choice has no arithmetic slip to diagnose.
            string why = topic.generator == "literature" ? null
                : LearnEmberMemory.Diagnose(value, currentQuestion.answer, usesPi);
            string body = Loc.Format("learn.result.yours", typed) + "\n\n" +
                Loc.Get(why ?? "learn.why.unknown") + "\n\n";
            bool reveal = attempts >= 2;
            body += reveal
                ? Loc.Format("learn.answer.reveal", currentQuestion.answer.ToString("0.##", CultureInfo.InvariantCulture),
                    currentQuestion.unit ?? "", currentQuestion.explanation ?? "")
                : Loc.Format("learn.hint.prefix", currentQuestion.hint ?? "");
            ShowResult(topic, UIFactory.Bad, Loc.Get("learn.result.wrong"), Loc.Get("learn.result.comeback"),
                body, reveal ? "learn.result.similar" : "learn.result.retry");
        }

        private void ShowResult(Topic topic, Color color, string title, string reward, string body, string buttonKey)
        {
            RefreshStats(topic);
            answerInput.DeactivateInputField();
            calculator?.SetAvailable(false);
            resultEdge.color = color;
            resultTitle.color = color;
            resultTitle.text = title;
            resultReward.text = reward;
            resultBody.text = body;
            resultButton.SetLabel(Loc.Get(buttonKey));
            resultShownAt = Time.unscaledTime;
            result.SetAsLastSibling();
            result.gameObject.SetActive(true);
        }

        private void ContinueAfterResult()
        {
            if (currentQuestionSolved)
            {
                Close();
                return;
            }
            // Twice wrong: the answer was shown, so practise the same pattern with new numbers.
            if (attempts >= 2)
            {
                NewNumbers(bank.topics[topicIndex]);
                return;
            }
            result.gameObject.SetActive(false);
            calculator?.SetAvailable(LearnEmberSettings.ALLOW_CALC);
            answerInput.SetTextWithoutNotify("");
            answerInput.ActivateInputField();
            notice.text = "";
        }

        private void ShowHint()
        {
            if (currentQuestion == null) return;
            hintText.text = Loc.Format("learn.hint.prefix", currentQuestion.hint ?? "");
        }
    }
}

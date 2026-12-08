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
    /// In-game study mode. Questions and topics are loaded from the learn-ember TextAsset so new
    /// lessons can be added without changing this UI component.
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
            public Question[] questions;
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

        private const string ProgressPrefix = "learn-ember.done.";
        private static readonly Color Card = new Color(0.12f, 0.105f, 0.09f, 0.97f);
        private static readonly Color Good = new Color(0.58f, 0.78f, 0.48f, 1f);

        private Bank bank;
        private int topicIndex;
        private int questionIndex;
        private int attempts;
        private Action closeRequested;
        private RectTransform frame;
        private RectTransform topicArea;
        private TextMeshProUGUI topicHeading;
        private TextMeshProUGUI topicSubheading;
        private TextMeshProUGUI questionCounter;
        private TextMeshProUGUI prompt;
        private TextMeshProUGUI hintText;
        private TextMeshProUGUI feedback;
        private TextMeshProUGUI progressText;
        private Image progressFill;
        private TMP_InputField answerInput;
        private TextMeshProUGUI answerUnit;

        public bool Showing => gameObject.activeSelf;

        public static LearnEmberPanel Create(Transform parent, Action onClose)
        {
            var root = UIFactory.Rect("LearnEmber", parent).Stretch();
            var panel = root.gameObject.AddComponent<LearnEmberPanel>();
            panel.closeRequested = onClose;
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            var shade = UIFactory.Image("Backdrop", root, new Color(0.015f, 0.012f, 0.01f, 0.82f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;

            frame = UIFactory.Panel("LearnFrame", root, new Vector2(1510f, 840f), Loc.Get("learn.title"));
            var subtitle = UIFactory.Text("Subtitle", frame, Loc.Get("learn.subtitle"),
                16f, UIFactory.InkDim, TextAlignmentOptions.Center);
            subtitle.fontStyle = FontStyles.SmallCaps;
            subtitle.characterSpacing = 2.2f;
            subtitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(-120f, 28f));

            var close = UIFactory.Button("Close", frame, Loc.Get("learn.close"), Close,
                132f, 44f, 18f);
            close.GetComponent<RectTransform>().Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f),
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
            topicArea.sizeDelta = new Vector2(0f, 450f);

            var topicScroll = topicViewport.gameObject.AddComponent<ScrollRect>();
            topicScroll.viewport = topicViewport;
            topicScroll.content = topicArea;
            topicScroll.horizontal = false;
            topicScroll.vertical = true;
            topicScroll.movementType = ScrollRect.MovementType.Clamped;
            topicScroll.scrollSensitivity = 34f;
            topicScroll.verticalNormalizedPosition = 1f;

            progressText = UIFactory.Text("OverallProgress", left.transform, "",
                15f, UIFactory.InkDim, TextAlignmentOptions.Left);
            progressText.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(24f, 66f), new Vector2(-48f, 24f));

            var progressTrack = UIFactory.Image("ProgressTrack", left.transform,
                new Color(1f, 1f, 1f, 0.1f), UIFactory.SlotFrame);
            progressTrack.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(-48f, 8f));
            progressFill = UIFactory.Image("ProgressFill", progressTrack.transform, UIFactory.Ember);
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

            var hintButton = UIFactory.Button("HintButton", right.transform,
                Loc.Get("learn.hint.button"), ShowHint, 190f, 50f, 18f);
            hintButton.GetComponent<RectTransform>().Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(30f, -440f), new Vector2(190f, 50f));

            hintText = UIFactory.Text("HintText", right.transform, "",
                16f, new Color(0.95f, 0.72f, 0.43f, 1f), TextAlignmentOptions.TopLeft);
            hintText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(246f, -436f), new Vector2(-276f, 62f));

            feedback = UIFactory.Text("Feedback", right.transform, "",
                16f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            feedback.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(30f, -518f), new Vector2(-60f, 58f));

            var check = UIFactory.Button("CheckAnswer", right.transform,
                Loc.Get("learn.check"), CheckAnswer, 250f, 54f, 19f);
            check.GetComponent<RectTransform>().Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(30f, 26f), new Vector2(250f, 54f));

            var next = UIFactory.Button("NextQuestion", right.transform,
                Loc.Get("learn.next"), NextQuestion, 250f, 54f, 19f);
            next.GetComponent<RectTransform>().Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(300f, 26f), new Vector2(250f, 54f));

            var backToGame = UIFactory.Text("Footnote", frame.transform, Loc.Get("learn.pause.note"),
                14f, UIFactory.InkDim, TextAlignmentOptions.Center);
            backToGame.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(-80f, 22f));
        }

        public void Open()
        {
            LoadBank();
            gameObject.SetActive(true);
            if (bank != null && bank.topics != null && bank.topics.Length > 0)
            {
                topicIndex = Mathf.Clamp(topicIndex, 0, bank.topics.Length - 1);
                RebuildTopicButtons();
                RenderTopic();
            }
            else
            {
                topicHeading.text = Loc.Get("learn.load.error");
                topicSubheading.text = "";
                questionCounter.text = "";
                prompt.text = Loc.Get("learn.load.help");
                feedback.text = "";
            }
        }

        public void Close()
        {
            Hide();
            closeRequested?.Invoke();
        }

        public void Hide()
        {
            if (answerInput != null) answerInput.DeactivateInputField();
            gameObject.SetActive(false);
        }

        private void LoadBank()
        {
            if (bank != null) return;
            var asset = Resources.Load<TextAsset>("learn-ember");
            if (asset == null)
            {
                Debug.LogError("Learn Ember: Resources/learn-ember.json was not found.");
                return;
            }

            try
            {
                bank = JsonUtility.FromJson<Bank>(asset.text);
                if (bank == null || bank.version < 1 || bank.topics == null)
                    throw new FormatException("The learn-ember.json file has no valid topics array.");
                if (!ValidateBank(bank, out string validationError))
                    throw new FormatException(validationError);
            }
            catch (Exception ex)
            {
                bank = null;
                Debug.LogError("Learn Ember: could not read learn-ember.json. " + ex.Message);
            }
        }

        private static bool ValidateBank(Bank source, out string error)
        {
            var topicIds = new HashSet<string>(StringComparer.Ordinal);
            var questionIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (Topic topic in source.topics)
            {
                if (topic == null || string.IsNullOrWhiteSpace(topic.id))
                {
                    error = "Every topic must have a non-empty id.";
                    return false;
                }
                if (!topicIds.Add(topic.id))
                {
                    error = "Duplicate topic id: " + topic.id;
                    return false;
                }
                if (topic.questions == null) continue;

                foreach (Question question in topic.questions)
                {
                    if (question == null || string.IsNullOrWhiteSpace(question.id) ||
                        string.IsNullOrWhiteSpace(question.prompt))
                    {
                        error = "Every question must have an id and a prompt.";
                        return false;
                    }
                    if (!questionIds.Add(question.id))
                    {
                        error = "Duplicate question id: " + question.id;
                        return false;
                    }
                    if (float.IsNaN(question.answer) || float.IsInfinity(question.answer) ||
                        float.IsNaN(question.tolerance) || float.IsInfinity(question.tolerance) ||
                        question.tolerance < 0f)
                    {
                        error = "Question " + question.id + " has an invalid answer or tolerance.";
                        return false;
                    }
                }
            }

            error = "";
            return true;
        }

        private void RebuildTopicButtons()
        {
            foreach (Transform child in topicArea) Destroy(child.gameObject);

            if (bank == null || bank.topics == null) return;
            topicArea.sizeDelta = new Vector2(0f, Mathf.Max(450f, bank.topics.Length * 72f));
            for (int i = 0; i < bank.topics.Length; i++)
            {
                int captured = i;
                Topic topic = bank.topics[i];
                if (topic == null) continue;

                var button = UIFactory.Button("Topic_" + topic.id, topicArea,
                    TopicButtonLabel(topic), () => SelectTopic(captured), 344f, 62f, 18f);
                button.GetComponent<RectTransform>().Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, 1f), new Vector2(0f, -captured * 72f), new Vector2(344f, 62f));
            }
        }

        private string TopicButtonLabel(Topic topic)
        {
            int done = CompletedIn(topic);
            int total = topic.questions != null ? topic.questions.Length : 0;
            string symbol = string.IsNullOrWhiteSpace(topic.symbol) ? "•" : topic.symbol;
            return symbol + "   " + topic.title + "   " + done + "/" + total;
        }

        private void SelectTopic(int index)
        {
            if (bank == null || index < 0 || index >= bank.topics.Length) return;
            topicIndex = index;
            questionIndex = 0;
            RebuildTopicButtons();
            RenderTopic();
        }

        private void RenderTopic()
        {
            Topic topic = CurrentTopic;
            if (topic == null || topic.questions == null || topic.questions.Length == 0)
            {
                topicHeading.text = topic != null ? topic.title : Loc.Get("learn.title");
                topicSubheading.text = topic != null ? topic.subtitle : "";
                questionCounter.text = "";
                prompt.text = Loc.Get("learn.empty.topic");
                answerInput.SetTextWithoutNotify("");
                answerUnit.text = "";
                hintText.text = "";
                feedback.text = "";
                return;
            }

            topicHeading.text = topic.title;
            topicSubheading.text = topic.subtitle;
            RenderQuestion();
        }

        private void RenderQuestion()
        {
            Topic topic = CurrentTopic;
            if (topic == null || topic.questions == null || topic.questions.Length == 0) return;
            questionIndex = Mathf.Clamp(questionIndex, 0, topic.questions.Length - 1);
            Question question = topic.questions[questionIndex];

            questionCounter.text = Loc.Format("learn.question.count",
                questionIndex + 1, topic.questions.Length);
            prompt.text = question.prompt;
            answerInput.SetTextWithoutNotify("");
            answerUnit.text = question.unit ?? "";
            hintText.text = "";
            feedback.text = IsCompleted(question.id) ? Loc.Get("learn.previously.done") : "";
            feedback.color = UIFactory.InkDim;
            attempts = 0;
            UpdateProgress();
        }

        private void CheckAnswer()
        {
            Question question = CurrentQuestion;
            if (question == null || answerInput == null) return;

            string typed = (answerInput.text ?? "").Trim().Replace(',', '.');
            if (!double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                double.IsNaN(value) || double.IsInfinity(value))
            {
                feedback.text = Loc.Get("learn.answer.invalid");
                feedback.color = UIFactory.Bad;
                return;
            }

            if (Math.Abs(value - question.answer) <= Math.Max(0.0001f, question.tolerance))
            {
                PlayerPrefs.SetInt(ProgressPrefix + question.id, 1);
                PlayerPrefs.Save();
                feedback.text = Loc.Format("learn.answer.correct",
                    question.explanation ?? "");
                feedback.color = Good;
                RebuildTopicButtons();
                UpdateProgress();
                return;
            }

            attempts++;
            feedback.color = UIFactory.Bad;
            feedback.text = attempts >= 2
                ? Loc.Format("learn.answer.reveal", question.answer.ToString("0.##", CultureInfo.InvariantCulture),
                    question.unit ?? "", question.explanation ?? "")
                : Loc.Get("learn.answer.wrong");
        }

        private void ShowHint()
        {
            Question question = CurrentQuestion;
            if (question == null) return;
            hintText.text = Loc.Format("learn.hint.prefix", question.hint ?? "");
        }

        private void NextQuestion()
        {
            Topic topic = CurrentTopic;
            if (topic == null || topic.questions == null || topic.questions.Length == 0) return;
            questionIndex = (questionIndex + 1) % topic.questions.Length;
            RenderQuestion();
        }

        private void UpdateProgress()
        {
            if (bank == null || bank.topics == null) return;
            int total = 0;
            int done = 0;
            foreach (Topic topic in bank.topics)
            {
                if (topic == null || topic.questions == null) continue;
                total += topic.questions.Length;
                done += CompletedIn(topic);
            }
            progressText.text = Loc.Format("learn.progress", done, total);
            progressFill.fillAmount = total > 0 ? (float)done / total : 0f;
        }

        private int CompletedIn(Topic topic)
        {
            if (topic == null || topic.questions == null) return 0;
            int count = 0;
            foreach (Question question in topic.questions)
                if (question != null && IsCompleted(question.id)) count++;
            return count;
        }

        private static bool IsCompleted(string id)
        {
            return !string.IsNullOrWhiteSpace(id) && PlayerPrefs.GetInt(ProgressPrefix + id, 0) == 1;
        }

        private Topic CurrentTopic =>
            bank != null && bank.topics != null && topicIndex >= 0 && topicIndex < bank.topics.Length
                ? bank.topics[topicIndex] : null;

        private Question CurrentQuestion =>
            CurrentTopic != null && CurrentTopic.questions != null &&
            questionIndex >= 0 && questionIndex < CurrentTopic.questions.Length
                ? CurrentTopic.questions[questionIndex] : null;
    }
}

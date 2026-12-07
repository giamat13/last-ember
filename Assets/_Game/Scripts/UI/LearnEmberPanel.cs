using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>Structured, deterministic learning sessions. Opening the panel pauses a running world.</summary>
    public class LearnEmberPanel : MonoBehaviour
    {
        private static readonly string[] Topics = { "Percentages", "Circles", "Cylinder volume", "Cone volume" };
        private static readonly Question[][] Lessons =
        {
            new[]
            {
                new Question("Your health is 80 out of 100. What percentage of health remains?", new[] { "20%", "50%", "80%", "100%" }, 2,
                    "80 out of 100 is 80%. Divide the current value by the maximum, then multiply by 100.", "Health is a survival meter: current health ÷ maximum health × 100."),
                new Question("A hit removes 25% of your 80 health. How much health do you lose?", new[] { "10", "20", "25", "60" }, 1,
                    "25% is one quarter. One quarter of 80 is 20, so 60 health remains.", "To find a percentage of a value, convert the percent to a decimal: 0.25 × 80."),
                new Question("Your stamina is at 30%. It recovers to 100%. How many percentage points did it recover?", new[] { "30", "70", "100", "130" }, 1,
                    "100 − 30 = 70 percentage points. This asks for the difference, not 70% of 30.", "For a change in a meter, subtract the starting percentage from the final percentage."),
                new Question("A gathered bundle has 40 berries. You eat 15% of them. How many berries did you eat?", new[] { "4", "5", "6", "15" }, 2,
                    "10% of 40 is 4 and 5% is 2. Together, 15% is 6 berries.", "Break a percentage into easy parts, such as 10% + 5%.")
            },
            new[]
            {
                new Question("You mark a circular camp area with a radius of 3 m. What is its diameter?", new[] { "3 m", "6 m", "9 m", "18 m" }, 1,
                    "The diameter crosses the whole circle through its centre: 2 × radius = 6 m.", "Diameter = 2 × radius."),
                new Question("A round hide has a radius of 2 m. What is its area? Use π = 3.14.", new[] { "6.28 m²", "12.56 m²", "25.12 m²", "50.24 m²" }, 1,
                    "Area = π × radius² = 3.14 × 2 × 2 = 12.56 m².", "Area uses the radius squared: π × r × r."),
                new Question("You double the radius of a circular storage pit. How many times larger is its area?", new[] { "2 times", "3 times", "4 times", "8 times" }, 2,
                    "Doubling the radius multiplies r² by 2 × 2, so the area becomes four times as large.", "If the radius is multiplied by n, the area is multiplied by n².")
            },
            new[]
            {
                new Question("A cylindrical water container has radius 2 m and height 3 m. What is its volume? Use π = 3.14.", new[] { "18.84 m³", "25.12 m³", "37.68 m³", "75.36 m³" }, 2,
                    "Volume = π × r² × h = 3.14 × 2² × 3 = 37.68 m³.", "For a cylinder: base-circle area × height."),
                new Question("The radius stays the same, but the cylinder becomes twice as tall. What happens to its volume?", new[] { "It doubles", "It quadruples", "It stays the same", "It halves" }, 0,
                    "Volume is base area × height. Doubling only the height doubles the volume.", "For a cylinder, volume changes in the same proportion as height when the radius stays fixed.")
            },
            new[]
            {
                new Question("A cone and a cylinder have the same base and height. The cylinder holds 90 litres. How much does the cone hold?", new[] { "15 L", "30 L", "45 L", "90 L" }, 1,
                    "A cone's volume is one third of the matching cylinder: 90 ÷ 3 = 30 L.", "Cone volume = (π × r² × h) ÷ 3."),
                new Question("A cone has radius 2 m and height 3 m. What is its volume? Use π = 3.14.", new[] { "6.28 m³", "12.56 m³", "18.84 m³", "37.68 m³" }, 1,
                    "The matching cylinder is 3.14 × 2² × 3 = 37.68 m³. Divide by 3: 12.56 m³.", "Calculate the matching cylinder first, then divide by three.")
            }
        };

        private struct Question
        {
            public string Prompt;
            public string[] Answers;
            public int Correct;
            public string Explanation;
            public string Hint;
            public Question(string prompt, string[] answers, int correct, string explanation, string hint)
            { Prompt = prompt; Answers = answers; Correct = correct; Explanation = explanation; Hint = hint; }
        }

        private RectTransform root;
        private TextMeshProUGUI title, prompt, feedback, progress;
        private Button[] answers;
        private Button hintButton, nextButton;
        private Action onClose;
        private int topicIndex = -1, questionIndex, correctCount;
        private bool answered, pausedGame;
        private GameManager gameManager;

        public bool Showing => root != null && root.gameObject.activeSelf;

        public static LearnEmberPanel Create(Transform parent)
        {
            var bg = UIFactory.Image("LearnEmber", parent, new Color(0.025f, 0.022f, 0.019f, 0.97f), UIFactory.PanelFrame);
            var panel = bg.gameObject.AddComponent<LearnEmberPanel>();
            panel.root = bg.rectTransform;
            panel.root.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 820f));
            panel.Build();
            panel.root.gameObject.SetActive(false);
            return panel;
        }

        private void Build()
        {
            var list = UIFactory.Rect("Content", root);
            list.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 730f));
            UIFactory.VerticalList(list, 10f, TextAnchor.UpperCenter);
            title = UIFactory.Text("Title", list, "LEARN EMBER", 42f, UIFactory.Ember);
            title.rectTransform.sizeDelta = new Vector2(960f, 50f);
            progress = UIFactory.Text("Progress", list, "Choose a topic · Questions are in a fixed learning order", 20f, UIFactory.InkDim);
            progress.rectTransform.sizeDelta = new Vector2(960f, 30f);
            prompt = UIFactory.Text("Prompt", list, "Choose what you want to learn:", 28f, UIFactory.Ink, TextAlignmentOptions.Center);
            prompt.textWrappingMode = TextWrappingModes.Normal;
            prompt.rectTransform.sizeDelta = new Vector2(960f, 90f);
            answers = new Button[4];
            for (int i = 0; i < answers.Length; i++)
            {
                int choice = i;
                answers[i] = UIFactory.Button("Answer" + i, list, " ", () => ChooseAnswer(choice), 850f, 48f, 20f);
            }
            feedback = UIFactory.Text("Feedback", list, "", 20f, UIFactory.InkDim, TextAlignmentOptions.Center);
            feedback.textWrappingMode = TextWrappingModes.Normal;
            feedback.rectTransform.sizeDelta = new Vector2(960f, 90f);
            hintButton = UIFactory.Button("Hint", list, "SHOW A HINT", ShowHint, 250f, 40f, 18f);
            nextButton = UIFactory.Button("Next", list, "CONTINUE", Next, 250f, 40f, 18f);
            UIFactory.Button("Back", list, "BACK TO SETTINGS", Close, 250f, 48f, 18f);
            ShowTopics();
        }

        public void Open()
        {
            if (PlayerPrefs.GetInt("le.learn.enabled", 0) != 1) return;
            gameManager = GameManager.Instance;
            pausedGame = gameManager != null && gameManager.Paused;
            if (gameManager != null && !pausedGame) gameManager.SetPaused(true);
            topicIndex = -1;
            correctCount = 0;
            root.gameObject.SetActive(true);
            ShowTopics();
        }

        private void ShowTopics()
        {
            topicIndex = -1;
            hintButton.gameObject.SetActive(false);
            nextButton.gameObject.SetActive(false);
            title.text = "LEARN EMBER";
            prompt.text = "Choose a topic. Each lesson follows a planned sequence, from understanding to application.";
            progress.text = "MATHEMATICS  ·  4 LEARNING PATHS";
            string[] labels = { "PERCENTAGES  ·  Health, stamina and gathered food", "CIRCLES  ·  Camp areas and round hides", "CYLINDER VOLUME  ·  Water and storage containers", "CONE VOLUME  ·  Comparing containers" };
            for (int i = 0; i < answers.Length; i++)
            {
                answers[i].gameObject.SetActive(true);
                answers[i].SetLabel(labels[i]);
                int topic = i;
                answers[i].onClick.RemoveAllListeners();
                answers[i].onClick.AddListener(() => StartTopic(topic));
            }
            feedback.text = "Learning mode: " + ModeName() + ". You can ask for hints before answering.";
        }

        private string ModeName()
        {
            switch (PlayerPrefs.GetInt("le.learn.mode", 0))
            {
                case 1: return "Balanced";
                case 2: return "Game-first";
                default: return "Deep Learning";
            }
        }

        private void StartTopic(int topic)
        {
            topicIndex = topic;
            hintButton.gameObject.SetActive(true);
            nextButton.gameObject.SetActive(true);
            nextButton.SetLabel("CONTINUE");
            questionIndex = 0;
            correctCount = 0;
            ShowQuestion();
        }

        private void ShowQuestion()
        {
            answered = false;
            var q = Lessons[topicIndex][questionIndex];
            title.text = Topics[topicIndex].ToUpperInvariant();
            prompt.text = q.Prompt;
            progress.text = "QUESTION " + (questionIndex + 1) + " / " + Lessons[topicIndex].Length + "  ·  CORRECT " + correctCount;
            for (int i = 0; i < answers.Length; i++)
            {
                bool visible = i < q.Answers.Length;
                answers[i].gameObject.SetActive(visible);
                if (!visible) continue;
                answers[i].SetLabel((i + 1) + ".  " + q.Answers[i]);
                int choice = i;
                answers[i].onClick.RemoveAllListeners();
                answers[i].onClick.AddListener(() => ChooseAnswer(choice));
                answers[i].interactable = true;
            }
            feedback.text = "Think it through. The world is paused while you learn.";
        }

        private void ChooseAnswer(int choice)
        {
            if (topicIndex < 0 || answered) return;
            var q = Lessons[topicIndex][questionIndex];
            answered = true;
            bool correct = choice == q.Correct;
            if (correct) correctCount++;
            int mode = Mathf.Clamp(PlayerPrefs.GetInt("le.learn.mode", 0), 0, 2);
            string detail = mode == 2
                ? (correct ? "Good. " : "Try that idea again. ") + q.Hint
                : (correct ? "CORRECT. " : "NOT QUITE. ") + q.Explanation;
            if (mode == 0) detail += "\n\nRemember: " + q.Hint;
            feedback.text = detail;
            progress.text = "QUESTION " + (questionIndex + 1) + " / " + Lessons[topicIndex].Length + "  ·  CORRECT " + correctCount;
            for (int i = 0; i < answers.Length; i++) answers[i].interactable = false;
        }

        private void ShowHint()
        {
            if (topicIndex < 0 || answered) return;
            feedback.text = "HINT: " + Lessons[topicIndex][questionIndex].Hint;
        }

        private void Next()
        {
            if (topicIndex < 0) { ShowTopics(); return; }
            if (!answered) { feedback.text = "Choose an answer first, or use a hint."; return; }
            if (++questionIndex < Lessons[topicIndex].Length) { ShowQuestion(); return; }
            title.text = "LESSON COMPLETE";
            prompt.text = "You answered " + correctCount + " of " + Lessons[topicIndex].Length + " questions correctly.";
            progress.text = "PATH COMPLETE  ·  " + Topics[topicIndex].ToUpperInvariant();
            feedback.text = correctCount == Lessons[topicIndex].Length
                ? "Excellent. You are ready to use this idea in the world."
                : "Review the explanations, then try the path again. Learning matters more than the score.";
            for (int i = 0; i < answers.Length; i++) answers[i].gameObject.SetActive(false);
            hintButton.gameObject.SetActive(false);
            nextButton.SetLabel("CHOOSE ANOTHER TOPIC");
            topicIndex = -1;
        }

        public void CloseFromOwner() => Close();

        private void Close()
        {
            root.gameObject.SetActive(false);
            if (gameManager != null && !pausedGame) gameManager.SetPaused(false);
        }

        private void Update()
        {
            if (gameManager != null || !Showing || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            Close();
        }
    }
}

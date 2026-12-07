using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.UI
{
    /// <summary>
    /// Event-driven learning inside the live world. Questions are ordered per topic and only appear
    /// after the matching survival action. A question pauses the world until it is answered.
    /// </summary>
    public class LearnEmberController : MonoBehaviour
    {
        private sealed class LearnQuestion
        {
            public LearnTopic Topic;
            public int Step;
            public string Concept;
            public string Example;
            public string Prompt;
            public string Hint;
            public string Solution;
            public double Answer;
            public double Tolerance = 0.08;
            public string TextAnswer;
        }

        private struct GatherRecord
        {
            public string ItemId;
            public int Count;
        }

        private struct HungerSample
        {
            public int Hour;
            public float Hunger;
        }

        private readonly Queue<LearnQuestion> queued = new Queue<LearnQuestion>();
        private readonly HashSet<LearnTopic> queuedTopics = new HashSet<LearnTopic>();
        private readonly List<GatherRecord> gatherRecords = new List<GatherRecord>();
        private readonly List<HungerSample> hungerSamples = new List<HungerSample>();

        private RectTransform root;
        private TextMeshProUGUI topicLabel, progressLabel, conceptTitle, conceptText, exampleTitle, exampleText, promptText, feedbackText, hintText;
        private TMP_InputField answerInput;
        private Button hintButton, checkButton, continueButton;
        private PlayerContext player;
        private LearnQuestion current;
        private int wrongAttempts;
        private int lastHungerHour = int.MinValue;
        private bool completed;

        public bool Showing => root != null && root.gameObject.activeSelf;

        public static LearnEmberController Create(Transform parent)
        {
            var go = new GameObject("LearnEmberController", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var controller = go.AddComponent<LearnEmberController>();
            controller.Build(parent);
            return controller;
        }

        private void Build(Transform parent)
        {
            root = UIFactory.Rect("LearnEmberQuestion", parent).Stretch();
            var backdrop = UIFactory.Image("OpaqueBackdrop", root, new Color(0.012f, 0.01f, 0.008f, 1f));
            backdrop.rectTransform.Stretch();
            backdrop.raycastTarget = true;

            var frame = UIFactory.Image("LearningCard", root, new Color(0.055f, 0.047f, 0.038f, 1f), UIFactory.PanelFrame).rectTransform;
            frame.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1120f, 800f));

            var title = UIFactory.Text("Title", frame, Loc.Get("learn.title"), 38f, UIFactory.Ember, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            title.characterSpacing = 6f;
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -30f), new Vector2(-92f, 48f));

            topicLabel = UIFactory.Text("Topic", frame, "", 21f, UIFactory.InkDim, TextAlignmentOptions.Left);
            topicLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -91f), new Vector2(-92f, 34f));

            progressLabel = UIFactory.Text("Progress", frame, "", 18f, UIFactory.InkDim, TextAlignmentOptions.Right);
            progressLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-46f, -91f), new Vector2(-92f, 34f));

            var line = UIFactory.Image("Divider", frame, UIFactory.Ember, UIFactory.Divider);
            line.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -137f), new Vector2(980f, 3f));

            conceptTitle = UIFactory.Text("ConceptTitle", frame, Loc.Get("learn.section.concept"), 18f, UIFactory.Ember, TextAlignmentOptions.Left);
            conceptTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -157f), new Vector2(-92f, 26f));
            conceptText = UIFactory.Text("Concept", frame, "", 21f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            conceptText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -188f), new Vector2(-92f, 62f));

            exampleTitle = UIFactory.Text("ExampleTitle", frame, Loc.Get("learn.section.example"), 18f, UIFactory.Ember, TextAlignmentOptions.Left);
            exampleTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -255f), new Vector2(-92f, 26f));
            exampleText = UIFactory.Text("Example", frame, "", 20f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            exampleText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -286f), new Vector2(-92f, 60f));

            var questionTitle = UIFactory.Text("QuestionTitle", frame, Loc.Get("learn.section.question"), 19f, UIFactory.Ember, TextAlignmentOptions.Left);
            questionTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -358f), new Vector2(-92f, 28f));
            promptText = UIFactory.Text("Question", frame, "", 26f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            promptText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -393f), new Vector2(-92f, 100f));

            answerInput = UIFactory.InputField("Answer", frame, Loc.Get("learn.answer.placeholder"), 470f, 58f, 27f);
            answerInput.characterLimit = 24;
            answerInput.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -510f), new Vector2(470f, 58f));

            hintButton = UIFactory.Button("Hint", frame, Loc.Get("learn.hint"), ShowHint, 180f, 54f, 19f);
            hintButton.GetComponent<RectTransform>().Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(548f, -510f), new Vector2(180f, 54f));

            hintText = UIFactory.Text("HintText", frame, "", 18f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            hintText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(46f, -578f), new Vector2(-92f, 48f));

            feedbackText = UIFactory.Text("Feedback", frame, "", 19f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            feedbackText.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(46f, 94f), new Vector2(-92f, 74f));

            checkButton = UIFactory.Button("Check", frame, Loc.Get("learn.check"), CheckAnswer, 250f, 58f, 20f);
            checkButton.GetComponent<RectTransform>().Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-46f, 28f), new Vector2(250f, 58f));

            continueButton = UIFactory.Button("Continue", frame, Loc.Get("learn.continue"), Continue, 250f, 58f, 20f);
            continueButton.GetComponent<RectTransform>().Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-46f, 28f), new Vector2(250f, 58f));
            continueButton.gameObject.SetActive(false);

            root.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDamaged += OnPlayerDamaged;
            GameEvents.OnFireLit += OnFireLit;
            GameEvents.OnItemsCollected += OnItemsCollected;
            GameEvents.OnItemCrafted += OnItemCrafted;
            GameEvents.OnTimeOfDayChanged += OnTimeChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDamaged -= OnPlayerDamaged;
            GameEvents.OnFireLit -= OnFireLit;
            GameEvents.OnItemsCollected -= OnItemsCollected;
            GameEvents.OnItemCrafted -= OnItemCrafted;
            GameEvents.OnTimeOfDayChanged -= OnTimeChanged;
        }

        private void OnPlayerDamaged(float amount, DamageType type)
        {
            if (!CanLearn() || amount <= 0f) return;
            var vitals = player.Vitals.Model;
            if (vitals.IsDead) return;

            float loss = Mathf.Min(amount * vitals.DamageTakenScale, vitals.Health);
            float after = Mathf.Round(vitals.Health * 10f) / 10f;
            float before = Mathf.Round((after + loss) * 10f) / 10f;
            int step = LearnEmberSettings.Progress(LearnTopic.Percentages);
            if (step == 0 && before > 0.1f && loss > 0f)
            {
                double answer = loss / before * 100.0;
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Percentages, Step = 0,
                    Concept = Loc.Get("learn.concept.percentages"),
                    Example = Loc.Get("learn.example.percentages"),
                    Prompt = Loc.Format("learn.percentages.q0", before, after),
                    Hint = Loc.Get("learn.percentages.hint0"),
                    Solution = Loc.Format("learn.percentages.solution0", loss, before, answer),
                    Answer = answer, Tolerance = 0.2
                });
            }
            else if (step == 1)
            {
                double answer = after / VitalsModel.Max * 100.0;
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Percentages, Step = 1,
                    Concept = Loc.Get("learn.concept.percentages"),
                    Example = Loc.Get("learn.example.percentages"),
                    Prompt = Loc.Format("learn.percentages.q1", after, VitalsModel.Max),
                    Hint = Loc.Get("learn.percentages.hint1"),
                    Solution = Loc.Format("learn.percentages.solution1", after, VitalsModel.Max, answer),
                    Answer = answer, Tolerance = 0.2
                });
            }
        }

        private void OnFireLit(Vector3 position)
        {
            if (!CanLearn()) return;
            HeatSource nearest = null;
            float best = float.MaxValue;
            foreach (var source in HeatSource.All)
            {
                if (source == null || !source.IsActive) continue;
                float d = (source.transform.position - position).sqrMagnitude;
                if (d < best) { best = d; nearest = source; }
            }
            if (nearest == null) return;

            float radius = Mathf.Round(nearest.Radius * 10f) / 10f;
            int step = LearnEmberSettings.Progress(LearnTopic.Circles);
            if (step == 0)
            {
                double answer = 2.0 * Math.PI * radius;
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Circles, Step = 0,
                    Concept = Loc.Get("learn.concept.circles"),
                    Example = Loc.Get("learn.example.circles"),
                    Prompt = Loc.Format("learn.circles.q0", radius),
                    Hint = Loc.Get("learn.circles.hint0"),
                    Solution = Loc.Format("learn.circles.solution0", radius, answer),
                    Answer = answer, Tolerance = 0.12
                });
            }
            else if (step == 1)
            {
                double answer = Math.PI * radius * radius;
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Circles, Step = 1,
                    Concept = Loc.Get("learn.concept.circles"),
                    Example = Loc.Get("learn.example.circles"),
                    Prompt = Loc.Format("learn.circles.q1", radius),
                    Hint = Loc.Get("learn.circles.hint1"),
                    Solution = Loc.Format("learn.circles.solution1", radius, answer),
                    Answer = answer, Tolerance = 0.18
                });
            }
            else if (step == 2)
            {
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Circles, Step = 2,
                    Concept = Loc.Get("learn.concept.circles"),
                    Example = Loc.Get("learn.example.circles"),
                    Prompt = Loc.Get("learn.circles.q2"),
                    Hint = Loc.Get("learn.circles.hint2"),
                    Solution = Loc.Get("learn.circles.solution2"),
                    Answer = 4.0, Tolerance = 0.01
                });
            }
            else if (step == 3)
            {
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Circles, Step = 3,
                    Concept = Loc.Get("learn.concept.circles"),
                    Example = Loc.Get("learn.example.circles"),
                    Prompt = Loc.Get("learn.circles.q3"),
                    Hint = Loc.Get("learn.circles.hint3"),
                    Solution = Loc.Get("learn.circles.solution3"),
                    Answer = 2.0, Tolerance = 0.01
                });
            }
        }

        private void OnItemsCollected(string itemId, int count)
        {
            if (!CanLearn() || count <= 0 || player.Bag == null) return;
            gatherRecords.Add(new GatherRecord { ItemId = itemId, Count = count });
            if (gatherRecords.Count > 10) gatherRecords.RemoveAt(0);

            var item = player.Bag.Database != null ? player.Bag.Database.Get(itemId) : null;
            if (item != null && item.fuelMinutes > 0f)
                TryQueueVolumeQuestion(item.displayName);

            TryQueueStatisticsQuestion();
        }

        private void TryQueueVolumeQuestion(string woodName)
        {
            int step = LearnEmberSettings.Progress(LearnTopic.Volumes);
            if (!CanQueue(LearnTopic.Volumes)) return;

            LearnQuestion q = null;
            if (step == 0)
            {
                q = new LearnQuestion
                {
                    Topic = LearnTopic.Volumes, Step = 0,
                    Concept = Loc.Get("learn.concept.volumes"),
                    Example = Loc.Get("learn.example.volumes"),
                    Prompt = Loc.Format("learn.volumes.q0", woodName),
                    Hint = Loc.Get("learn.volumes.hint0"),
                    Solution = Loc.Get("learn.volumes.solution0"),
                    Answer = 157, Tolerance = 0.5
                };
            }
            else if (step == 1)
            {
                q = new LearnQuestion
                {
                    Topic = LearnTopic.Volumes, Step = 1,
                    Concept = Loc.Get("learn.concept.volumes"),
                    Example = Loc.Get("learn.example.volumes"),
                    Prompt = Loc.Format("learn.volumes.q1", woodName),
                    Hint = Loc.Get("learn.volumes.hint1"),
                    Solution = Loc.Get("learn.volumes.solution1"),
                    Answer = 0.157, Tolerance = 0.003
                };
            }
            else if (step == 2)
            {
                q = new LearnQuestion
                {
                    Topic = LearnTopic.Volumes, Step = 2,
                    Concept = Loc.Get("learn.concept.volumes"),
                    Example = Loc.Get("learn.example.volumes"),
                    Prompt = Loc.Format("learn.volumes.q2", woodName),
                    Hint = Loc.Get("learn.volumes.hint2"),
                    Solution = Loc.Get("learn.volumes.solution2"),
                    Answer = 320.28, Tolerance = 0.2
                };
            }
            Enqueue(q);
        }

        private void TryQueueStatisticsQuestion()
        {
            int step = LearnEmberSettings.Progress(LearnTopic.Statistics);
            if (!CanQueue(LearnTopic.Statistics)) return;

            var recent5 = gatherRecords.Skip(Math.Max(0, gatherRecords.Count - 5)).ToList();
            if (step == 0 && gatherRecords.Count >= 3)
            {
                var last3 = gatherRecords.Skip(gatherRecords.Count - 3).Select(x => x.Count).ToArray();
                double mean = last3.Average();
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Statistics, Step = 0,
                    Concept = Loc.Get("learn.concept.statistics"),
                    Example = Loc.Get("learn.example.statistics"),
                    Prompt = Loc.Format("learn.statistics.q0", string.Join(", ", last3)),
                    Hint = Loc.Get("learn.statistics.hint0"),
                    Solution = Loc.Format("learn.statistics.solution0", last3.Sum(), last3.Length, mean),
                    Answer = mean, Tolerance = 0.05
                });
            }
            else if (step == 1 && gatherRecords.Count >= 5)
            {
                int[] values = recent5.Select(x => x.Count).OrderBy(x => x).ToArray();
                double median = values[2];
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Statistics, Step = 1,
                    Concept = Loc.Get("learn.concept.statistics"),
                    Example = Loc.Get("learn.example.statistics"),
                    Prompt = Loc.Format("learn.statistics.q1", string.Join(", ", values)),
                    Hint = Loc.Get("learn.statistics.hint1"),
                    Solution = Loc.Format("learn.statistics.solution1", values[2]),
                    Answer = median, Tolerance = 0.01
                });
            }
            else if ((step == 2 || step == 3 || step == 4) && gatherRecords.Count >= 5)
            {
                var groups = recent5.GroupBy(x => x.ItemId).OrderByDescending(g => g.Count()).ToList();
                if (groups.Count == 0 || (groups.Count > 1 && groups[0].Count() == groups[1].Count())) return;
                string mostCommonId = groups[0].Key;
                int frequency = groups[0].Count();
                var item = player.Bag.Database != null ? player.Bag.Database.Get(mostCommonId) : null;
                string itemName = item != null ? item.displayName : mostCommonId;
                if (step == 2)
                {
                    Enqueue(new LearnQuestion
                    {
                        Topic = LearnTopic.Statistics, Step = 2,
                        Concept = Loc.Get("learn.concept.statistics"),
                        Example = Loc.Get("learn.example.statistics"),
                        Prompt = Loc.Format("learn.statistics.q2", itemName),
                        Hint = Loc.Get("learn.statistics.hint2"),
                        Solution = Loc.Format("learn.statistics.solution2", frequency),
                        Answer = frequency, Tolerance = 0.01
                    });
                }
                else if (step == 3)
                {
                    double percentage = frequency / 5.0 * 100.0;
                    Enqueue(new LearnQuestion
                    {
                        Topic = LearnTopic.Statistics, Step = 3,
                        Concept = Loc.Get("learn.concept.statistics"),
                        Example = Loc.Get("learn.example.statistics"),
                        Prompt = Loc.Format("learn.statistics.q3", itemName, frequency),
                        Hint = Loc.Get("learn.statistics.hint3"),
                        Solution = Loc.Format("learn.statistics.solution3", frequency, percentage),
                        Answer = percentage, Tolerance = 0.1
                    });
                }
                else
                {
                    var names = recent5.Select(record =>
                    {
                        var picked = player.Bag.Database != null ? player.Bag.Database.Get(record.ItemId) : null;
                        return picked != null ? picked.displayName : record.ItemId;
                    }).ToArray();
                    Enqueue(new LearnQuestion
                    {
                        Topic = LearnTopic.Statistics, Step = 4,
                        Concept = Loc.Get("learn.concept.statistics"),
                        Example = Loc.Get("learn.example.statistics"),
                        Prompt = Loc.Format("learn.statistics.q4", string.Join(", ", names)),
                        Hint = Loc.Get("learn.statistics.hint4"),
                        Solution = Loc.Format("learn.statistics.solution4", itemName, frequency),
                        TextAnswer = itemName
                    });
                }
            }
        }

        private void OnItemCrafted(string outputId)
        {
            if (!CanLearn() || player.Bag == null || player.Bag.Database == null) return;
            var recipe = player.Bag.Database.recipes.Find(r => r != null &&
                ((r.output != null && r.output.id == outputId) || r.id == outputId));
            if (recipe == null || recipe.ingredients == null || recipe.ingredients.Count == 0) return;
            var ingredient = recipe.ingredients[0];
            if (ingredient.item == null || ingredient.count <= 0) return;

            int step = LearnEmberSettings.Progress(LearnTopic.Equations);
            if (!CanQueue(LearnTopic.Equations)) return;
            int remaining = player.Bag.Inventory.Count(ingredient.item);
            int required = ingredient.count;
            string itemName = ingredient.item.displayName;
            string resultName = recipe.output != null ? recipe.output.displayName : recipe.displayName;
            LearnQuestion q = null;

            if (step == 0)
            {
                int before = remaining + required;
                q = new LearnQuestion
                {
                    Topic = LearnTopic.Equations, Step = 0,
                    Concept = Loc.Get("learn.concept.equations"),
                    Example = Loc.Get("learn.example.equations"),
                    Prompt = Loc.Format("learn.equations.q0", resultName, required, itemName),
                    Hint = Loc.Format("learn.equations.hint0", required),
                    Solution = Loc.Format("learn.equations.solution0", required, required * 2, itemName),
                    Answer = required * 2, Tolerance = 0.01
                };
            }
            else if (step == 1)
            {
                int total = required * 3;
                q = new LearnQuestion
                {
                    Topic = LearnTopic.Equations, Step = 1,
                    Concept = Loc.Get("learn.concept.equations"),
                    Example = Loc.Get("learn.example.equations"),
                    Prompt = Loc.Format("learn.equations.q1", resultName, required, itemName),
                    Hint = Loc.Get("learn.equations.hint1"),
                    Solution = Loc.Format("learn.equations.solution1", required, total),
                    Answer = total, Tolerance = 0.01
                };
            }
            else if (step == 2)
            {
                int remaining = player.Bag.Inventory.Count(ingredient.item);
                int target = required * 5;
                int more = Math.Max(0, target - remaining);
                q = new LearnQuestion
                {
                    Topic = LearnTopic.Equations, Step = 2,
                    Concept = Loc.Get("learn.concept.equations"),
                    Example = Loc.Get("learn.example.equations"),
                    Prompt = Loc.Format("learn.equations.q2", itemName, remaining, target),
                    Hint = Loc.Format("learn.equations.hint2", remaining, target),
                    Solution = Loc.Format("learn.equations.solution2", more, remaining, target),
                    Answer = more, Tolerance = 0.01
                };
            }
            Enqueue(q);
        }

        private void OnTimeChanged(float hour, int day)
        {
            if (!CanLearn() || !LearnEmberSettings.TopicEnabled(LearnTopic.Functions) ||
                LearnEmberSettings.Progress(LearnTopic.Functions) >= LearnEmberSettings.LessonCount(LearnTopic.Functions))
                return;

            int totalHour = Mathf.FloorToInt((float)GameClock.TotalHours);
            if (totalHour == lastHungerHour || totalHour < 0) return;
            lastHungerHour = totalHour;
            hungerSamples.Add(new HungerSample { Hour = totalHour, Hunger = player.Vitals.Model.Hunger });
            if (hungerSamples.Count > 6) hungerSamples.RemoveAt(0);

            int step = LearnEmberSettings.Progress(LearnTopic.Functions);
            if (!CanQueue(LearnTopic.Functions)) return;
            if (step == 0 && hungerSamples.Count >= 2)
            {
                var a = hungerSamples[hungerSamples.Count - 2];
                var b = hungerSamples[hungerSamples.Count - 1];
                int hours = Math.Max(1, b.Hour - a.Hour);
                double rate = Math.Abs(a.Hunger - b.Hunger) / hours;
                string direction = b.Hunger <= a.Hunger ? Loc.Get("learn.functions.down") : Loc.Get("learn.functions.up");
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Functions, Step = 0,
                    Concept = Loc.Get("learn.concept.functions"),
                    Example = Loc.Get("learn.example.functions"),
                    Prompt = Loc.Format("learn.functions.q0", a.Hour, a.Hunger, b.Hour, b.Hunger, direction, hours),
                    Hint = Loc.Get("learn.functions.hint0"),
                    Solution = Loc.Format("learn.functions.solution0", Math.Abs(a.Hunger - b.Hunger), hours, rate),
                    Answer = rate, Tolerance = 0.15
                });
            }
            else if (step == 1 && hungerSamples.Count >= 3)
            {
                var a = hungerSamples[hungerSamples.Count - 2];
                var b = hungerSamples[hungerSamples.Count - 1];
                int hours = Math.Max(1, b.Hour - a.Hour);
                double rate = (b.Hunger - a.Hunger) / hours;
                double projected = Math.Max(0.0, Math.Min(VitalsModel.Max, b.Hunger + rate * 2.0));
                Enqueue(new LearnQuestion
                {
                    Topic = LearnTopic.Functions, Step = 1,
                    Concept = Loc.Get("learn.concept.functions"),
                    Example = Loc.Get("learn.example.functions"),
                    Prompt = Loc.Format("learn.functions.q1", b.Hour, b.Hunger, rate, projected),
                    Hint = Loc.Get("learn.functions.hint1"),
                    Solution = Loc.Format("learn.functions.solution1", b.Hunger, rate, projected),
                    Answer = projected, Tolerance = 0.2
                });
            }
        }

        private bool CanLearn()
        {
            if (!LearnEmberSettings.Enabled) return false;
            if (player == null) player = PlayerContext.Local;
            return player != null && !player.Vitals.IsDead;
        }

        private static bool CanQueue(LearnTopic topic)
        {
            return LearnEmberSettings.Enabled && LearnEmberSettings.TopicEnabled(topic) &&
                   LearnEmberSettings.Progress(topic) < LearnEmberSettings.LessonCount(topic);
        }

        private void Enqueue(LearnQuestion question)
        {
            if (question == null || !CanQueue(question.Topic) || queuedTopics.Contains(question.Topic)) return;
            queuedTopics.Add(question.Topic);
            queued.Enqueue(question);
            if (current == null) ShowNextQuestion();
        }

        private void ShowNextQuestion()
        {
            if (queued.Count == 0) { CloseQuestion(); return; }
            current = queued.Dequeue();
            wrongAttempts = 0;
            completed = false;
            answerInput.SetTextWithoutNotify("");
            hintText.text = "";
            feedbackText.text = "";

            var depth = LearnEmberSettings.Depth;
            topicLabel.text = Loc.Get(LearnEmberSettings.TopicLocalizationKey(current.Topic));
            progressLabel.text = Loc.Format("learn.progress", current.Step + 1,
                LearnEmberSettings.LessonCount(current.Topic),
                LearnEmberSettings.Progress(current.Topic));

            bool showConcept = depth != LearnDepth.GameFocused;
            bool showExample = depth == LearnDepth.DeepStudy;
            conceptTitle.gameObject.SetActive(showConcept);
            conceptText.gameObject.SetActive(showConcept);
            exampleTitle.gameObject.SetActive(showExample);
            exampleText.gameObject.SetActive(showExample);
            frameForTextHeight(showConcept, showExample);
            conceptText.text = current.Concept;
            exampleText.text = current.Example;
            promptText.text = current.Prompt;

            checkButton.gameObject.SetActive(true);
            continueButton.gameObject.SetActive(false);
            hintButton.gameObject.SetActive(true);
            root.gameObject.SetActive(true);

            var gm = GameManager.Instance;
            if (gm != null) gm.SetPaused(true);
            if (player != null) player.InputBlocked = true;
            answerInput.ActivateInputField();
            answerInput.Select();
        }

        // Keep the question card balanced when the less detailed learning styles hide lesson sections.
        private void frameForTextHeight(bool showConcept, bool showExample)
        {
            if (!showConcept)
            {
                conceptText.rectTransform.sizeDelta = new Vector2(-92f, 0f);
                promptText.rectTransform.anchoredPosition = new Vector2(46f, -190f);
                promptText.rectTransform.sizeDelta = new Vector2(-92f, 260f);
                answerInput.rectTransform.anchoredPosition = new Vector2(46f, -465f);
                hintButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(548f, -465f);
                hintText.rectTransform.anchoredPosition = new Vector2(46f, -533f);
            }
            else
            {
                conceptText.rectTransform.sizeDelta = new Vector2(-92f, 62f);
                promptText.rectTransform.anchoredPosition = new Vector2(46f, showExample ? -393f : -292f);
                promptText.rectTransform.sizeDelta = new Vector2(-92f, showExample ? 100f : 165f);
                answerInput.rectTransform.anchoredPosition = new Vector2(46f, showExample ? -510f : -472f);
                hintButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(548f, showExample ? -510f : -472f);
                hintText.rectTransform.anchoredPosition = new Vector2(46f, showExample ? -578f : -540f);
            }
            exampleText.gameObject.SetActive(showExample);
        }

        private void ShowHint()
        {
            if (current == null || completed) return;
            hintText.text = current.Hint;
            wrongAttempts++;
        }

        private void CheckAnswer()
        {
            if (current == null || completed) return;
            string raw = (answerInput.text ?? "").Trim().Replace(',', '.');
            bool correct;
            if (current.TextAnswer != null)
            {
                correct = string.Equals(raw, current.TextAnswer, StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double answer))
                {
                    feedbackText.text = Loc.Get("learn.feedback.invalid");
                    return;
                }
                correct = Math.Abs(answer - current.Answer) <= current.Tolerance;
            }

            if (correct)
            {
                completed = true;
                LearnEmberSettings.SetProgress(current.Topic, current.Step + 1);
                feedbackText.text = Loc.Format("learn.feedback.correct", current.Solution);
                checkButton.gameObject.SetActive(false);
                continueButton.gameObject.SetActive(true);
                hintButton.gameObject.SetActive(false);
            }
            else
            {
                wrongAttempts++;
                feedbackText.text = wrongAttempts >= 2
                    ? Loc.Format("learn.feedback.wrong.hint", current.Hint)
                    : Loc.Get("learn.feedback.wrong");
            }
        }

        private void Continue()
        {
            if (!completed) return;
            queuedTopics.Remove(current.Topic);
            current = null;
            if (queued.Count > 0) ShowNextQuestion();
            else CloseQuestion();
        }

        private void CloseQuestion()
        {
            current = null;
            root.gameObject.SetActive(false);
            if (player != null) player.InputBlocked = false;
            var gm = GameManager.Instance;
            if (gm != null) gm.SetPaused(false);
        }
    }
}

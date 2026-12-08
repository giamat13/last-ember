using System;
using System.Collections.Generic;
using LastEmber.UI;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class LearnEmberTests
    {
        [Test]
        public void EveryVariantMakesAFiniteDistinctQuestion()
        {
            foreach (var topic in LearnEmberPanel.LoadCatalog().topics)
            {
                int count = LearnEmberQuestionGenerator.VariantCount(topic.generator);
                Assert.Greater(count, 10, topic.id);
                var shapes = new HashSet<string>();
                for (int v = 0; v < count; v++)
                    for (int run = 0; run < 200; run++)
                    {
                        var q = LearnEmberQuestionGenerator.Generate(topic.generator, v);
                        string where = topic.id + " " + v + ": " + q.prompt;
                        Assert.IsFalse(float.IsNaN(q.answer) || float.IsInfinity(q.answer), where);
                        Assert.GreaterOrEqual(q.answer, 0f, where);
                        Assert.IsNotEmpty(q.explanation, where);
                        // Digits differ per run; the wording identifies the pattern.
                        shapes.Add(System.Text.RegularExpressions.Regex.Replace(q.prompt, @"[\d.]+", "#"));
                    }
                Assert.GreaterOrEqual(shapes.Count, count - 1, topic.id);
            }
        }

        [Test]
        public void GameQuestionsUseTheRealData()
        {
            var world = new LearnEmberGameQuestions.World
            {
                items = UnityEditor.AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset"),
                survival = UnityEditor.AssetDatabase.LoadAssetAtPath<LastEmber.Survival.SurvivalSettings>("Assets/_Game/Data/Settings/SurvivalSettings.asset"),
                health = 80, hunger = 60, thirst = 50, bagKg = 4.5f, bagMaxKg = 20, day = 3
            };
            foreach (var topic in LearnEmberPanel.LoadCatalog().topics)
                for (int v = 0; v < LearnEmberGameQuestions.PerTopic; v++)
                    for (int run = 0; run < 100; run++)
                    {
                        var q = LearnEmberGameQuestions.Generate(topic.generator, v, world);
                        Assert.IsFalse(float.IsNaN(q.answer) || float.IsInfinity(q.answer), q.prompt);
                        Assert.GreaterOrEqual(q.answer, 0f, q.prompt);
                    }
        }

        [Test]
        public void MistakesComeBackMoreThanNewOrMastered()
        {
            Assert.Greater(LearnEmberMemory.Weight(1, true), LearnEmberMemory.Weight(0, false));
            Assert.Greater(LearnEmberMemory.Weight(0, false), LearnEmberMemory.Weight(0, true));
        }

        [Test]
        public void DiagnosesCommonMistakes()
        {
            double answer = 3.14 * 100;
            Assert.AreEqual("learn.why.pi", LearnEmberMemory.Diagnose(Math.PI * 100, answer, true));
            Assert.AreEqual("learn.why.half", LearnEmberMemory.Diagnose(answer * 2, answer, true));
            Assert.AreEqual("learn.why.radius", LearnEmberMemory.Diagnose(answer * 4, answer, true));
            Assert.IsNull(LearnEmberMemory.Diagnose(7, answer, true));
        }
    }
}

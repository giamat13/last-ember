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

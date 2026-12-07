using LastEmber.UI;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class LearnEmberSettingsTests
    {
        [SetUp]
        public void SetUp()
        {
            ClearLearnEmberPreferences();
        }

        [TearDown]
        public void TearDown()
        {
            ClearLearnEmberPreferences();
        }

        [Test]
        public void LearningIsOffByDefault()
        {
            Assert.IsFalse(LearnEmberSettings.Enabled);
        }

        [Test]
        public void DeepStudyIsTheDefaultLearningDepth()
        {
            Assert.AreEqual(LearnDepth.DeepStudy, LearnEmberSettings.Depth);
        }

        [Test]
        public void TopicsAreIndividuallyEnabledByDefault()
        {
            for (int i = 0; i < 6; i++)
                Assert.IsTrue(LearnEmberSettings.TopicEnabled((LearnTopic)i));
        }

        [Test]
        public void TopicSwitchesAreIndependent()
        {
            LearnEmberSettings.SetTopicEnabled(LearnTopic.Circles, false);

            Assert.IsTrue(LearnEmberSettings.TopicEnabled(LearnTopic.Percentages));
            Assert.IsFalse(LearnEmberSettings.TopicEnabled(LearnTopic.Circles));
            Assert.IsTrue(LearnEmberSettings.TopicEnabled(LearnTopic.Volumes));
        }

        [TestCase(LearnTopic.Percentages, 2)]
        [TestCase(LearnTopic.Circles, 4)]
        [TestCase(LearnTopic.Volumes, 3)]
        [TestCase(LearnTopic.Statistics, 5)]
        [TestCase(LearnTopic.Equations, 3)]
        [TestCase(LearnTopic.Functions, 2)]
        public void LessonSequenceHasAnExpectedFixedLength(LearnTopic topic, int expected)
        {
            Assert.AreEqual(expected, LearnEmberSettings.LessonCount(topic));
        }

        [Test]
        public void LessonProgressIsStoredPerTopic()
        {
            LearnEmberSettings.SetProgress(LearnTopic.Equations, 2);

            Assert.AreEqual(2, LearnEmberSettings.Progress(LearnTopic.Equations));
            Assert.AreEqual(0, LearnEmberSettings.Progress(LearnTopic.Functions));
        }

        [Test]
        public void LearningDepthCannotLeaveItsSupportedRange()
        {
            LearnEmberSettings.Depth = (LearnDepth)99;

            Assert.AreEqual(LearnDepth.GameFocused, LearnEmberSettings.Depth);
        }

        private static void ClearLearnEmberPreferences()
        {
            PlayerPrefs.DeleteKey("le.learn.enabled");
            PlayerPrefs.DeleteKey("le.learn.depth");
            foreach (LearnTopic topic in System.Enum.GetValues(typeof(LearnTopic)))
            {
                PlayerPrefs.DeleteKey("le.learn.topic." + topic);
                PlayerPrefs.DeleteKey("le.learn.progress." + topic);
            }
        }
    }
}

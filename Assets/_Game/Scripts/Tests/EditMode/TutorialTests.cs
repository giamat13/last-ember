using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class TutorialTests
    {
        [Test]
        public void SavedStepSurvivesAnAddedStep()
        {
            var ids = new[] { "a", "new", "b" };
            Assert.AreEqual(2, TutorialModel.SavedStep(ids, "b", 0, 1));
            Assert.AreEqual(2, TutorialModel.SavedStep(ids, null, 1, 1));
            Assert.AreEqual(0, TutorialModel.SavedStep(ids, "", 0, 1));
            Assert.AreEqual(TutorialModel.Off, TutorialModel.SavedStep(ids, "", TutorialModel.Off, 1));
        }

        [Test]
        public void StartsOffAndBeginsAtTheFirstStep()
        {
            var t = new TutorialModel(3);
            Assert.IsFalse(t.Active);
            t.Begin();
            Assert.IsTrue(t.Active);
            Assert.AreEqual(0, t.Step);
        }

        [Test]
        public void PastTheLastStepTheGuideIsOver()
        {
            var t = new TutorialModel(2);
            t.Begin();
            t.Next();
            Assert.IsTrue(t.IsLast);
            t.Next();
            Assert.IsFalse(t.Active);
            t.Next(); // a finished guide does not start again by itself
            Assert.IsFalse(t.Active);
        }

        [Test]
        public void EndingSkipsTheRest()
        {
            var t = new TutorialModel(5);
            t.Begin();
            t.Next();
            t.End();
            Assert.AreEqual(TutorialModel.Off, t.Step);
        }

        [Test]
        public void RestoreKeepsTheStepAndTreatsBadValuesAsOff()
        {
            var t = new TutorialModel(4);
            t.Restore(2);
            Assert.AreEqual(2, t.Step);
            t.Restore(TutorialModel.Off);
            Assert.IsFalse(t.Active);
            t.Restore(99); // a save from a version with more steps
            Assert.IsFalse(t.Active);
        }

        [Test]
        public void StepTimeResetsOnEveryNewStep()
        {
            var t = new TutorialModel(3);
            t.Tick(5f); // off: no time counts
            Assert.AreEqual(0f, t.StepSeconds);
            t.Begin();
            t.Tick(2f);
            Assert.AreEqual(2f, t.StepSeconds);
            t.Next();
            Assert.AreEqual(0f, t.StepSeconds);
        }

        [Test]
        public void OldSavesHaveTheGuideOff()
        {
            // a save written before the guide existed has no tutorialStep field
            var player = JsonUtility.FromJson<PlayerSave>("{\"hunger\":50}");
            Assert.AreEqual(TutorialModel.Off, player.tutorialStep);
            Assert.IsFalse(player.tutorialTips);
            Assert.IsNotNull(player.tutorialSeen);
            Assert.AreEqual(0, player.tutorialSeen.Count);
            var saved = new PlayerSave { tutorialStep = 4, tutorialTips = true };
            saved.tutorialSeen.Add("cold");
            var round = JsonUtility.FromJson<PlayerSave>(JsonUtility.ToJson(saved));
            Assert.AreEqual(4, round.tutorialStep);
            Assert.IsTrue(round.tutorialTips);
            CollectionAssert.AreEqual(new[] { "cold" }, round.tutorialSeen);
        }
    }
}

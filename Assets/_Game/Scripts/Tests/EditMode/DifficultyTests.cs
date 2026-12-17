using NUnit.Framework;
using LastEmber.Core;

namespace LastEmber.Tests
{
    public class DifficultyTests
    {
        [Test]
        public void Normal_ChangesNothing()
        {
            var n = Difficulties.Get(Difficulty.Normal);
            Assert.AreEqual(1f, n.hunger * n.coldLoss * n.damageTaken * n.heal * n.restDrain * n.staminaDrain);
            Assert.IsFalse(n.oneLife);
        }

        [Test]
        public void OldOrUnknownSave_IsNormal()
        {
            Assert.AreEqual(Difficulty.Normal, Difficulties.Parse(null));
            Assert.AreEqual(Difficulty.Normal, Difficulties.Parse(""));
            Assert.AreEqual(Difficulty.Normal, Difficulties.Parse("Nightmare"));
            Assert.AreEqual(Difficulty.Hard, Difficulties.Parse("Hard"));
        }

        [Test]
        public void OnlyTrueSurvival_HasOneLife()
        {
            foreach (var l in Difficulties.All) Assert.AreEqual(l.difficulty == Difficulty.TrueSurvival, l.oneLife);
        }

        [Test]
        public void HarderLevels_HurtMore()
        {
            Assert.Less(Difficulties.Get(Difficulty.Easy).damageTaken, 1f);
            Assert.Greater(Difficulties.Get(Difficulty.Hard).damageTaken, 1f);
        }
    }
}

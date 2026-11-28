using LastEmber.Core;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class GameSessionTests
    {
        [Test]
        public void EmptyTextMeansRandomWorld()
        {
            Assert.AreEqual(0, GameSession.SeedFromText(""));
            Assert.AreEqual(0, GameSession.SeedFromText("   "));
            Assert.AreEqual(0, GameSession.SeedFromText(null));
        }

        [TestCase("12345", 12345)]
        [TestCase("  42  ", 42)]
        [TestCase("-7", -7)]
        public void WholeNumberIsUsedAsIs(string text, int expected)
        {
            Assert.AreEqual(expected, GameSession.SeedFromText(text));
        }

        [Test]
        public void SameTextAlwaysGivesSameSeed()
        {
            Assert.AreEqual(GameSession.SeedFromText("Mammoth valley"), GameSession.SeedFromText("Mammoth valley"));
        }

        [Test]
        public void DifferentTextGivesDifferentSeed()
        {
            Assert.AreNotEqual(GameSession.SeedFromText("Mammoth"), GameSession.SeedFromText("Bear"));
        }

        [TestCase("0")]
        [TestCase("a")]
        [TestCase("Mammoth valley")]
        public void TypedSeedIsNeverZero(string text)
        {
            Assert.AreNotEqual(0, GameSession.SeedFromText(text));
        }
    }
}

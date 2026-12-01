using NUnit.Framework;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class NettleGrowthTests
    {
        // Game time: day 0 is in summer (offset 10 with 6-day seasons), so hours = (dayOfYear - 10) * 24 for a given day of the year.
        private static double Hour(double dayOfYear) => (dayOfYear - 10.0) * 24.0;

        private static NettleGrowth.State At(double dayOfYear) => NettleGrowth.Sample(Hour(dayOfYear) + (dayOfYear < 10 ? 24.0 * 24.0 : 0), 6, 10);

        [Test]
        public void SummerIsFullGreenAndNoDryStems()
        {
            var s = At(9); // mid summer
            Assert.AreEqual(1f, s.green, 0.001f);
            Assert.AreEqual(0f, s.dry, 0.001f);
        }

        [Test]
        public void WinterHasDryStemsAndNoGreen()
        {
            var s = At(20);
            Assert.AreEqual(0f, s.green, 0.001f);
            Assert.AreEqual(1f, s.dry, 0.001f);
        }

        [Test]
        public void GreenFadesInAutumnAndDoesNotJumpBetweenDays()
        {
            float prev = At(10).green;
            for (double day = 10.0; day < 24.0; day += 0.25)
            {
                float now = At(day + 0.25).green;
                Assert.LessOrEqual(System.Math.Abs(now - prev), 0.05f, $"green jumped at day {day}");
                prev = now;
            }
        }

        [Test]
        public void DryStemsStayThroughWinterAndFadeOutInSpring()
        {
            Assert.AreEqual(1f, At(22).dry, 0.001f);
            Assert.AreEqual(1f, At(1.5).dry, 0.001f);
            Assert.Less(At(4).dry, 1f);
            Assert.AreEqual(0f, At(6.5).dry, 0.001f);
        }

        [Test]
        public void SpringSproutGrowsSlowly()
        {
            // a full sprout takes about six days: day 21 is partly grown, day 2 is full
            float early = At(21).green;
            Assert.Greater(early, 0f);
            Assert.Less(early, 0.6f);
            Assert.AreEqual(1f, At(2.5).green, 0.001f);
        }

        [Test]
        public void WorksForTheSameDayEveryYear()
        {
            var a = NettleGrowth.Sample(Hour(5), 6, 10);
            var b = NettleGrowth.Sample(Hour(5) + 24.0 * 24.0, 6, 10);
            Assert.AreEqual(a.green, b.green, 0.001f);
            Assert.AreEqual(a.dry, b.dry, 0.001f);
        }
    }
}

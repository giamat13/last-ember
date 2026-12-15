using NUnit.Framework;
using LastEmber.UI;

namespace LastEmber.Tests
{
    public class AutoUpdateTests
    {
        [TestCase("v0.3.1", "0.3.0", true)]
        [TestCase("v0.3.1.1", "0.3.1", true)]
        [TestCase("v0.3.1.2", "0.3.1.1", true)]
        [TestCase("v0.3.2", "0.3.1.5", true)]
        [TestCase("v0.3.1.1", "0.3.1.1", false)]
        [TestCase("v0.10.0", "0.9.0", true)]
        [TestCase("v0.3.0", "0.3.0", false)]
        [TestCase("v0.2.2", "0.3.0", false)]
        [TestCase("v0.2-prototype-x", "0.3.0", false)]
        [TestCase(null, "0.3.0", false)]
        public void IsNewer(string tag, string current, bool expected) =>
            Assert.AreEqual(expected, AutoUpdate.IsNewer(tag, current));
    }
}

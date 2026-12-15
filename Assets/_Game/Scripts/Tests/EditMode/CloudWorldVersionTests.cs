using LastEmber.Net;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class CloudWorldVersionTests
    {
        [Test] public void NewerOfKeepsTheLater() => Assert.AreEqual("0.4.2", CloudWorlds.NewerOf("0.4.1", "0.4.2"));
        [Test] public void NewerOfNeverGoesDown() => Assert.AreEqual("0.4.2", CloudWorlds.NewerOf("0.4.2", "0.4.1"));
        [Test] public void OldWorldWithoutVersionTakesCurrent() => Assert.AreEqual("0.4.1", CloudWorlds.NewerOf(null, "0.4.1"));
        [Test] public void StrongerComputerWaitsLess() =>
            Assert.Less(CloudWorlds.TakeoverDelayMs(80f), CloudWorlds.TakeoverDelayMs(15f));
    }
}

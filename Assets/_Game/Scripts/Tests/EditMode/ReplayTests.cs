using NUnit.Framework;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.Tests
{
    public class ReplayTests
    {
        [Test]
        public void KeyLineIsOneLineHoldingASaveTheGameCanRead()
        {
            var line = ReplayRecorder.KeyLine(1.5f, new SaveData { seed = 5 });
            StringAssert.StartsWith("{\"type\":\"key\",\"name\":\"world\",\"t\":1.5,\"data\":{", line);
            StringAssert.DoesNotContain("\n", line);
            int from = line.IndexOf("\"data\":") + 7;
            Assert.AreEqual(SaveResult.Ok, SaveStore.Parse(line.Substring(from, line.Length - from - 1), out var read));
            Assert.AreEqual(5, read.seed);
        }
    }
}

using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class PaintingTests
    {
        private static Painting Get(string id) => System.Array.Find(Paintings.All, p => p.Id == id);

        [Test]
        public void OldSaveGetsWhatItsStatisticsShow()
        {
            // a save from before #77: none of the new fields
            var s = JsonUtility.FromJson<PlayerStats>("{\"joined\":1,\"kills\":[{\"id\":\"mammoth\",\"count\":1}]}");
            Assert.IsTrue(Paintings.IsEarned(Get("mammoth"), s));
            Assert.IsTrue(Paintings.IsEarned(Get("tribe"), s));
            Assert.IsFalse(Paintings.IsEarned(Get("winter"), s));
            Assert.IsFalse(Paintings.IsEarned(Get("wolf"), s));
            s.painted.Add("wolf");
            Assert.IsTrue(Paintings.IsEarned(Get("wolf"), s));
        }
    }
}

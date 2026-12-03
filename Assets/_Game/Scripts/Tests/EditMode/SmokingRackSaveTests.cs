using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class SmokingRackSaveTests
    {
        [Test]
        public void OldStructureSaveLoadsWithEmptyRack()
        {
            var s = JsonUtility.FromJson<StructureSave>("{\"recipe\":\"campfire\",\"lit\":true,\"fuelMinutes\":30}");
            Assert.IsNotNull(s.hung);
            Assert.AreEqual(0, s.hung.Count);
            Assert.IsTrue(s.lit);
        }

        [Test]
        public void RackContentsRoundTrip()
        {
            var s = new StructureSave { recipe = "smoking_rack" };
            s.hung.Add("fish_salmon"); s.hungHours.Add(3.5f);
            var back = JsonUtility.FromJson<StructureSave>(JsonUtility.ToJson(s));
            Assert.AreEqual("fish_salmon", back.hung[0]);
            Assert.AreEqual(3.5f, back.hungHours[0]);
        }
    }
}

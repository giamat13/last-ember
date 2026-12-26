using LastEmber.AI;
using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class TrustTests
    {
        [Test]
        public void CloseOnesHoldOutLonger()
        {
            var s = ScriptableObject.CreateInstance<TribeSettings>();
            var p = new PersonSave();
            Assert.AreEqual(s.leaveAfterHours, PersonNeeds.Patience(p, s), 0.01f); // old saves: no trust, as before
            p.trust = 100f;
            Assert.AreEqual(s.leaveAfterHours * (1f + s.trustPatience), PersonNeeds.Patience(p, s), 0.01f);
            Object.DestroyImmediate(s);
        }
    }
}

using NUnit.Framework;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class NettleHandlingTests
    {
        [Test]
        public void BareHandsTakeNettleDamage()
        {
            var nettle = ScriptableObject.CreateInstance<ItemDefinition>();
            nettle.handDamageOnGather = 4f;
            Assert.AreEqual(4f, NettleHandling.GatherDamage(nettle, null));
            Object.DestroyImmediate(nettle);
        }

        [Test]
        public void ProtectiveHeldItemStopsNettleDamage()
        {
            var nettle = ScriptableObject.CreateInstance<ItemDefinition>();
            var gloves = ScriptableObject.CreateInstance<ItemDefinition>();
            nettle.handDamageOnGather = 4f;
            gloves.protectsHands = true;
            Assert.AreEqual(0f, NettleHandling.GatherDamage(nettle, gloves));
            Object.DestroyImmediate(nettle);
            Object.DestroyImmediate(gloves);
        }

        [Test]
        public void DryNettleStemsCauseNoSting()
        {
            var dryStems = ScriptableObject.CreateInstance<ItemDefinition>();
            Assert.AreEqual(0f, NettleHandling.GatherDamage(dryStems, null));
            Object.DestroyImmediate(dryStems);
        }
    }
}

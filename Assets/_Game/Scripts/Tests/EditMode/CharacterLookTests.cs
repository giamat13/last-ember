using LastEmber.Core;
using LastEmber.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class CharacterLookTests
    {
        [Test]
        public void OldSave_WithoutNewFields_GetsAverageHead()
        {
            var look = JsonUtility.FromJson<CharacterLook>("{\"female\":true,\"weight\":0.8,\"hair\":2}");
            Assert.IsTrue(look.female);
            Assert.AreEqual(0.8f, look.weight, 1e-4f);
            Assert.AreEqual(0.5f, look.headSize, 1e-4f);
            Assert.AreEqual(0, look.eyes);
        }

        [Test]
        public void ShapeStrength_UnlistedShapesStayAsModelled()
        {
            var art = ScriptableObject.CreateInstance<CharacterArt>();
            Assert.AreEqual(1f, art.StrengthOf("NoSuchShape"));
            Assert.Greater(art.StrengthOf("Heavy"), 1f);
            Object.DestroyImmediate(art);
        }
    }
}

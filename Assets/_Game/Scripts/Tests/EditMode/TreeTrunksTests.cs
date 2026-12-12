using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class TreeTrunksTests
    {
        private static readonly TreeInstance[] Trees =
        {
            new TreeInstance { position = new Vector3(0.25f, 0f, 0.25f), widthScale = 1f, prototypeIndex = 0 },
            new TreeInstance { position = new Vector3(0.75f, 0f, 0.75f), widthScale = 2f, prototypeIndex = 0 },
        };
        private static readonly float[] Radii = { 0.3f };
        private static readonly Vector3 Origin = new Vector3(100f, 0f, 200f);

        private static int At(float x, float z) =>
            TreeTrunks.IndexAt(Trees, Origin, 100f, Radii, new Vector3(x, 1f, z), 0.25f);

        [Test]
        public void PointOnATrunkFindsThatTree()
        {
            Assert.AreEqual(0, At(125.3f, 225f));
            Assert.AreEqual(1, At(175f, 275.6f)); // the wider tree
        }

        [Test]
        public void PointAwayFromEveryTrunkFindsNone() => Assert.AreEqual(-1, At(126f, 225f));

        [Test]
        public void AnAxeIsThrownOnlyByAMaster()
        {
            var axe = ScriptableObject.CreateInstance<LastEmber.Crafting.ItemDefinition>();
            axe.throwableWhenMastered = true;
            Assert.IsFalse(axe.CanThrow(0.99f));
            Assert.IsTrue(axe.CanThrow(1f));
            Object.DestroyImmediate(axe);
        }

        [Test]
        public void AFelledTreeIsNoLongerFound()
        {
            var trees = new[] { new TreeInstance { position = new Vector3(0.5f, 0f, 0.5f), widthScale = 1f, prototypeIndex = 0 } };
            var point = new Vector3(5.2f, 1f, 5f);
            Assert.AreEqual(0, TreeTrunks.IndexAt(trees, Vector3.zero, 10f, new[] { 0.2f }, point, 0.25f));
            Assert.AreEqual(-1, TreeTrunks.IndexAt(trees, Vector3.zero, 10f, new[] { 0.2f }, point, 0.25f, new System.Collections.Generic.HashSet<int> { 0 }));
        }

        [Test]
        public void BranchCountStaysInRangeAndIsRepeatable()
        {
            bool varies = false;
            int first = TreeTrunks.BranchCount(7, new Vector2Int(-3, 4), 0, 1, 3);
            for (int i = 0; i < 50; i++)
            {
                int n = TreeTrunks.BranchCount(7, new Vector2Int(-3, 4), i, 1, 3);
                Assert.That(n, Is.InRange(1, 3));
                Assert.AreEqual(n, TreeTrunks.BranchCount(7, new Vector2Int(-3, 4), i, 1, 3));
                varies |= n != first;
            }
            Assert.IsTrue(varies);
        }
    }
}

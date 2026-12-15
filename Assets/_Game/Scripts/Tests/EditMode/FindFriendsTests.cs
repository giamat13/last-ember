using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    /// <summary>Finding the others (#97): print depth, the call arrow, signal smoke data and old saves.</summary>
    public class FindFriendsTests
    {
        private static WeatherSettings Settings() => ScriptableObject.CreateInstance<WeatherSettings>();

        [Test]
        public void PressingDownRunningAndAHeavyBodyMakeDeeperPrints()
        {
            var s = Settings();
            float walk = s.PrintDepth(1f, 1f, false, false);
            Assert.Greater(s.PrintDepth(1f, 1f, true, false), walk, "Ctrl presses deeper");
            Assert.Greater(s.PrintDepth(1f, 1f, false, true), walk, "running sinks deeper");
            Assert.Greater(s.PrintDepth(1f, 1.2f, false, false), walk, "a heavier body sinks deeper");
            Assert.AreEqual(1, s.DepthTier(walk), "a normal walk is a normal print");
            Assert.AreEqual(2, s.DepthTier(s.PrintDepth(1f, 1f, true, false)), "pressing down is a deep print");
            Assert.AreEqual(0, s.DepthTier(s.PrintDepth(0.5f, 0.5f, false, false)), "a small light animal is shallow");
            Object.DestroyImmediate(s);
        }

        [Test]
        public void RunningLengthensTheStride()
        {
            var s = Settings();
            Assert.Greater(s.runStride, 1f);
            Object.DestroyImmediate(s);
        }

        [Test]
        public void ArrowPointsAheadRightAndBehind()
        {
            var view = new GameObject("view").transform;
            Assert.AreEqual(0f, CallArrow.ScreenAngle(view, new Vector3(0f, 0f, 50f)), 1e-3f);
            Assert.AreEqual(Mathf.PI / 2f, CallArrow.ScreenAngle(view, new Vector3(50f, 3f, 0f)), 1e-3f);
            Assert.AreEqual(Mathf.PI, Mathf.Abs(CallArrow.ScreenAngle(view, new Vector3(0f, 0f, -50f))), 1e-3f, "behind: bottom of the screen");
            view.rotation = Quaternion.Euler(80f, 90f, 0f); // looking down while facing +x
            Assert.AreEqual(0f, CallArrow.ScreenAngle(view, new Vector3(50f, 0f, 0f)), 1e-2f);
            Object.DestroyImmediate(view.gameObject);
        }

        [Test]
        public void GreenLeavesMakeSignalSmoke()
        {
            var leaves = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/_Game/Data/Items/Item_leaves.asset");
            Assert.NotNull(leaves);
            Assert.Greater(leaves.smokeMinutes, 0f);
            Assert.Greater(leaves.fuelMinutes, 0f, "they must burn to smoke");
        }

        [Test]
        public void OldSaveFireHasNoSignalSmoke()
        {
            var s = JsonUtility.FromJson<StructureSave>("{\"recipe\":\"fire\",\"lit\":true,\"fuelMinutes\":30}");
            Assert.AreEqual(0f, s.smokeMinutes);
            Assert.IsTrue(s.lit);
        }
    }
}

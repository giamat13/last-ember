using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class HideTentTests
    {
        [Test]
        public void AStandingPersonWalksInThroughOneSideOnly()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Structures/PF_HideTent.prefab");
            var tent = Object.Instantiate(prefab, new Vector3(0f, 500f, 0f), Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                bool Open(float yaw)
                {
                    for (float d = 0f; d <= 2.6f; d += 0.1f)
                    {
                        var at = tent.transform.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * d;
                        if (Physics.CheckCapsule(at + Vector3.up * 0.35f, at + Vector3.up * 1.4f, 0.35f, ~0)) return false; // the walls are on Ignore Raycast
                    }
                    return true;
                }
                Assert.AreEqual(1, Enumerable.Range(0, 6).Count(k => Open(k * 60f)) , "from a pole yaw");
            }
            finally { Object.DestroyImmediate(tent); }
        }
    }
}

using LastEmber.AI;
using LastEmber.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class BloodTrailTests
    {
        private const string Animals = "Assets/_Game/Data/Animals/";

        private static AnimalDefinition Def(string file) => AssetDatabase.LoadAssetAtPath<AnimalDefinition>(Animals + file);

        [Test]
        public void HuntedAnimalsBleedAndTheHareAndPupDoNot()
        {
            foreach (var f in new[] { "Animal_Reindeer.asset", "Animal_Bear.asset", "Animal_Mammoth.asset", "Animal_Wolf.asset" })
                Assert.Greater(Def(f).bleedSecondsPerDamage, 0f, f);
            Assert.AreEqual(0f, Def("Animal_Hare.asset").bleedSecondsPerDamage);
            Assert.AreEqual(0f, Def("Animal_WolfPup.asset").bleedSecondsPerDamage, "the companion does not leave a trail");
        }

        [Test]
        public void BigAnimalsLeaveBiggerDrops()
        {
            Assert.Greater(Def("Animal_Mammoth.asset").bloodScale, Def("Animal_Reindeer.asset").bloodScale);
        }

        [Test]
        public void ADropLandsOnTheGroundAndIsReusedPastTheLimit()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.localScale = new Vector3(50f, 1f, 50f);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            var proto = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(proto.GetComponent<Collider>());
            var prefab = proto.AddComponent<BloodDrop>();
            Physics.SyncTransforms();
            try
            {
                for (int i = 0; i < 100; i++) BloodDrop.Place(prefab, new Vector3(i * 0.2f, 0f, 0f), 0f, 1f);
                int live = 0;
                foreach (var d in Object.FindObjectsByType<BloodDrop>(FindObjectsSortMode.None)) if (d != prefab && d.gameObject.activeSelf) live++;
                Assert.Greater(live, 0);
                Assert.LessOrEqual(live, 80, "pooled: no more than maxDrops are alive");
            }
            finally
            {
                foreach (var d in Object.FindObjectsByType<BloodDrop>(FindObjectsSortMode.None)) Object.DestroyImmediate(d.gameObject);
                Object.DestroyImmediate(ground);
            }
        }
    }
}

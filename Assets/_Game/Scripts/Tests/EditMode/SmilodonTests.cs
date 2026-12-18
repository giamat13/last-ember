using System.Linq;
using LastEmber.AI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class SmilodonTests
    {
        private static AnimalDefinition Def() => AssetDatabase.LoadAssetAtPath<AnimalDefinition>("Assets/_Game/Data/Animals/Animal_Smilodon.asset");

        [Test]
        public void TheCatIsAFireFearingLoneStalkerThatDropsItsTrophies()
        {
            var d = Def();
            Assert.IsNotNull(d, "run Last Ember > Build Sabre-tooth");
            Assert.AreEqual("smilodon", d.id);
            Assert.IsTrue(d.predator);
            Assert.IsTrue(d.fearsFire);
            Assert.Greater(d.attackDamage, AssetDatabase.LoadAssetAtPath<AnimalDefinition>("Assets/_Game/Data/Animals/Animal_Wolf.asset").attackDamage, "one heavy strike");
            var drops = d.drops.Select(x => x.item.id).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "raw_meat", "sabre_fur", "sabre_fang" }, drops);
        }

        [Test]
        public void ThePrefabHasItsBrainAndTheSpawnerKnowsIt()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/PF_Smilodon.prefab");
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<SmilodonBrain>());
            Assert.AreEqual(Def(), prefab.GetComponent<AnimalBrain>().Definition);
        }
    }
}

using System.Linq;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class ReindeerTests
    {
        private const string Data = "Assets/_Game/Data/";

        private static AnimalDefinition Reindeer() => AssetDatabase.LoadAssetAtPath<AnimalDefinition>(Data + "Animals/Animal_Reindeer.asset");

        [Test]
        public void AntlersOnlyInAutumnAndWinter()
        {
            var r = Reindeer();
            Assert.IsNotNull(r);
            bool Has(Season s) => r.DropsFor(s).Any(d => d.item != null && d.item.id == "antler");
            Assert.IsTrue(Has(Season.Autumn));
            Assert.IsTrue(Has(Season.Winter));
            Assert.IsFalse(Has(Season.Spring), "shed in spring");
            Assert.IsFalse(Has(Season.Summer), "still growing in velvet");
            Assert.IsTrue(r.DropsFor(Season.Summer).Any(d => d.item.id == "raw_meat" && d.count > 4), "big game: plenty of meat");
        }

        [Test]
        public void ShyPreyKilledByAFewSpearHits()
        {
            var r = Reindeer();
            var spear = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Data + "Items/Item_spear.asset");
            Assert.IsFalse(r.predator);
            Assert.AreEqual(1f, r.fleeHealthFraction, "always runs, never fights");
            Assert.That(r.health / spear.damage, Is.InRange(3f, 6f));
        }

        [Test]
        public void HerdsLiveOnTundraAndForestEdge()
        {
            Assert.Greater(AssetDatabase.LoadAssetAtPath<BiomeDefinition>(Data + "World/BIO_Tundra.asset").reindeer, 0.5f);
            Assert.Greater(AssetDatabase.LoadAssetAtPath<BiomeDefinition>(Data + "World/BIO_ForestSteppe.asset").reindeer, 0.5f);
        }

        [Test]
        public void NewToolRecipesAreInTheDatabase()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Data + "ItemDatabase.asset");
            foreach (var id in new[] { "bone_awl", "bone_needle", "antler_pick" })
                Assert.IsTrue(db.recipes.Any(x => x != null && x.id == id && x.output != null), id);
            var pick = db.items.First(i => i.id == "antler_pick");
            Assert.Greater(pick.iceDamageFactor, 1f);
        }

        [Test]
        public void SnortSoundExists() => Assert.Greater(ProceduralAudio.Get("snort").Length, 0);

        [Test]
        public void SavedReindeerSurvivesJson()
        {
            var data = new SaveData();
            data.animals.Add(new AnimalSave { kind = "reindeer", position = new Vector3(1, 2, 3), health = 40f });
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual("reindeer", back.animals[0].kind);
            Assert.AreEqual(40f, back.animals[0].health);
        }
    }
}

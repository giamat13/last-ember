using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class MammothTests
    {
        private const string Data = "Assets/_Game/Data/";

        [Test]
        public void ALoneHunterNeedsVeryManyStoneSpearHits()
        {
            var mammoth = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(Data + "Animals/Animal_Mammoth.asset");
            var spear = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Data + "Items/Item_stone_spear.asset");
            Assert.IsNotNull(mammoth);
            Assert.GreaterOrEqual(mammoth.health / spear.damage, 30f, "decision: nearly impossible without a tribe or a trap");
            Assert.IsFalse(mammoth.predator);
        }

        [Test]
        public void MammothsLiveOnTheSteppeNotInTheForest()
        {
            Assert.Greater(AssetDatabase.LoadAssetAtPath<BiomeDefinition>(Data + "World/BIO_Steppe.asset").mammoths, 0.5f);
            Assert.AreEqual(0f, AssetDatabase.LoadAssetAtPath<BiomeDefinition>(Data + "World/BIO_Forest.asset").mammoths);
        }

        [Test]
        public void SavedMammothSurvivesJson()
        {
            var data = new SaveData();
            data.animals.Add(new AnimalSave { kind = "mammoth", position = new Vector3(1, 2, 3), health = 900f });
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual("mammoth", back.animals[0].kind);
            Assert.AreEqual(900f, back.animals[0].health);
        }

        [Test]
        public void TrumpetSoundExists() => Assert.Greater(ProceduralAudio.Get("trumpet").Length, 0);
    }
}

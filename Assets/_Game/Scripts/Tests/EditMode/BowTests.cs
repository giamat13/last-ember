using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class BowTests
    {
        private static ItemDefinition Item(string id) => AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/_Game/Data/Items/Item_{id}.asset");

        [Test]
        public void ShortDrawAndRainShootWeaker()
        {
            var bow = Item("bow");
            float full = PlayerBow.ShotSpeed(bow, 1f, 0f);
            Assert.AreEqual(Item("arrow").throwSpeed, full, 0.01f);
            Assert.Less(PlayerBow.ShotSpeed(bow, 0.5f, 0f), full);
            Assert.Less(PlayerBow.ShotSpeed(bow, 1f, 1f), full);
        }

        [Test]
        public void StrengthDrawsFaster() =>
            Assert.Less(PlayerBow.DrawSeconds(Item("bow"), 1.2f, 1.2f), PlayerBow.DrawSeconds(Item("bow"), 1f, 1f));

        [Test]
        public void SlowArrowHurtsLessAndVitalMore()
        {
            var a = Item("arrow");
            Assert.AreEqual(a.arrowDamage, ThrownProjectile.ArrowHitDamage(a, a.throwSpeed, false), 0.01f);
            Assert.Less(ThrownProjectile.ArrowHitDamage(a, a.throwSpeed * 0.5f, false), a.arrowDamage);
            Assert.Greater(ThrownProjectile.ArrowHitDamage(a, a.throwSpeed, true), a.arrowDamage);
        }

        [Test]
        public void OldSaveHasNoArrowsInAnimals() => Assert.AreEqual(0, JsonUtility.FromJson<AnimalSave>("{}").arrows);
    }
}

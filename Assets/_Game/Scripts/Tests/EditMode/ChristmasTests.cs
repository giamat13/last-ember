using System;
using NUnit.Framework;
using LastEmber.Core;
using LastEmber.Crafting;
using UnityEngine;

namespace LastEmber.Tests
{
    public class ChristmasTests
    {
        [Test]
        public void SeasonIsLateDecemberOnly()
        {
            Assert.IsTrue(Christmas.IsSeason(new DateTime(2026, 12, 20)));
            Assert.IsTrue(Christmas.IsSeason(new DateTime(2031, 12, 31, 23, 59, 0)));
            Assert.IsFalse(Christmas.IsSeason(new DateTime(2026, 12, 19)));
            Assert.IsFalse(Christmas.IsSeason(new DateTime(2027, 1, 1)));
        }

        [Test]
        public void GiftOncePerYearOnEveOrDay()
        {
            Assert.IsTrue(Christmas.ShouldGive(new DateTime(2026, 12, 24, 20, 0, 0), 0));
            Assert.IsTrue(Christmas.ShouldGive(new DateTime(2026, 12, 25), 2025));
            Assert.IsFalse(Christmas.ShouldGive(new DateTime(2026, 12, 25), 2026), "already given this year");
            Assert.IsFalse(Christmas.ShouldGive(new DateTime(2026, 12, 23), 0));
            Assert.IsFalse(Christmas.ShouldGive(new DateTime(2026, 12, 26), 0));
            // every later year works the same way
            for (int y = 2027; y <= 2100; y++)
                Assert.IsTrue(Christmas.ShouldGive(new DateTime(y, 12, 24), y - 1), y.ToString());
        }

        [Test]
        public void EveryPlayerGetsTheirOwnGift()
        {
            var day = new DateTime(2026, 12, 25);
            var later = new DateTime(2027, 2, 1);
            Assert.AreEqual(2026, Christmas.GiftYear(day, 0, 0));
            Assert.AreEqual(2026, Christmas.GiftYear(day, 0, 2026), "the host has theirs, a guest does not");
            Assert.AreEqual(0, Christmas.GiftYear(day, 2026, 2026), "one each");
            Assert.AreEqual(2026, Christmas.GiftYear(later, 0, 2026), "was away: still gets it");
            Assert.AreEqual(0, Christmas.GiftYear(later, 2026, 2026));
            Assert.AreEqual(0, Christmas.GiftYear(later, 0, 0), "no Christmas here yet");
            Assert.AreEqual(0, Christmas.GiftYear(day, 0, 2026, Christmas.Mode.Off));
        }

        [Test]
        public void OldSavesOweEveryoneButTheRunnerAGift()
        {
            var old = new SaveData { seed = 5, christmasGiftYear = 2026, hostId = "a" };
            old.guests.Add(new GuestSave { id = "b", player = new PlayerSave() });
            Assert.AreEqual(SaveResult.Ok, SaveStore.Parse(SaveStore.ToText(old), out var data));
            Assert.AreEqual(2026, data.player.christmasGiftYear);
            Assert.AreEqual(0, data.guests[0].player.christmasGiftYear);
            // the friend runs an always-open world next: they are still owed one, the first runner is not
            GuestSave.TakeOver(data, "b", false);
            Assert.AreEqual(SaveResult.Ok, SaveStore.Parse(SaveStore.ToText(data), out data));
            Assert.AreEqual(0, data.player.christmasGiftYear);
            Assert.AreEqual(2026, data.guests[0].player.christmasGiftYear);
        }

        [Test]
        public void OverrideForcesOrBlocks()
        {
            Assert.IsTrue(Christmas.ShouldGive(new DateTime(2026, 6, 1), 0, Christmas.Mode.On));
            Assert.IsFalse(Christmas.ShouldGive(new DateTime(2026, 6, 1), 2026, Christmas.Mode.On));
            Assert.IsFalse(Christmas.ShouldGive(new DateTime(2026, 12, 24), 0, Christmas.Mode.Off));
        }

        [Test]
        public void YearSurvivesSaveAndSplit()
        {
            var def = ScriptableObject.CreateInstance<ItemDefinition>();
            def.id = Christmas.FigurineId; def.maxStack = 1;
            var db = ScriptableObject.CreateInstance<ItemDatabase>();
            db.items.Add(def);
            var back = new ItemStack(def, 1, 0) { year = 2026 }.ToSave().ToStack(db);
            Assert.AreEqual(2026, back.year);
            Assert.AreEqual(0, new StackSave { item = def.id, count = 1 }.ToStack(db).year, "old saves: no year");
            var inv = new Inventory(2, 100f);
            inv.PutInSlot(0, new ItemStack(def, 1, 0) { year = 2030 });
            Assert.AreEqual(2030, inv.TakeSlot(0, 1).year);
        }
    

        [Test]
        public void WinterShiftLandsOnWinterAndIsIdempotent()
        {
            for (int day = 1; day < 60; day++)
            {
                int k = LastEmber.Core.GameClock.DaysToMakeWinter(day, 10, 6);
                Assert.GreaterOrEqual(k, 0);
                Assert.AreEqual(0, LastEmber.Core.GameClock.DaysToMakeWinter(day, 10 + k, 6), "day " + day);
            }
        }
    }
}

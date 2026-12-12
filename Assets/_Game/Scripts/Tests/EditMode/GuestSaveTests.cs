using System.Collections.Generic;
using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class GuestSaveTests
    {
        [Test]
        public void AReturningGuestReplacesTheirCharacterAndOthersStay()
        {
            var guests = new List<GuestSave>();
            GuestSave.Put(guests, "a", new PlayerSave { hunger = 1f });
            GuestSave.Put(guests, "b", new PlayerSave { hunger = 2f });
            GuestSave.Put(guests, "a", new PlayerSave { hunger = 3f });
            Assert.AreEqual(2, guests.Count);
            Assert.AreEqual(3f, GuestSave.Find(guests, "a").player.hunger);
            Assert.IsNull(GuestSave.Find(guests, "c"));
        }

        [Test]
        public void ASaveFromBeforeGuestsLoadsWithNone()
        {
            var data = JsonUtility.FromJson<SaveData>("{\"seed\":5}");
            Assert.IsEmpty(data.guests);
        }

        [Test]
        public void EachRunnerOfAnAlwaysOpenWorldKeepsTheirOwnCharacter()
        {
            // an old save: the main character is the owner's
            var data = new SaveData { player = new PlayerSave { hunger = 1f } };
            GuestSave.TakeOver(data, "friend", false);
            Assert.IsNull(data.player, "a friend running it for the first time is a new person");
            Assert.AreEqual("friend", data.hostId);

            data.player = new PlayerSave { hunger = 2f };
            GuestSave.TakeOver(data, "ownerId", true);
            Assert.AreEqual(1f, data.player.hunger, "the owner gets their old character back");
            Assert.AreEqual(2f, GuestSave.Find(data.guests, "friend").player.hunger);

            GuestSave.TakeOver(data, "friend", false);
            Assert.AreEqual(2f, data.player.hunger);
            Assert.AreEqual(1f, GuestSave.Find(data.guests, "ownerId").player.hunger);
            Assert.AreEqual(1, data.guests.Count);

            GuestSave.TakeOver(data, "friend", false);
            Assert.AreEqual(2f, data.player.hunger, "the same runner again changes nothing");
        }
    }
}

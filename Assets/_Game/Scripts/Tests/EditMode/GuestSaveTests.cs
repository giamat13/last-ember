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
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Tests
{
    public class WorldPlayersTests
    {
        private static List<KnownPlayer> Two()
        {
            var players = new List<KnownPlayer>();
            WorldPlayers.Remember(players, "a", "Dan");
            WorldPlayers.Remember(players, "b", "Noa");
            return players;
        }

        [Test]
        public void AnAwayPlayerIsBannedByNameAndUnbanned()
        {
            var players = Two();
            Assert.AreEqual(PlayerLookup.Found, WorldPlayers.Find(players, "dan", out var dan));
            Assert.IsTrue(WorldPlayers.Ban(dan, "bye"));
            Assert.IsTrue(WorldPlayers.Get(players, "a").banned);
            Assert.IsFalse(WorldPlayers.Get(players, "b").banned);
            WorldPlayers.Unban(dan);
            Assert.IsFalse(dan.banned);
        }

        [Test]
        public void UnknownAndSharedNamesMatchNobody()
        {
            var players = Two();
            Assert.AreEqual(PlayerLookup.Unknown, WorldPlayers.Find(players, "Gil", out _));
            WorldPlayers.Remember(players, "c", "Dan");
            Assert.AreEqual(PlayerLookup.Ambiguous, WorldPlayers.Find(players, "Dan", out var none));
            Assert.IsNull(none);
            Assert.AreEqual(PlayerLookup.Found, WorldPlayers.Find(players, "Dan", out var online, p => p.id == "c"));
            Assert.AreEqual("c", online.id);
        }

        [Test]
        public void TheOwnerCannotBeBanned()
        {
            var owner = new KnownPlayer { id = "a", name = "Dan", owner = true };
            Assert.IsFalse(WorldPlayers.Ban(owner, ""));
            Assert.IsFalse(owner.banned);
        }

        [Test]
        public void BansAreSavedAndOldSavesHaveNone()
        {
            var data = new SaveData { players = Two() };
            WorldPlayers.Ban(data.players[0], "no");
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.IsTrue(copy.players[0].banned);
            Assert.AreEqual("no", copy.players[0].banMessage);
            Assert.AreEqual(0, JsonUtility.FromJson<SaveData>("{\"seed\":1}").players.Count);
        }
    }
}

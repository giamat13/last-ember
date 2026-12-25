using NUnit.Framework;
using LastEmber.AI;

namespace LastEmber.Tests
{
    public class CompanionTests
    {
        [Test]
        public void SkillsRiseWithUseUpToTheTop()
        {
            Assert.AreEqual(0, CompanionBrain.LevelOf(19f, 20f));
            Assert.AreEqual(2, CompanionBrain.LevelOf(40f, 20f));
            Assert.AreEqual(CompanionBrain.MaxLevel, CompanionBrain.LevelOf(9999f, 20f));
        }

        [Test]
        public void KeenSensesTameOneDaySooner()
        {
            Assert.AreEqual(3, CompanionBrain.DaysToTame(0f));
            Assert.AreEqual(2, CompanionBrain.DaysToTame(1f));
        }

        [Test]
        public void APupIsAlwaysCalmButKeepsWhereItIs()
        {
            Assert.AreEqual(CompanionBrain.Mode.FollowCalm, CompanionBrain.ForPup(CompanionBrain.Mode.FollowDefend));
            Assert.AreEqual(CompanionBrain.Mode.FollowCalm, CompanionBrain.ForPup(CompanionBrain.Mode.Hunt));
            Assert.AreEqual(CompanionBrain.Mode.SitCalm, CompanionBrain.ForPup(CompanionBrain.Mode.SitDefend));
            Assert.AreEqual(CompanionBrain.Mode.SitCalm, CompanionBrain.ForPup(CompanionBrain.Mode.SitCalm));
        }

        [Test]
        public void OldSavesBecomeModes_AGuardingWolfSitsAndDefends()
        {
            Assert.AreEqual(CompanionBrain.Mode.FollowDefend, CompanionBrain.LegacyMode(false, false, false));
            Assert.AreEqual(CompanionBrain.Mode.FollowCalm, CompanionBrain.LegacyMode(false, false, true));
            Assert.AreEqual(CompanionBrain.Mode.SitCalm, CompanionBrain.LegacyMode(true, false, true));
            Assert.AreEqual(CompanionBrain.Mode.SitDefend, CompanionBrain.LegacyMode(false, true, false)); // was told to guard here
        }

        [Test]
        public void APupCannotLeadYouHome()
        {
            Assert.AreEqual(CompanionBrain.Mode.FollowCalm, CompanionBrain.ForPup(CompanionBrain.Mode.Home));
        }

        [Test]
        public void ItHowlsOnlyWhenYouTurnAwayFromHome()
        {
            var toHome = UnityEngine.Vector3.forward * 100f;
            Assert.IsFalse(CompanionBrain.OffCourse(UnityEngine.Vector3.forward, toHome, 60f));
            Assert.IsFalse(CompanionBrain.OffCourse(UnityEngine.Vector3.zero, toHome, 60f)); // standing still is not off course
            Assert.IsTrue(CompanionBrain.OffCourse(UnityEngine.Vector3.back, toHome, 60f));
            Assert.IsTrue(CompanionBrain.OffCourse(UnityEngine.Vector3.right + UnityEngine.Vector3.back, toHome, 60f));
        }

        [Test]
        public void OldSavesBelongToTheOneWhoRunsTheWorld()
        {
            var old = UnityEngine.JsonUtility.FromJson<LastEmber.Core.AnimalSave>("{\"kind\":\"pup\",\"tamedDay\":3}");
            Assert.IsTrue(string.IsNullOrEmpty(old.owner));
            Assert.IsFalse(old.given);
        }

        [Test]
        public void AWolfThatWasGivenAwayObeysOneAndLovesTheOther()
        {
            var go = new UnityEngine.GameObject("Wolf");
            go.SetActive(false);
            var wolf = go.AddComponent<CompanionBrain>();
            Set(wolf, "tamedDay", 3);
            Set(wolf, "agent", go.GetComponent<UnityEngine.AI.NavMeshAgent>());
            Set(wolf, "definition", UnityEngine.ScriptableObject.CreateInstance<AnimalDefinition>());
            wolf.GiveTo("friend");
            Assert.AreEqual("friend", wolf.Owner);
            Assert.AreEqual(WolfMaster.Runner, wolf.FirstOwner);
            Assert.IsFalse(wolf.Mine);
            Assert.IsTrue(wolf.LovesMe);
            Assert.IsFalse(wolf.WouldAttack(WolfMaster.Runner));
            Assert.IsFalse(wolf.WouldAttack("friend"));
            Assert.IsTrue(wolf.WouldAttack("someone"));
            wolf.GiveTo("person:x");
            Assert.AreEqual(WolfMaster.Runner, wolf.FirstOwner); // handed on: it is still the first one it loves
            Assert.IsFalse(wolf.HurtBy("friend")); // people and what is theirs are never hurt by players
            wolf.GiveTo(WolfMaster.Runner);
            Assert.IsTrue(wolf.Mine);
            Assert.IsFalse(wolf.Given);
            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void WhoFeedsItMostLeadsAndSaysWhetherItListensToTheOther()
        {
            var go = new UnityEngine.GameObject("Wolf");
            go.SetActive(false);
            var wolf = go.AddComponent<CompanionBrain>();
            Set(wolf, "agent", go.GetComponent<UnityEngine.AI.NavMeshAgent>());
            Set(wolf, "definition", UnityEngine.ScriptableObject.CreateInstance<AnimalDefinition>());
            string me = WolfMaster.Runner;
            wolf.Do(CompanionBrain.Act.Feed, 0f, "friend");
            Assert.AreEqual("friend", wolf.Owner); // a pup goes with the hand that feeds it
            Set(wolf, "lastFedDay", -1);
            wolf.Do(CompanionBrain.Act.Feed, 0f, me);
            Set(wolf, "lastFedDay", -1);
            wolf.Do(CompanionBrain.Act.Feed, 0f, me);
            Assert.IsTrue(wolf.Tamed);
            Assert.IsTrue(wolf.Decides);
            Assert.IsTrue(wolf.Trusts("friend"));
            Assert.IsTrue(wolf.Obeys("friend")); // raised together: it listens to both until the head says otherwise
            Assert.IsFalse(wolf.WouldAttack("friend"));

            wolf.Do(CompanionBrain.Act.Mode, (int)CompanionBrain.Mode.SitCalm, "friend");
            Assert.AreEqual(CompanionBrain.Mode.SitCalm, Get(wolf, "mode"));
            Assert.IsFalse(wolf.GoesWithMe); // it goes with the one who called it
            Call(wolf, "Share", "friend", false);
            Assert.IsFalse(wolf.Obeys("friend"));
            Assert.IsTrue(wolf.GoesWithMe);
            wolf.Do(CompanionBrain.Act.Mode, (int)CompanionBrain.Mode.FollowCalm, "friend");
            Assert.AreEqual(CompanionBrain.Mode.SitCalm, Get(wolf, "mode"));

            wolf.Do(CompanionBrain.Act.Feed, 0f, "friend");
            Assert.IsTrue(wolf.Decides); // as much is not more
            wolf.Do(CompanionBrain.Act.Feed, 0f, "friend");
            Assert.AreEqual("friend", wolf.Owner);
            Assert.IsTrue(wolf.Mine); // I still may order it, until the new head says no
            Assert.IsFalse(wolf.WouldAttack(me));

            var saved = UnityEngine.JsonUtility.FromJson<LastEmber.Core.AnimalSave>(UnityEngine.JsonUtility.ToJson(wolf.Capture("wolf_pup")));
            Assert.AreEqual("friend", WolfBonds.Head(WolfBonds.From(saved), saved.owner));
            Assert.AreEqual(3, WolfBonds.Find(WolfBonds.From(saved), "friend").meals);

            wolf.Do(CompanionBrain.Act.Feed, 0f, "stranger");
            Assert.IsFalse(wolf.Trusts("stranger")); // one day is not enough
            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void AnOldWolfKeepsItsOwnerAndTheOneWhoRaisedIt()
        {
            var old = UnityEngine.JsonUtility.FromJson<LastEmber.Core.AnimalSave>(
                "{\"kind\":\"wolf_pup\",\"fedDays\":3,\"tamedDay\":3,\"owner\":\"friend\",\"given\":true,\"withFirstHour\":7}");
            var bonds = WolfBonds.From(old);
            Assert.AreEqual("friend", WolfBonds.Head(bonds, old.owner));
            Assert.IsTrue(WolfBonds.Find(bonds, WolfMaster.Runner).trusts);
            Assert.AreEqual(7.0, WolfBonds.Find(bonds, WolfMaster.Runner).nearHour);
        }

        [Test]
        public void ASwapHandsOverTheSay()
        {
            var bonds = new System.Collections.Generic.List<LastEmber.Core.WolfBond>();
            for (int day = 1; day <= 5; day++) WolfBonds.Meal(bonds, "a", day).trusts = true;
            WolfBonds.Pass(bonds, "a", "b");
            for (int day = 6; day <= 10; day++) WolfBonds.Meal(bonds, "a", day);
            Assert.AreEqual("b", WolfBonds.Head(bonds, "b"));
            WolfBonds.Meal(bonds, "a", 11);
            Assert.AreEqual("a", WolfBonds.Head(bonds, "b"));
        }

        private static object Get(object on, string field) =>
            typeof(CompanionBrain).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(on);

        private static void Call(CompanionBrain on, string method, params object[] with) =>
            typeof(CompanionBrain).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null,
                System.Array.ConvertAll(with, x => x.GetType()), null).Invoke(on, with);

        private static void Set(object on, string field, object value)
        {
            for (var t = on.GetType(); t != null; t = t.BaseType)
                if (t.GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) is System.Reflection.FieldInfo f) { f.SetValue(on, value); return; }
            Assert.Fail("no field " + field);
        }

        [Test]
        public void OldSavesKnowNoHome()
        {
            var s = new LastEmber.Core.AnimalSave();
            Assert.IsFalse(s.hasHome);
            Assert.AreEqual(0, s.homeNights);
            Assert.AreEqual(0, s.homeNightKey1);
        }
    }
}

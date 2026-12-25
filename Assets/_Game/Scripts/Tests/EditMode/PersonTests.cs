using LastEmber.AI;
using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class PersonTests
    {
        private static TribeSettings Settings => ScriptableObject.CreateInstance<TribeSettings>();
        private static PersonSave Member(float fed) => new PersonSave { id = "a", joined = true, fed = fed, health = 50f };

        [Test]
        public void HungerGrowsAndAFedPersonHeals()
        {
            var p = Member(100f);
            Assert.IsFalse(PersonNeeds.Advance(p, 5.0, false, Settings));
            Assert.Less(p.fed, 100f);
            Assert.Greater(p.health, 50f);
        }

        [Test]
        public void LongMiseryMakesThemLeaveAndGoodTimesHealIt()
        {
            var s = Settings;
            var p = Member(100f);
            Assert.IsFalse(PersonNeeds.Advance(p, s.leaveAfterHours * 0.5, true, s));
            PersonNeeds.Advance(p, s.leaveAfterHours * 0.6, false, s);
            Assert.Less(p.miseryHours, s.leaveAfterHours * 0.5f);
            Assert.IsTrue(PersonNeeds.Advance(p, s.leaveAfterHours * 2.0, true, s));
        }

        [Test]
        public void FarFromYouTheyNeitherStarveNorLeave()
        {
            var s = Settings;
            var p = Member(100f);
            PersonNeeds.AdvanceAway(p, 1000.0, s);
            Assert.AreEqual(s.ownForagingFed, p.fed, 0.01f);
            Assert.AreEqual(0f, p.miseryHours);
            // coming away empty does not fill them
            var hungry = Member(5f);
            PersonNeeds.AdvanceAway(hungry, 10.0, s);
            Assert.LessOrEqual(hungry.fed, 5f);
        }

        [Test]
        public void SavesKeepPeople_OldSavesHaveNone()
        {
            var data = new SaveData();
            data.people.Add(new PersonSave { id = "x", name = "Aru", order = PersonOrder.Live, talent = PersonTalent.Cooking, look = new CharacterLook { hair = 3 } });
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(PersonOrder.Live, back.people[0].order);
            Assert.AreEqual(3, back.people[0].look.hair);
            Assert.AreEqual(0, JsonUtility.FromJson<SaveData>("{\"version\":1}").people.Count);
        }
    }
}

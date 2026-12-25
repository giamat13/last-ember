using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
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

        [Test]
        public void TheirJobIsSaved_OldSavesDoWhatIsNeeded()
        {
            var back = JsonUtility.FromJson<PersonSave>(JsonUtility.ToJson(new PersonSave { id = "x", job = PersonJob.Hunt }));
            Assert.AreEqual(PersonJob.Hunt, back.job);
            Assert.AreEqual(PersonJob.Any, JsonUtility.FromJson<PersonSave>("{\"id\":\"x\"}").job);
        }

        [TestCase(12f, 0f, 24f)]
        [TestCase(28f, -3f, 48f)]
        [TestCase(20f, 5f, 24f)]
        public void AThrowComesDownOnWhatTheyAimAt(float distance, float up, float speed)
        {
            Vector3 from = new Vector3(3f, 10f, -2f), to = from + new Vector3(distance * 0.6f, up, distance * 0.8f);
            Vector3 v = PersonBrain.AimAt(from, to, speed) * speed;
            float t = distance / new Vector2(v.x, v.z).magnitude;
            Assert.Less(Vector3.Distance(to, from + v * t + Physics.gravity * (0.5f * t * t)), 0.05f);
        }

        [Test]
        public void StacksMoveBetweenBagsAsTheyAre()
        {
            var spear = ScriptableObject.CreateInstance<ItemDefinition>();
            spear.id = "spear"; spear.maxStack = 1; spear.durability = 20; spear.weightKg = 1f;
            var bag = new Inventory(2, 5f);
            Assert.AreEqual(1, bag.AddStack(new ItemStack(spear, 1, 3.0) { durabilityLeft = 7 }));
            Assert.AreEqual(7, bag[0].durabilityLeft);
            Assert.AreEqual(1, bag.AddStack(new ItemStack(spear, 1, 3.0)));
            Assert.AreEqual(0, bag.AddStack(new ItemStack(spear, 1, 3.0)), "no slot left");
        }

        [Test]
        public void ToldKnowledgeWaitsForWhatComesBeforeIt()
        {
            var known = new System.Collections.Generic.HashSet<string>();
            string text = Knowledge.Pack(new[] { "rope", "string" }, new[] { "porcini" });
            // rope needs string first, whatever the order it is told in
            int learned = Knowledge.Hear(text, id => (id != "rope" || known.Contains("string")) && known.Add(id), known.Add);
            Assert.AreEqual(3, learned);
            Assert.AreEqual(0, Knowledge.Hear(text, known.Add, known.Add));
        }

        [Test]
        public void WarmClothesLetThemStandMoreCold()
        {
            var s = Settings;
            Assert.AreEqual(PersonNeeds.FreezesBelow(Member(50f), s) - 12f, PersonNeeds.FreezesBelow(Member(50f), s, 12f), 0.01f);
        }
    }
}

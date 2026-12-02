using NUnit.Framework;
using LastEmber.Core;

namespace LastEmber.Tests
{
    public class HumanTypeTests
    {
        [Test]
        public void OldSaveWithoutSpecies_IsHomoSapiens()
        {
            Assert.AreEqual(HumanSpecies.HomoSapiens, HumanTypes.Parse(null));
            Assert.AreEqual(HumanSpecies.HomoSapiens, HumanTypes.Parse(""));
            Assert.AreEqual(HumanSpecies.HomoSapiens, HumanTypes.Parse("SomethingNew"));
        }

        [Test]
        public void SavedName_RoundTrips()
        {
            foreach (var t in HumanTypes.All)
                Assert.AreEqual(t.species, HumanTypes.Parse(t.species.ToString()));
        }

        [Test]
        public void HomoSapiens_ChangesNothing()
        {
            var t = HumanTypes.Get(HumanSpecies.HomoSapiens);
            Assert.AreEqual(1f, t.speedMultiplier * t.carryMultiplier * t.coldLossMultiplier * t.hungerMultiplier);
        }

        [Test]
        public void SkillProfile_SetsStartLevelAndXpCost()
        {
            var tuning = new SkillTuning { xpPerLevel = 20f, maxLevel = 10 };
            var neanderthal = HumanTypes.Get(HumanSpecies.Neanderthal);
            var strong = new SkillModel(tuning, neanderthal.skills);
            var plain = new SkillModel(tuning);
            Assert.AreEqual(2, strong.Level(Skill.Strength));
            Assert.AreEqual(0, plain.Level(Skill.Strength));
            Assert.Greater(strong.Level01(Skill.Strength), plain.Level01(Skill.Strength));
            // Cheaper levels: the same XP gets further.
            Assert.Less(strong.Xp(Skill.Strength) / 4f, 20f);
        }

        [Test]
        public void SavedSkillsNeverFallBelowStartLevel()
        {
            var tuning = new SkillTuning { xpPerLevel = 20f, maxLevel = 10 };
            var profile = HumanTypes.Get(HumanSpecies.Neanderthal).skills;
            var m = new SkillModel(tuning, profile);
            m.Restore(new System.Collections.Generic.List<SkillSave> { new SkillSave { skill = "Strength", xp = 1f } });
            Assert.AreEqual(2, m.Level(Skill.Strength));
        }

        [Test]
        public void EveryType_HasNameAndDescription()
        {
            foreach (var t in HumanTypes.All)
            {
                Assert.AreNotEqual(t.LocKey + ".name", Loc.Get(t.LocKey + ".name"));
                Assert.AreNotEqual(t.LocKey + ".desc", Loc.Get(t.LocKey + ".desc"));
            }
        }
    }
}

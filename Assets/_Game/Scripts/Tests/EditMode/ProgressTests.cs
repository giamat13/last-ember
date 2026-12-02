using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class ProgressTests
    {
        private RecipeDefinition recipe;

        [SetUp]
        public void SetUp()
        {
            recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
            recipe.id = "fire";
            recipe.chance = 0.3f; recipe.delayMinutes = 60f; recipe.deadlineHours = 10f;
            recipe.cues = new List<IdeaCue> { new IdeaCue(CueType.SeeFire, false), new IdeaCue(CueType.ColdNight, true) };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(recipe);

        [Test]
        public void DebugSkillProgressSupportsAddSetAndNegativeAdd()
        {
            var tuning = new SkillTuning
            {
                running = new SkillProgression { xpPerLevel = 10f, maxLevel = 4 }
            };
            var model = new SkillModel(tuning);

            model.AddXp(Skill.Running, 55f);
            Assert.AreEqual(55f, model.Xp(Skill.Running), 0.001f);
            Assert.AreEqual(2, model.Level(Skill.Running));
            Assert.AreEqual(0f, model.Xp(Skill.Strength));

            model.AddXp(Skill.Running, -5f);
            Assert.AreEqual(50f, model.Xp(Skill.Running), 0.001f);
            model.AddXp(Skill.Running, -500f);
            Assert.AreEqual(0f, model.Xp(Skill.Running), 0.001f);

            model.SetXp(Skill.Running, 55f);
            Assert.AreEqual(55f, model.Xp(Skill.Running), 0.001f);
            model.SetXp(Skill.Running, -1f);
            model.SetXp(Skill.Running, float.NaN);
            Assert.AreEqual(55f, model.Xp(Skill.Running), 0.001f);

            Assert.IsTrue(model.AddLevels(Skill.Running, 1));
            Assert.AreEqual(3, model.Level(Skill.Running));
            Assert.AreEqual(0.3f, model.Progress01(Skill.Running), 0.001f);
            Assert.IsTrue(model.AddLevels(Skill.Running, -2));
            Assert.AreEqual(1, model.Level(Skill.Running));
            Assert.AreEqual(0.3f, model.Progress01(Skill.Running), 0.001f);

            Assert.IsFalse(model.AddLevels(Skill.Running, -2));
            Assert.IsFalse(model.AddLevels(Skill.Running, 99));

            model.SetLevel(Skill.Running, 3);
            Assert.AreEqual(90f, model.Xp(Skill.Running), 0.001f);
            Assert.AreEqual(3, model.Level(Skill.Running));
            Assert.AreEqual(0f, model.Progress01(Skill.Running), 0.001f);
        }

        [Test]
        public void RepeatingAnActionTeachesLessAndHardshipTeachesMore()
        {
            var m = new SkillModel(new SkillTuning());
            float first = m.Practice(Skill.Hands, "a", 1f, 0);
            float second = m.Practice(Skill.Hands, "a", 1f, 0);
            float third = m.Practice(Skill.Hands, "a", 1f, 0);
            Assert.Greater(first, second);
            Assert.Greater(second, third);
            var other = new SkillModel(new SkillTuning());
            Assert.Greater(other.Practice(Skill.Hands, "a", 1f, 0, night: true, failed: true), first);
        }

        [Test]
        public void SkillLevelsAreCappedAndSurviveSaving()
        {
            var tuning = new SkillTuning { running = new SkillProgression { xpPerLevel = 1f, maxLevel = 3 } };
            var m = new SkillModel(tuning);
            Assert.AreEqual(0, m.Level(Skill.Running));
            m.Practice(Skill.Running, "run", 1000f, 0);
            Assert.AreEqual(3, m.Level(Skill.Running));
            Assert.AreEqual(1f + tuning.sprintBonus, m.SprintFactor, 1e-4f);
            var saved = new List<SkillSave>();
            m.Capture(saved);
            var loaded = new SkillModel(tuning);
            loaded.Restore(saved);
            Assert.AreEqual(m.Xp(Skill.Running), loaded.Xp(Skill.Running));
        }

        [Test]
        public void SkillProgressMeasuresTheCurrentLevelAndStopsAtMaximum()
        {
            var tuning = new SkillTuning { running = new SkillProgression { xpPerLevel = 10f, maxLevel = 3 }, firstTimeFactor = 1f };
            var model = new SkillModel(tuning);
            Assert.AreEqual(0f, model.Progress01(Skill.Running), 0.001f);
            model.Practice(Skill.Running, "first", 7.5f, 0);
            Assert.AreEqual(0, model.Level(Skill.Running));
            Assert.AreEqual(0.75f, model.Progress01(Skill.Running), 0.001f);
            model.Practice(Skill.Running, "second", 17.5f, 0);
            Assert.AreEqual(1, model.Level(Skill.Running));
            Assert.AreEqual(0.5f, model.Progress01(Skill.Running), 0.001f);
            model.Practice(Skill.Running, "third", 1000f, 0);
            Assert.AreEqual(3, model.Level(Skill.Running));
            Assert.AreEqual(1f, model.Progress01(Skill.Running), 0.001f);
        }

        [Test]
        public void CertainIdeaNeverRollsAndComesAfterItsWait()
        {
            recipe.certain = true;
            var m = new IdeaModel(new IdeaTuning());
            Assert.IsTrue(m.Cue(recipe, CueType.SeeFire, false, 0, 0f, 1f, () => 1f));
            Assert.IsFalse(m.Arrived(recipe, false, 0.5, 0f));
            Assert.IsTrue(m.Arrived(recipe, false, 1.0, 0f));
        }

        [Test]
        public void CueThatNeedsMaterialsDoesNothingWithoutThem()
        {
            recipe.certain = true;
            var m = new IdeaModel(new IdeaTuning());
            Assert.IsFalse(m.Cue(recipe, CueType.ColdNight, false, 0, 0f, 1f, () => 0f));
            Assert.IsFalse(m.IsPending(recipe));
            Assert.IsTrue(m.Cue(recipe, CueType.ColdNight, true, 0, 0f, 1f, () => 0f));
        }


        [Test]
        public void EverySkillHasItsOwnXpThresholdAndMaximumLevel()
        {
            var tuning = new SkillTuning();
            var xpThresholds = new HashSet<float>();
            var maximumLevels = new HashSet<int>();

            foreach (Skill skill in System.Enum.GetValues(typeof(Skill)))
            {
                SkillProgression progression = tuning.GetProgression(skill);
                Assert.IsTrue(xpThresholds.Add(progression.xpPerLevel), skill + " must have a unique XP threshold.");
                Assert.IsTrue(maximumLevels.Add(progression.maxLevel), skill + " must have a unique maximum level.");
            }

            Assert.AreEqual(8, xpThresholds.Count);
            Assert.AreEqual(8, maximumLevels.Count);
        }

        [Test]
        public void CreativityIsSeparateFromPerceptionAndSurvivesSaving()
        {
            var model = new SkillModel(new SkillTuning());
            model.Practice(Skill.Creativity, "idea:hide_cover", 3f, 0);

            Assert.Greater(model.Xp(Skill.Creativity), 0f);
            Assert.AreEqual(0f, model.Xp(Skill.Perception));

            var saved = new List<SkillSave>();
            model.Capture(saved);
            var loaded = new SkillModel(new SkillTuning());
            loaded.Restore(saved);

            Assert.AreEqual(model.Xp(Skill.Creativity), loaded.Xp(Skill.Creativity));
            Assert.AreEqual(0f, loaded.Xp(Skill.Perception));

            // A save created before Creativity existed still restores every old skill by name.
            var oldSave = new List<SkillSave>
            {
                new SkillSave { skill = "Perception", xp = 13f }
            };
            loaded.Restore(oldSave);
            Assert.AreEqual(13f, loaded.Xp(Skill.Perception));
            Assert.AreEqual(0f, loaded.Xp(Skill.Creativity));
        }

        [Test]
        public void HigherPerceptionBringsHideCoverIdeaSooner()
        {
            recipe.certain = true;
            recipe.delayMinutes = 30f;
            recipe.cues = new List<IdeaCue> { new IdeaCue(CueType.HoldMaterials, true) };

            var tuning = new IdeaTuning { perceptionDelayCut = 0.9f };
            var beginner = new IdeaModel(tuning);
            var intermediate = new IdeaModel(tuning);
            var expert = new IdeaModel(tuning);

            Assert.IsTrue(beginner.Cue(recipe, CueType.HoldMaterials, true, 0, 0f, 1f, () => 0f));
            Assert.IsTrue(intermediate.Cue(recipe, CueType.HoldMaterials, true, 0, 0.5f, 1f, () => 0f));
            Assert.IsTrue(expert.Cue(recipe, CueType.HoldMaterials, true, 0, 1f, 1f, () => 0f));

            // Low Perception: 30 game minutes.
            Assert.IsFalse(beginner.Arrived(recipe, false, 0.49, 0f));
            Assert.IsTrue(beginner.Arrived(recipe, false, 0.5, 0f));

            // Mid Perception: 16.5 game minutes.
            Assert.IsFalse(intermediate.Arrived(recipe, false, 0.274, 0.5f));
            Assert.IsTrue(intermediate.Arrived(recipe, false, 0.276, 0.5f));

            // Maximum Perception: 90% reduction, leaving 3 game minutes.
            Assert.IsFalse(expert.Arrived(recipe, false, 0.049, 1f));
            Assert.IsTrue(expert.Arrived(recipe, false, 0.051, 1f));
        }

        [Test]
        public void EveryMissRaisesTheChanceOfABonusIdea()
        {
            var m = new IdeaModel(new IdeaTuning { missBonus = 0.1f, repeatHours = 0f });
            Assert.IsFalse(m.Cue(recipe, CueType.SeeFire, false, 0, 0f, 1f, () => 0.35f));
            Assert.IsTrue(m.Cue(recipe, CueType.SeeFire, false, 1, 0f, 1f, () => 0.35f));
        }

        [Test]
        public void DeadlineCountsFromTheMaterialsAndNeverPassesTheRecipeMaximum()
        {
            var m = new IdeaModel(new IdeaTuning());
            Assert.IsFalse(m.Arrived(recipe, false, 100, 0f), "time alone brings nothing");
            Assert.IsFalse(m.Arrived(recipe, true, 100, 0f));
            Assert.IsFalse(m.Arrived(recipe, false, 109.9, 0f));
            Assert.IsTrue(m.Arrived(recipe, false, 110, 0f));
            Assert.LessOrEqual(m.Deadline(recipe, 1f), recipe.deadlineHours);
        }

        [Test]
        public void IdeasOnTheWaySurviveSaving()
        {
            recipe.certain = true;
            var m = new IdeaModel(new IdeaTuning());
            m.Cue(recipe, CueType.SeeFire, false, 5, 0f, 1f, () => 0f);
            var data = new PlayerSave();
            m.Capture(data.ideas);
            var loaded = new IdeaModel(new IdeaTuning());
            loaded.Restore(JsonUtility.FromJson<PlayerSave>(JsonUtility.ToJson(data)).ideas);
            Assert.IsTrue(loaded.IsPending(recipe));
            Assert.IsTrue(loaded.Arrived(recipe, false, 6, 0f));
        }

        [Test]
        public void OldStraightSticksLoadAsSticks()
        {
            var db = ScriptableObject.CreateInstance<ItemDatabase>();
            var stick = ScriptableObject.CreateInstance<ItemDefinition>();
            stick.id = "stick";
            db.items = new List<ItemDefinition> { stick };
            Assert.AreSame(stick, db.Get("straight_stick"));
            Object.DestroyImmediate(db);
            Object.DestroyImmediate(stick);
        }
    }
}

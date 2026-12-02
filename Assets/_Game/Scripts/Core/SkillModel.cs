using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>What the body and the head get better at. Each grows only from doing that thing.</summary>
    public enum Skill { Running, Strength, Swimming, Throwing, Hands, Gathering, Perception }

    [Serializable]
    public class SkillTuning
    {
        public float xpPerLevel = 20f;
        public int maxLevel = 10;
        [Tooltip("Each repeat of the same action gives less: gain = amount / (1 + repeats * this).")]
        public float repeatFalloff = 0.15f;
        [Tooltip("Game hours until one repeat is forgotten.")]
        public float repeatForgetHours = 1f;
        [Tooltip("The least an old habit still teaches (share of the full amount).")]
        public float minShare = 0.15f;
        public float nightFactor = 1.5f;
        public float firstTimeFactor = 2f;
        public float failureFactor = 1.5f;

        [Header("Effect at the highest level")]
        public float sprintBonus = 0.15f;
        public float carryBonus = 0.3f;
        public float swimBonus = 0.25f;
        [Tooltip("Aim error of a beginner's throw (degrees); gone at the highest level.")]
        public float beginnerThrowSpread = 2.5f;
        public float craftSpeedBonus = 0.4f;
        public float saveIngredientChance = 0.25f;
        public float extraYieldChance = 0.35f;
        public float gatherSpeedBonus = 0.3f;
    }

    [Serializable]
    public class SkillSave
    {
        public string skill;
        public float xp;
    }

    /// <summary>Hidden experience per skill. Pure C# for testing.</summary>
    public class SkillModel
    {
        private class Habit { public float repeats; public double hour; }

        private readonly SkillTuning tuning;
        private readonly float[] xp = new float[Enum.GetValues(typeof(Skill)).Length];
        private readonly Dictionary<string, Habit> habits = new Dictionary<string, Habit>();

        private readonly SkillProfile profile;

        /// <param name="profile">Start levels and XP cost per skill for the kind of person. Null = everyone equal.</param>
        public SkillModel(SkillTuning tuning, SkillProfile profile = null)
        {
            this.tuning = tuning;
            this.profile = profile ?? SkillProfile.Neutral;
            ResetToStart();
        }

        /// <summary>XP one step of the level curve costs for this skill (people differ in how fast they learn).</summary>
        private float PerLevel(Skill s) => tuning.xpPerLevel * profile.XpCost(s);

        private void ResetToStart()
        {
            for (int i = 0; i < xp.Length; i++)
            {
                int start = Mathf.Clamp(profile.StartLevel((Skill)i), 0, tuning.maxLevel);
                xp[i] = start * start * PerLevel((Skill)i);
            }
        }

        public float Xp(Skill s) => xp[(int)s];
        public int MaxLevel => tuning.maxLevel;
        public int Level(Skill s) => Mathf.Min(tuning.maxLevel, Mathf.FloorToInt(Mathf.Sqrt(Xp(s) / PerLevel(s))));
        public float Progress01(Skill s)
        {
            int level = Level(s);
            if (level >= tuning.maxLevel) return 1f;
            float lower = level * level * PerLevel(s);
            float upper = (level + 1) * (level + 1) * PerLevel(s);
            return upper <= lower ? 0f : Mathf.Clamp01((Xp(s) - lower) / (upper - lower));
        }
        /// <summary>0 = beginner, 1 = the highest level.</summary>
        public float Level01(Skill s) => tuning.maxLevel <= 0 ? 0f : Level(s) / (float)tuning.maxLevel;

        public float SprintFactor => 1f + Level01(Skill.Running) * tuning.sprintBonus;
        public float CarryFactor => 1f + Level01(Skill.Strength) * tuning.carryBonus;
        public float SwimFactor => 1f + Level01(Skill.Swimming) * tuning.swimBonus;
        /// <summary>Degrees of aim error that practice has not removed yet.</summary>
        public float ThrowSpread => tuning.beginnerThrowSpread * (1f - Level01(Skill.Throwing));
        public float CraftSpeed => 1f + Level01(Skill.Hands) * tuning.craftSpeedBonus;
        public float SaveIngredientChance => Level01(Skill.Hands) * tuning.saveIngredientChance;
        public float ExtraYieldChance => Level01(Skill.Gathering) * tuning.extraYieldChance;
        public float GatherSpeed => 1f + Level01(Skill.Gathering) * tuning.gatherSpeedBonus;
        public float Perception01 => Level01(Skill.Perception);

        /// <summary>Learns from one action. New things, the night and failures teach more. Returns the XP gained.</summary>
        public float Practice(Skill s, string action, float amount, double now, bool night = false, bool failed = false)
        {
            if (amount <= 0f) return 0f;
            string key = s + ":" + action;
            float factor = 1f;
            if (!habits.TryGetValue(key, out var h))
            {
                habits[key] = h = new Habit { hour = now };
                factor = tuning.firstTimeFactor;
            }
            else if (tuning.repeatForgetHours > 0f)
                h.repeats = Mathf.Max(0f, h.repeats - (float)(now - h.hour) / tuning.repeatForgetHours);
            factor *= Mathf.Max(tuning.minShare, 1f / (1f + h.repeats * tuning.repeatFalloff));
            if (night) factor *= tuning.nightFactor;
            if (failed) factor *= tuning.failureFactor;
            h.repeats++;
            h.hour = now;
            float gain = amount * factor;
            xp[(int)s] += gain;
            return gain;
        }

        public void Capture(List<SkillSave> into)
        {
            for (int i = 0; i < xp.Length; i++)
                into.Add(new SkillSave { skill = ((Skill)i).ToString(), xp = xp[i] });
        }

        public void Restore(List<SkillSave> from)
        {
            ResetToStart();
            habits.Clear();
            if (from == null) return;
            foreach (var s in from)
                if (Enum.TryParse(s.skill, out Skill skill) && s.xp > 0f && !float.IsInfinity(s.xp))
                    xp[(int)skill] = Mathf.Max(xp[(int)skill], s.xp); // never below the level this kind of person starts at
        }
    }
}

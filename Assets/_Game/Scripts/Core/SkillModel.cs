using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Core
{
    // Creativity is appended so the names and numeric values of existing skills remain stable.
    /// <summary>What the body and mind get better at. Each grows only from doing that thing.</summary>
    public enum Skill { Running, Strength, Swimming, Throwing, Hands, Gathering, Perception, Creativity }

    [Serializable]
    public class SkillProgression
    {
        [Min(0.01f)] public float xpPerLevel = 20f;
        [Min(1)] public int maxLevel = 10;
    }

    [Serializable]
    public class SkillTuning
    {
        [Header("XP required and maximum level for each skill")]
        public SkillProgression running = new SkillProgression { xpPerLevel = 14f, maxLevel = 8 };
        public SkillProgression strength = new SkillProgression { xpPerLevel = 22f, maxLevel = 6 };
        public SkillProgression swimming = new SkillProgression { xpPerLevel = 8f, maxLevel = 5 };
        public SkillProgression throwing = new SkillProgression { xpPerLevel = 12f, maxLevel = 7 };
        public SkillProgression hands = new SkillProgression { xpPerLevel = 18f, maxLevel = 9 };
        public SkillProgression gathering = new SkillProgression { xpPerLevel = 10f, maxLevel = 10 };
        public SkillProgression perception = new SkillProgression { xpPerLevel = 26f, maxLevel = 4 };
        public SkillProgression creativity = new SkillProgression { xpPerLevel = 20f, maxLevel = 3 };

        private static readonly SkillProgression Fallback = new SkillProgression { xpPerLevel = 20f, maxLevel = 5 };

        public SkillProgression GetProgression(Skill skill)
        {
            SkillProgression progression;
            switch (skill)
            {
                case Skill.Running: progression = running; break;
                case Skill.Strength: progression = strength; break;
                case Skill.Swimming: progression = swimming; break;
                case Skill.Throwing: progression = throwing; break;
                case Skill.Hands: progression = hands; break;
                case Skill.Gathering: progression = gathering; break;
                case Skill.Perception: progression = perception; break;
                case Skill.Creativity: progression = creativity; break;
                default: progression = null; break;
            }
            return progression ?? Fallback;
        }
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
        public float swingSpeedBonus = 0.2f;
        public float chopPowerBonus = 0.5f;
        [Tooltip("Faster bow draw, and longer steady at full draw.")]
        public float drawSpeedBonus = 0.4f;
        [Tooltip("Longer life of a carried ember at the highest Hands level (packed tighter in the fungus).")]
        public float emberLifeBonus = 0.3f;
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
        private float PerLevel(Skill s) => Mathf.Max(0.01f, Progression(s).xpPerLevel) * profile.XpCost(s);

        public static readonly int Count = Enum.GetValues(typeof(Skill)).Length;

        /// <summary>XP this kind of person starts with in a skill (their head start).</summary>
        public float StartXp(Skill s)
        {
            int start = Mathf.Clamp(profile.StartLevel(s), 0, MaxLevel(s));
            return start * start * PerLevel(s);
        }

        private void ResetToStart()
        {
            for (int i = 0; i < xp.Length; i++) xp[i] = StartXp((Skill)i);
        }

        public float Xp(Skill s) => xp[(int)s];

        /// <summary>Adds raw experience without simulating an in-game action.</summary>
        public void AddXp(Skill s, float amount)
        {
            if (amount == 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            float total = xp[(int)s] + amount;
            if (float.IsNaN(total) || float.IsInfinity(total)) return;
            xp[(int)s] = Mathf.Max(0f, total);
        }

        /// <summary>Sets the exact raw XP value for a skill.</summary>
        public void SetXp(Skill s, float amount)
        {
            if (amount < 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            xp[(int)s] = amount;
        }

        /// <summary>Adds or removes levels while retaining progress within the current level.</summary>
        public bool AddLevels(Skill s, int amount)
        {
            if (amount == 0) return false;

            int currentLevel = Level(s);
            long targetLong = (long)currentLevel + amount;
            if (targetLong < 0 || targetLong > MaxLevel(s)) return false;

            int targetLevel = (int)targetLong;
            // At the maximum level there is no meaningful progress toward another level.
            float progress = currentLevel >= MaxLevel(s) ? 0f : Progress01(s);
            SetLevel(s, targetLevel);

            if (targetLevel < MaxLevel(s))
            {
                float xpPerLevel = PerLevel(s);
                float lower = targetLevel * (float)targetLevel * xpPerLevel;
                float upper = (targetLevel + 1f) * (targetLevel + 1f) * xpPerLevel;
                xp[(int)s] = Mathf.Lerp(lower, upper, progress);
            }
            return true;
        }

        /// <summary>Sets an exact level and clears progress toward the next level.</summary>
        public void SetLevel(Skill s, int level)
        {
            int targetLevel = Mathf.Clamp(level, 0, MaxLevel(s));
            float xpPerLevel = PerLevel(s);
            xp[(int)s] = targetLevel * (float)targetLevel * xpPerLevel;
        }
        private SkillProgression Progression(Skill s) => tuning.GetProgression(s);
        public int MaxLevel(Skill s) => Mathf.Max(1, Progression(s).maxLevel);
        public int Level(Skill s)
        {
            float xpPerLevel = PerLevel(s);
            return Mathf.Min(MaxLevel(s), Mathf.FloorToInt(Mathf.Sqrt(Xp(s) / xpPerLevel)));
        }
        public float Progress01(Skill s)
        {
            float xpPerLevel = PerLevel(s);
            int maxLevel = MaxLevel(s);
            int level = Level(s);
            if (level >= maxLevel) return 1f;
            float lower = level * level * xpPerLevel;
            float upper = (level + 1) * (level + 1) * xpPerLevel;
            return upper <= lower ? 0f : Mathf.Clamp01((Xp(s) - lower) / (upper - lower));
        }
        /// <summary>0 = beginner, 1 = the highest level for this skill.</summary>
        public float Level01(Skill s)
        {
            int maxLevel = MaxLevel(s);
            return maxLevel <= 0 ? 0f : Level(s) / (float)maxLevel;
        }

        public float SprintFactor => 1f + Level01(Skill.Running) * tuning.sprintBonus;
        public float CarryFactor => 1f + Level01(Skill.Strength) * tuning.carryBonus;
        public float SwimFactor => 1f + Level01(Skill.Swimming) * tuning.swimBonus;
        /// <summary>Degrees of aim error that practice has not removed yet.</summary>
        public float SwingSpeed => 1f + Level01(Skill.Strength) * tuning.swingSpeedBonus;
        public float ChopPower => 1f + Level01(Skill.Strength) * tuning.chopPowerBonus;
        public float DrawSpeed => 1f + Level01(Skill.Strength) * tuning.drawSpeedBonus;
        public float ThrowSpread => tuning.beginnerThrowSpread * (1f - Level01(Skill.Throwing));
        public float CraftSpeed => 1f + Level01(Skill.Hands) * tuning.craftSpeedBonus;
        public float SaveIngredientChance => Level01(Skill.Hands) * tuning.saveIngredientChance;
        public float ExtraYieldChance => Level01(Skill.Gathering) * tuning.extraYieldChance;
        /// <summary>Share of a knapped blade's durability these hands get out of the stone.</summary>
        public float KnapQuality => 0.75f + 0.25f * Level01(Skill.Hands);
        public float DrillSpeed => 1f + 0.5f * Level01(Skill.Hands);
        public float EmberLife => 1f + Level01(Skill.Hands) * tuning.emberLifeBonus;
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

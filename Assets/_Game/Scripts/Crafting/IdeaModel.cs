using System;
using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Crafting
{
    [Serializable]
    public class IdeaTuning
    {
        [Tooltip("A bonus idea's chance grows by this share at the highest perception.")]
        public float perceptionChanceBonus = 1f;
        [Tooltip("The wait before an idea shrinks by this share at the highest perception.")]
        public float perceptionDelayCut = 0.6f;
        [Tooltip("The deadline shrinks by this share at the highest perception (never grows past the recipe's maximum).")]
        public float perceptionDeadlineCut = 0.4f;
        [Tooltip("Added to the chance after each miss.")]
        public float missBonus = 0.1f;
        [Tooltip("The same cue again within this many game hours counts for little.")]
        public float repeatHours = 0.5f;
        public float repeatShare = 0.2f;
        public float hungryFactor = 0.7f;
        public float coldFactor = 0.7f;
        public float calmByFireFactor = 1.3f;

        [Header("Ideas out of nowhere")]
        [Tooltip("Seconds of doing nothing before the mind starts to wander.")]
        public float restAfterSeconds = 8f;
        public float restChancePerHour = 0.04f;
        public float restByFireFactor = 2f;
        [Tooltip("Share of the resting chance while busy.")]
        public float busyShare = 0.02f;
        [Tooltip("Chance per second that two things lying side by side in the bag suggest something.")]
        public float neighbourChancePerSecond = 0.002f;

        [Header("Sleep: chance per possible idea of waking with it")]
        public float sleepBaseChance = 0.12f;
        public float sleepShelterFactor = 1.5f;
        public float sleepByFireFactor = 1.5f;
        public float sleepColdFactor = 0.5f;
        [Tooltip("At the top Creativity level, ideas in sleep come this much more often (0.8 = 80% more).")]
        public float sleepCreativityBonus = 0.8f;
    }

    [Serializable]
    public class IdeaSave
    {
        public string recipe;
        public double materialsSinceHour = -1;
        public double dueHour = -1;
        public float missBonus;
    }

    /// <summary>
    /// Decides when an idea comes to mind. Certain ideas (survival basics) never roll dice; bonus ideas may miss,
    /// and every miss helps the next time. An idea arrives after a short wait, and no later than the recipe's
    /// deadline, counted from the moment its materials were first in the bag. Pure C# for testing.
    /// </summary>
    public class IdeaModel
    {
        private class State
        {
            public double materialsSince = -1, due = -1;
            public float missBonus;
            public readonly Dictionary<CueType, double> lastCue = new Dictionary<CueType, double>();
        }

        private readonly IdeaTuning tuning;
        private readonly Dictionary<string, State> states = new Dictionary<string, State>();

        public IdeaModel(IdeaTuning tuning) => this.tuning = tuning;

        private State Of(RecipeDefinition r)
        {
            if (!states.TryGetValue(r.id, out var s)) states[r.id] = s = new State();
            return s;
        }

        public bool IsPending(RecipeDefinition r) => states.TryGetValue(r.id, out var s) && s.due >= 0;

        /// <summary>How calm the player is: hunger and cold crowd ideas out, a fire helps.</summary>
        public float Calm(bool hungry, bool cold, bool byFire) =>
            (hungry ? tuning.hungryFactor : 1f) * (cold ? tuning.coldFactor : 1f) * (byFire ? tuning.calmByFireFactor : 1f);

        /// <summary>Something happened. Returns true when the idea is now on its way.</summary>
        public bool Cue(RecipeDefinition r, CueType cue, bool hasMaterials, double now, float perception01, float calm,
            Func<float> random)
        {
            if (!r.Listens(cue, hasMaterials)) return false;
            var s = Of(r);
            if (!r.certain)
            {
                if (s.due >= 0) return true;
                bool repeat = s.lastCue.TryGetValue(cue, out double last) && now - last < tuning.repeatHours;
                s.lastCue[cue] = now;
                float share = repeat ? tuning.repeatShare : 1f;
                float chance = (r.chance * (1f + perception01 * tuning.perceptionChanceBonus) * calm + s.missBonus) * share;
                if (random() >= chance)
                {
                    s.missBonus += tuning.missBonus * share;
                    return false;
                }
            }
            Schedule(r, now, perception01);
            return true;
        }

        /// <summary>Puts the idea on its way without any roll (a quiet moment, a lucky look in the bag).</summary>
        public void Schedule(RecipeDefinition r, double now, float perception01)
        {
            double wait = r.delayMinutes / 60.0 * (1f - perception01 * tuning.perceptionDelayCut);
            var s = Of(r);
            if (s.due < 0 || now + wait < s.due) s.due = now + wait;
        }

        /// <summary>Hours from first holding the materials until the idea is sure to come.</summary>
        public float Deadline(RecipeDefinition r, float perception01) =>
            r.deadlineHours * (1f - perception01 * tuning.perceptionDeadlineCut);

        /// <summary>True when the idea has arrived: its wait is over, or its deadline has passed.</summary>
        public bool Arrived(RecipeDefinition r, bool hasMaterials, double now, float perception01)
        {
            var s = Of(r);
            if (hasMaterials && s.materialsSince < 0) s.materialsSince = now;
            if (s.due >= 0 && now >= s.due) return true;
            return r.deadlineHours > 0f && s.materialsSince >= 0 && now - s.materialsSince >= Deadline(r, perception01);
        }

        public void Forget(RecipeDefinition r) => states.Remove(r.id);

        /// <summary>Chance of waking with this idea: base x place x quality of sleep x the idea itself.</summary>
        public float SleepChance(RecipeDefinition r, bool sheltered, bool byFire, bool cold, float quality01) =>
            Mathf.Clamp01(tuning.sleepBaseChance * (sheltered ? tuning.sleepShelterFactor : 1f)
                * (byFire ? tuning.sleepByFireFactor : 1f) * (cold ? tuning.sleepColdFactor : 1f)
                * Mathf.Clamp01(quality01) * r.sleepFactor);

        /// <summary>At most one idea per sleep: the first possible idea, in random order, that wins its roll.</summary>
        public RecipeDefinition PickSleepIdea(IList<RecipeDefinition> possible, bool sheltered, bool byFire, bool cold,
            float quality01, float creativity01, Func<float> random)
        {
            var order = new List<RecipeDefinition>(possible);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = Mathf.Min(i, (int)(random() * (i + 1)));
                (order[i], order[j]) = (order[j], order[i]);
            }
            foreach (var r in order)
                if (random() < SleepChance(r, sheltered, byFire, cold, quality01) * (1f + creativity01 * tuning.sleepCreativityBonus)) return r;
            return null;
        }

        public void Capture(List<IdeaSave> into)
        {
            foreach (var kv in states)
                into.Add(new IdeaSave
                {
                    recipe = kv.Key, materialsSinceHour = kv.Value.materialsSince,
                    dueHour = kv.Value.due, missBonus = kv.Value.missBonus
                });
        }

        public void Restore(List<IdeaSave> from)
        {
            states.Clear();
            if (from == null) return;
            foreach (var i in from)
                if (!string.IsNullOrEmpty(i.recipe))
                    states[i.recipe] = new State { materialsSince = i.materialsSinceHour, due = i.dueHour, missBonus = i.missBonus };
        }
    }
}

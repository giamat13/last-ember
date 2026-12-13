using System;
using System.Collections.Generic;

namespace LastEmber.Core
{
    [Serializable]
    public class StatCount
    {
        public string id;
        public int count;
    }

    /// <summary>One character's statistics, saved with it. Old saves start at zero.</summary>
    [Serializable]
    public class PlayerStats
    {
        public double secondsPlayed;
        public int longestDays, deaths, jumps, meals, drinks, sleeps, firesLit, built;
        public float walked, ran, sneaked, swum, damageTaken, damageDealt;
        public List<StatCount> collected = new List<StatCount>();
        public List<StatCount> made = new List<StatCount>();
        public List<StatCount> kills = new List<StatCount>();
        public List<StatCount> killedBy = new List<StatCount>();

        public static void Add(List<StatCount> list, string id, int count = 1)
        {
            if (string.IsNullOrEmpty(id) || count <= 0) return;
            var entry = list.Find(e => e.id == id);
            if (entry == null) list.Add(new StatCount { id = id, count = count });
            else entry.count += count;
        }

        public static int Count(List<StatCount> list, string id) => list.Find(e => e.id == id)?.count ?? 0;
    }
}

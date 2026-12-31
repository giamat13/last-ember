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
        // added with the camp-look statistics; old saves start from here
        public int teas, joined, swaps, illnesses, nightsWithoutFire;
        public float coldest = NoCold, farthest, highest;
        public float campX, campZ; // where the last fire was lit
        public bool hasCamp;
        public const float NoCold = 999f;
        // cave paintings (#77); old saves: no cave marked, the rest is read from the numbers above
        public string myCave = "";
        public bool inWinter, winterSurvived, wolfTamed;
        public List<string> painted = new List<string>(); // added by the "painting" command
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

        /// <summary>Adds another world's numbers into these (the "All worlds" page).</summary>
        public void Merge(PlayerStats o)
        {
            secondsPlayed += o.secondsPlayed;
            longestDays = Math.Max(longestDays, o.longestDays);
            deaths += o.deaths; jumps += o.jumps; meals += o.meals; drinks += o.drinks; sleeps += o.sleeps;
            firesLit += o.firesLit; built += o.built; teas += o.teas; joined += o.joined; swaps += o.swaps;
            illnesses += o.illnesses; nightsWithoutFire += o.nightsWithoutFire;
            walked += o.walked; ran += o.ran; sneaked += o.sneaked; swum += o.swum;
            damageTaken += o.damageTaken; damageDealt += o.damageDealt;
            coldest = Math.Min(coldest, o.coldest);
            farthest = Math.Max(farthest, o.farthest);
            highest = Math.Max(highest, o.highest);
            foreach (var e in o.collected) Add(collected, e.id, e.count);
            foreach (var e in o.made) Add(made, e.id, e.count);
            foreach (var e in o.kills) Add(kills, e.id, e.count);
            foreach (var e in o.killedBy) Add(killedBy, e.id, e.count);
        }

        public static int Count(List<StatCount> list, string id) => list.Find(e => e.id == id)?.count ?? 0;
    }
}

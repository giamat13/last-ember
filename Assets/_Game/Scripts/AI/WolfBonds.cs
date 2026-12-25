using System.Collections.Generic;
using LastEmber.Core;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>
    /// Everyone who feeds a wolf. It is tame to each of them who fed it on enough days. The one who fed it most is its head
    /// and decides which of the others it listens to; who gets it in a swap takes over the count, so love stays but the say moves.
    /// </summary>
    public static class WolfBonds
    {
        /// <summary>What a save knows; older ones knew only the owner and who raised it.</summary>
        public static List<WolfBond> From(AnimalSave s)
        {
            var all = Copy(s.fedBy);
            if (all.Count > 0 || s.fedDays == 0) return all;
            all.Add(new WolfBond { id = s.owner ?? "", meals = s.fedDays, days = s.fedDays, lastDay = s.lastFedDay, trusts = s.tamedDay > 0, heard = true });
            if (s.given) all.Add(new WolfBond { id = s.firstOwner ?? "", trusts = true, nearHour = s.withFirstHour });
            return all;
        }

        public static List<WolfBond> Copy(List<WolfBond> all)
        {
            var copy = new List<WolfBond>();
            if (all != null) foreach (var b in all) if (b != null) copy.Add(JsonUtility.FromJson<WolfBond>(JsonUtility.ToJson(b)));
            return copy;
        }

        public static WolfBond Find(List<WolfBond> all, string id) => id == null ? null : all.Find(b => b.id == id);

        /// <summary>The bond with this one, a new one when there was none.</summary>
        public static WolfBond Get(List<WolfBond> all, string id)
        {
            var b = Find(all, id);
            if (b == null) all.Add(b = new WolfBond { id = id });
            return b;
        }

        public static WolfBond Meal(List<WolfBond> all, string id, int day)
        {
            var b = Get(all, id);
            b.meals++;
            if (b.days == 0 || b.lastDay != day) b.days++;
            b.lastDay = day;
            return b;
        }

        /// <summary>Who fed it most of those it is tame to; as much as the head is not enough to take over.</summary>
        public static string Head(List<WolfBond> all, string head)
        {
            int most = Find(all, head)?.meals ?? 0;
            foreach (var b in all) if (b.trusts && b.meals > most) { most = b.meals; head = b.id; }
            return head;
        }

        /// <summary>It goes from one to the other, who takes over the count and decides anew whom else it listens to.</summary>
        public static void Pass(List<WolfBond> all, string from, string to)
        {
            WolfBond f = Get(all, from), t = Get(all, to);
            t.meals = Mathf.Max(t.meals, f.meals);
            f.meals = 0;
            f.trusts = t.trusts = true;
            foreach (var b in all) b.heard = b == t;
        }
    }
}

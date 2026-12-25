using System;
using System.Collections.Generic;
using LastEmber.Core;

namespace LastEmber.Net
{
    /// <summary>
    /// Host: swaps between two players. Each shows what they offer; who agrees hands their things to the desk, and once both
    /// have agreed the desk passes them on. Any change of an offer, walking away or a lost connection gives everything back.
    /// </summary>
    public sealed class TradeDesk
    {
        public const int MaxStacks = 80; // more than a bag holds; lists from the network are not trusted beyond this
        private const int MaxKnows = 20000;

        /// <summary>The first four come from a player, the rest go to one.</summary>
        public enum Kind { Open, Offer, Agree, Leave, Asked, Began, Shown, Back, Done, Ended, Ask }

        [Serializable]
        public class Note
        {
            public int kind;
            public ulong with;
            public int version; // of an offer: which one is shown, or which one was agreed to
            public List<StackSave> things = new List<StackSave>();
            public bool wolf, agreed;
            public List<StackSave> asks = new List<StackSave>(); // what they would like to get
            public string knows; // all they know (with Open and Shown), so the other one sees what is new to them
            public string message;
        }

        private class Side { public ulong id; public bool sat, wolf, agreed; public int version; public List<StackSave> things = new List<StackSave>(), asks = new List<StackSave>(); public string knows; }
        private class Table
        {
            public Side a, b;
            public Side Of(ulong id) => a.id == id ? a : b.id == id ? b : null;
            public Side Other(Side s) => s == a ? b : a;
        }

        private readonly List<Table> tables = new List<Table>();
        private readonly Action<ulong, Note> send;
        private readonly Func<ulong, ulong, bool> near;
        private readonly Func<ulong, ulong, bool, bool, bool> passWolves; // a, b, a gives, b gives; false and nothing passed when a wolf is not there
        private readonly Action<ulong, List<StackSave>> dropBeside;

        /// <summary>A swap was made: the two, and what each of them gave.</summary>
        public Action<ulong, ulong, Note, Note> Swapped;

        public TradeDesk(Action<ulong, Note> send, Func<ulong, ulong, bool> near, Func<ulong, ulong, bool, bool, bool> passWolves, Action<ulong, List<StackSave>> dropBeside)
        {
            this.send = send; this.near = near; this.passWolves = passWolves; this.dropBeside = dropBeside;
        }

        public void Hear(ulong from, Note n)
        {
            if (n == null) return;
            n.things ??= new List<StackSave>();
            n.asks ??= new List<StackSave>();
            if (n.things.Count > MaxStacks || n.things.Exists(s => s == null || s.count <= 0)) return;
            if (n.asks.Count > MaxStacks || n.asks.Exists(s => s == null || s.count <= 0) || n.knows?.Length > MaxKnows) return;
            var t = tables.Find(x => x.Of(from) is Side s && s.sat);
            var me = t?.Of(from);
            var other = t?.Other(me);
            switch ((Kind)n.kind)
            {
                case Kind.Open: Open(from, n.with, t, n.knows); break;
                case Kind.Ask when t != null:
                    me.asks = n.asks;
                    Show(me, other);
                    break;
                case Kind.Offer when t != null:
                    GiveBack(t, null);
                    me.things = n.things; me.wolf = n.wolf; me.version++;
                    Show(me, other);
                    break;
                case Kind.Agree:
                    if (t == null || !other.sat || n.version != other.version || n.wolf != me.wolf || !Same(n.things, me.things)) { Back(from, n.things, null); break; }
                    me.things = n.things; me.agreed = true;
                    if (other.agreed) Pass(t); else Show(me, other);
                    break;
                case Kind.Leave when t != null: End(t, from); break;
            }
        }

        /// <summary>This player is not connected any more.</summary>
        public void Gone(ulong id)
        {
            foreach (var t in tables.FindAll(x => x.Of(id) != null))
            {
                var me = t.Of(id);
                if (me.agreed) dropBeside(t.Other(me).id, me.things);
                me.agreed = false;
                End(t, id);
            }
        }

        public IEnumerable<ulong> Seated()
        {
            foreach (var t in tables) { yield return t.a.id; yield return t.b.id; }
        }

        private void Open(ulong from, ulong with, Table now, string knows)
        {
            var t = tables.Find(x => x.Of(from) != null && x.Of(with) != null);
            if (now != null && now != t) End(now, from);
            if (from == with || !near(from, with)) { send(from, new Note { kind = (int)Kind.Ended, with = with }); return; }
            if (t == null)
            {
                tables.Add(t = new Table { a = new Side { id = from }, b = new Side { id = with } });
                send(with, new Note { kind = (int)Kind.Asked, with = from });
            }
            t.Of(from).sat = true;
            t.Of(from).knows = knows;
            if (!t.a.sat || !t.b.sat) return;
            send(t.a.id, new Note { kind = (int)Kind.Began, with = t.b.id });
            send(t.b.id, new Note { kind = (int)Kind.Began, with = t.a.id });
            Show(t.a, t.b);
            Show(t.b, t.a);
        }

        private void Show(Side s, Side to)
        {
            if (to.sat) send(to.id, new Note { kind = (int)Kind.Shown, with = s.id, version = s.version, things = s.things, wolf = s.wolf, agreed = s.agreed, asks = s.asks, knows = s.knows });
        }

        private void Back(ulong to, List<StackSave> things, string why) => send(to, new Note { kind = (int)Kind.Back, things = things, message = why });

        private void GiveBack(Table t, string why)
        {
            foreach (var s in new[] { t.a, t.b })
            {
                if (!s.agreed) continue;
                s.agreed = false;
                Back(s.id, s.things, why);
                Show(s, t.Other(s));
            }
        }

        private void End(Table t, ulong leaver)
        {
            tables.Remove(t);
            GiveBack(t, null);
            var other = t.Other(t.Of(leaver));
            if (other.sat) send(other.id, new Note { kind = (int)Kind.Ended, with = leaver });
        }

        private void Pass(Table t)
        {
            if (!near(t.a.id, t.b.id) || !passWolves(t.a.id, t.b.id, t.a.wolf, t.b.wolf)) { GiveBack(t, "msg.person.trade.gone"); return; }
            tables.Remove(t);
            var a = new Note { kind = (int)Kind.Done, with = t.b.id, things = t.b.things, wolf = t.b.wolf };
            var b = new Note { kind = (int)Kind.Done, with = t.a.id, things = t.a.things, wolf = t.a.wolf };
            send(t.a.id, a);
            send(t.b.id, b);
            Swapped?.Invoke(t.a.id, t.b.id, b, a);
        }

        /// <summary>The same things in the same numbers: nobody agrees with something else than they showed.</summary>
        private static bool Same(List<StackSave> x, List<StackSave> y)
        {
            var left = new Dictionary<string, int>();
            foreach (var s in x) left[s.item ?? ""] = left.TryGetValue(s.item ?? "", out int n) ? n + s.count : s.count;
            foreach (var s in y) left[s.item ?? ""] = left.TryGetValue(s.item ?? "", out int n) ? n - s.count : -s.count;
            foreach (int n in left.Values) if (n != 0) return false;
            return true;
        }
    }
}

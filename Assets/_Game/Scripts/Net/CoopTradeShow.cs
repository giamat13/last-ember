using System;
using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Every swap that went through is shown (<see cref="TradeShow"/>): the host tells all computers who swapped what with whom.
    /// Between two players, with a person of the tribe, or between two of them.
    /// </summary>
    public static class CoopTradeShow
    {
        private const string Channel = "tradeshow", PersonPrefix = "person:";
        private const int MaxThings = 5; // lists from the network are not trusted beyond this

        [Serializable] private class Part { public string who; public bool wolf; public List<string> items = new List<string>(); public List<int> counts = new List<int>(); }
        [Serializable] private class Show { public Part a, b; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            PersonBrain.Swapped -= WithPerson;
            PersonBrain.Swapped += WithPerson;
            CoopNet.Listen(Channel, (from, text) =>
            {
                if (from != CoopNet.HostId || !CoopNet.IsGuest) return;
                try { Play(JsonUtility.FromJson<Show>(text)); } catch (ArgumentException) { }
            });
        }

        private static void WithPerson(string trader, PersonBrain person, PersonBrain.Deal deal)
        {
            var other = WolfMaster.Find(trader);
            if (other == null) return;
            string who = WolfMaster.IsPerson(trader) ? trader : WolfMaster.ClientOf(trader).ToString();
            Tell(Pack(who, deal.give, deal.giveWolf), Pack(WolfMaster.IdOf(person), deal.take, deal.takeWolf));
            float seconds = TradeShow.Seconds(TribeSettings.Instance, deal.give.Count, deal.take.Count, deal.giveWolf || deal.takeWolf);
            person.Meet(other.transform, seconds);
            if (other.Person != null) other.Person.Meet(person.transform, seconds);
        }

        /// <summary>Host: two players have swapped.</summary>
        public static void BetweenPlayers(ulong a, ulong b, TradeDesk.Note aGave, TradeDesk.Note bGave) =>
            Tell(Pack(a.ToString(), aGave.things, aGave.wolf), Pack(b.ToString(), bGave.things, bGave.wolf));

        private static Part Pack(string who, List<StackSave> things, bool wolf)
        {
            var part = new Part { who = who, wolf = wolf };
            foreach (var s in things)
            {
                if (Crafting.Knowledge.Is(s)) continue; // nothing to hold in the hand
                int i = part.items.IndexOf(s.item);
                if (i >= 0) part.counts[i] += s.count;
                else if (part.items.Count < MaxThings) { part.items.Add(s.item); part.counts.Add(s.count); }
            }
            return part;
        }

        private static void Tell(Part a, Part b)
        {
            var show = new Show { a = a, b = b };
            if (CoopNet.IsHost) CoopNet.SendToGuests(Channel, JsonUtility.ToJson(show));
            Play(show);
        }

        private static void Play(Show show)
        {
            var a = Side(show?.a);
            var b = Side(show?.b);
            if (a != null && b != null) TradeShow.Play(a, b);
        }

        private static TradeShow.Side Side(Part part)
        {
            var me = PlayerContext.Local;
            if (me == null || part == null || string.IsNullOrEmpty(part.who)) return null;
            var side = new TradeShow.Side { Wolf = part.wolf };
            if (part.who.StartsWith(PersonPrefix))
            {
                var p = PersonBrain.All.Find(x => x.Data.id == part.who.Substring(PersonPrefix.Length));
                if (p == null || p.IsDead) return null;
                side.Root = p.transform; side.Model = p.Model;
            }
            else if (!ulong.TryParse(part.who, out ulong client)) return null;
            else if (client == CoopNet.MyId) { side.Root = me.transform; side.Model = me.GetComponentInChildren<CharacterModel>(true); side.Me = me; }
            else
            {
                var other = CoopAvatar.Of(client);
                if (other == null || other.Down || other.Sleeping) return null;
                side.Root = other.transform; side.Model = other.Model;
            }
            for (int i = 0; i < part.items.Count && i < part.counts.Count && i < MaxThings; i++)
            {
                var item = me.Bag.Database.Get(part.items[i]);
                if (item != null) side.Gives.Add((item, Mathf.Max(1, part.counts[i])));
            }
            return side;
        }
    }
}

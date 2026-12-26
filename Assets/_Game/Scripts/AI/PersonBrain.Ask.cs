using System.Collections.Generic;
using System.Linq;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>You ask for one thing: they drop the rest, get it from the store, the land or the hunt, and bring it to you.</summary>
    public partial class PersonBrain
    {
        public const string AskFood = "food";
        private Transform asker; // who asked; after a load, the player at the host's computer

        public static string AskName(string what) => what == AskFood ? "person.ask.food" : "item:" + what;

        /// <summary>Ask for something, or (with null) say never mind.</summary>
        public void Ask(string what) => Send(Act.Ask, 0f, 0f, what);

        private void Asked(string what, Transform who)
        {
            DropWork();
            nextThink = nextLook = 0f;
            Data.asked = !string.IsNullOrEmpty(what) && System.Array.IndexOf(S.asks, what) >= 0 ? what : null;
            if (Data.asked == null) return;
            asker = who;
            Data.askedUntil = GameClock.TotalHours + S.askHours;
            Tribe.Say("msg.person.willbring", Data.name, AskName(what));
        }

        private bool AskedFor(ItemDefinition i) => Data.asked == AskFood ? Edible(i) : i.id == Data.asked;

        // the strong carry more home
        private int AskAmount => Mathf.RoundToInt((Data.asked == AskFood ? S.askFoods : S.askAmount) * (1f + Skills.Level01(Skill.Strength)));

        private int AskHeld => Bag.Slots.Where(s => s != null && s.item != null && AskedFor(s.item) && !s.IsSpoiled(GameClock.TotalHours)).Sum(s => s.count);

        /// <summary>True while they are busy with what you asked for.</summary>
        private bool Fetches()
        {
            if (Data.asked == null) return false;
            var me = PlayerContext.Local;
            Transform to = asker != null ? asker : me != null ? me.transform : null;
            if (to == null) return false;
            if (AskHeld < AskAmount && GameClock.TotalHours < Data.askedUntil)
            {
                Data.doing = "fetch";
                if (!Work(AtHome ? Data.post : to.position, S.workRadius) && chore == null) Stop();
                return true;
            }
            if (AskHeld == 0)
            {
                Tribe.Say("msg.person.nothing", Data.name, AskName(Data.asked));
                Data.asked = null;
                return false;
            }
            Data.doing = "bring";
            DropWork();
            if (Flat(to.position - transform.position) > 2f)
            {
                Lying = Crouched = false;
                Go(to.position, S.walkSpeed * 1.5f);
                return true;
            }
            Stop();
            var held = new List<ItemDefinition>(Bag.Slots.Where(s => s != null && s.item != null && AskedFor(s.item)).Select(s => s.item).Distinct());
            if (me != null && to == me.transform)
                foreach (var item in held) HandOver(me, item, Bag.Count(item));
            else
            {
                // a guest's bag is on their own computer: it goes down at their feet
                for (int i = 0; i < Bag.SlotCount; i++)
                    if (Bag[i] != null && AskedFor(Bag[i].item)) PutDown(Bag.TakeSlot(i, Bag[i].count));
                Tribe.Say("msg.person.brings", Data.name, AskName(Data.asked));
            }
            Data.asked = null;
            return true;
        }

        private Chore AskChore(Vector3 centre, float radius)
        {
            var c = Fetch(centre, AskedFor, AskAmount - AskHeld);
            if (c != null || !Daylight) return c;
            var item = Data.asked == AskFood ? null : Items.Get(Data.asked);
            if (item != null && (c = TakeFromLand(centre, radius, item)) != null) return c;
            // meat and skins come off a kill
            if (Data.asked == AskFood || System.Array.IndexOf(S.huntAsks, Data.asked) >= 0)
            {
                if ((c = CutUp(centre, radius)) != null) return c;
                if (Armed && (Data.asked != AskFood || UnityEngine.Random.value < 0.5f)) return Seek(centre) ? null : Search(centre, radius);
                if (Data.asked == AskFood) return Pick(centre, radius);
            }
            return Search(centre, radius);
        }
    }
}

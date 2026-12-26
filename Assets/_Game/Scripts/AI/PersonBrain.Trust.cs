using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>How close they have grown to you: food, care, shared hunts and fair swaps raise it, hunger and cold wear it down.</summary>
    // shortcut: one trust for the whole game, not one per player; split it if co-op players mind
    public partial class PersonBrain
    {
        private double lastTrustHour = -1;

        public bool IsKin => Data.trust >= S.kinAt;
        public static string TrustKey(float trust) => "person.trust." + (trust >= S.kinAt ? 2 : trust >= S.friendAt ? 1 : 0);

        /// <summary>The brave stand and fight; kin do too while you are beside them.</summary>
        private bool Stands => Data.brave || IsKin && Leader != null && Flat(Leader.position - transform.position) < S.togetherRange;

        private void Bond(float amount) => Data.trust = Mathf.Clamp(Data.trust + amount, 0f, 100f);

        private void GrowTrust()
        {
            double now = GameClock.TotalHours;
            if (lastTrustHour >= 0 && Data.miseryHours > 0f) Bond(-(float)(now - lastTrustHour) * S.trustMiseryPerHour);
            lastTrustHour = now;
            GiveGift(now);
        }

        /// <summary>A friend leaves you something to eat now and then, out of what they can spare.</summary>
        private void GiveGift(double now)
        {
            var me = PlayerContext.Local;
            if (Data.trust < S.friendAt || me == null || now < Data.giftHour || Flat(me.transform.position - transform.position) > S.giftRange) return;
            bool first = Data.giftHour <= 0;
            Data.giftHour = now + S.giftHours * (IsKin ? 0.5f : 1f);
            if (first) return;
            var food = FindItem(Bag, Edible);
            if (food == null || Bag.Count(food) < 2 || !Bag.Remove(food, 1)) return;
            PutDown(new Crafting.ItemStack(food, 1, now));
            Tribe.Say("msg.person.gift", Data.name, "item:" + food.id);
        }
    }
}

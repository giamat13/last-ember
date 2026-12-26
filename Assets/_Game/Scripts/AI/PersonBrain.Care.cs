using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>Real help to you: a herb when you are hurt, food when you are hungry, and what they gathered for you while at your side.</summary>
    // shortcut: only the player at the host's computer is looked after; guests need their vitals sent to the host
    public partial class PersonBrain
    {
        private float nextCare, nextHandOver;

        /// <summary>True while they are on their way to you with something.</summary>
        private bool Cares()
        {
            var me = PlayerContext.Local;
            if (me == null || me.Vitals.IsDead || prey != null) return false;
            float dist = Flat(me.transform.position - transform.position);
            if (dist > S.careRange) return false;
            var vitals = me.Vitals.Model;
            ItemStack give = null;
            int count = 1;
            if (Time.time >= nextCare)
            {
                if (vitals.IsWounded) give = Carried(Heals);
                if (give == null && vitals.Hunger < S.playerHungryBelow) give = Carried(i => Edible(i) && i.cookedResult == null) ?? Carried(Edible);
            }
            bool care = give != null;
            if (!care && Follows && Time.time >= nextHandOver)
            {
                // materials only: their tools, clothes, fire wood and meals stay with them
                give = Carried(i => i.toolType == ToolType.None && i.shoots == null && !i.IsArrow && !i.IsFood && !Heals(i)
                    && i.clothingSlot == ClothingSlot.None && i.extraSlots == 0 && i.burnMinutes <= 0f && Bag.Count(i) > S.keepEach / 2);
                if (give != null) count = Bag.Count(give.item) - S.keepEach / 2;
            }
            if (give == null) return false;
            if (dist > 2f)
            {
                Lying = Crouched = false;
                Go(me.transform.position, care ? S.runSpeed : S.walkSpeed * 1.5f);
                return true;
            }
            Stop();
            // the closer they are to you, the sooner they think of you again
            float again = 1f / (1f + Data.trust / 100f);
            if (care) nextCare = Time.time + S.careSeconds * again;
            else nextHandOver = Time.time + S.handOverSeconds * again;
            HandOver(me, give.item, count);
            return true;
        }

        private ItemStack Carried(System.Func<ItemDefinition, bool> fits)
        {
            foreach (var s in Bag.Slots)
                if (s != null && s.item != null && s.count > 0 && fits(s.item) && !s.IsSpoiled(GameClock.TotalHours)) return s;
            return null;
        }

        private void HandOver(PlayerContext me, ItemDefinition item, int count)
        {
            int given = 0;
            for (int i = 0; i < Bag.SlotCount && count > 0; i++)
            {
                if (Bag[i] == null || Bag[i].item != item) continue;
                var part = Bag.TakeSlot(i, Mathf.Min(count, Bag[i].count));
                int taken = me.Bag.Inventory.AddStack(part), left = part.count - taken;
                given += taken;
                count -= part.count;
                if (left <= 0) continue;
                part.count = left; // no room with you: it stays with them
                if (Bag.AddStack(part) < left) PutDown(part);
                break;
            }
            if (given == 0) return;
            GameEvents.InventoryChanged();
            hands.Swing(true, 0.6f);
            Tribe.Say("msg.person.brings", Data.name, "item:" + item.id);
        }
    }
}

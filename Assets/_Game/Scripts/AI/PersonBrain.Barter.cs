using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>Standing face to face while things change hands, and swapping with the others of the tribe.</summary>
    public partial class PersonBrain
    {
        // ---------- Face to face ----------

        private Transform facing;
        private float facingUntil;

        /// <summary>Host: they stand still, an arm's length from this one, while the hands are shaken and things are handed over.</summary>
        public void Meet(Transform with, float seconds)
        {
            if (IsProxy || IsDead || swimming) return;
            facing = with;
            facingUntil = Time.time + seconds;
        }

        private bool Meeting => facing != null && Time.time < facingUntil;

        private void StandWith()
        {
            Lying = Crouched = false;
            Stop();
            Vector3 to = facing.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > 3f) { facing = null; return; } // the other one has walked off
            if (dist < 0.05f) return;
            to /= dist;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 300f * Time.deltaTime);
            float off = dist - S.meetDistance;
            if (Mathf.Abs(off) > 0.04f && agent.isOnNavMesh) agent.Move(to * Mathf.Clamp(off, -Speed(S.walkSpeed) * Time.deltaTime, Speed(S.walkSpeed) * Time.deltaTime));
        }

        // ---------- With the others of the tribe ----------

        private PersonBrain partner;
        private bool asks; // the one who walks over and hands the deal in
        private float partnerUntil;
        private double nextBarter;

        private Barter.Trader AsTrader => new Barter.Trader { Bag = Bag, Hungry = Data.fed < S.eatsBelow, Hurt = Wounded, Creativity01 = Skills.Level01(Skill.Creativity) };

        private bool FreeToBarter => Data.joined && !IsProxy && !IsDead && !Lying && !swimming && prey == null && partner == null && !Meeting;

        /// <summary>Looks for someone close by who has what they need. True while they are busy with that.</summary>
        private bool Barters()
        {
            if (partner != null) return ToPartner();
            double now = GameClock.TotalHours;
            if (now < nextBarter || !FreeToBarter) return false;
            nextBarter = now + S.barterLookHours;
            foreach (var p in All)
                if (p != this && p.FreeToBarter && Flat(p.transform.position - transform.position) < S.barterRange && Barter.Find(AsTrader, p.AsTrader, S, now) != null)
                {
                    Pair(p);
                    return true;
                }
            return false;
        }

        /// <summary>The console and tests: these two look for a swap right now.</summary>
        public bool BarterNow(PersonBrain with)
        {
            if (!FreeToBarter || with == null || !with.FreeToBarter || Barter.Find(AsTrader, with.AsTrader, S, GameClock.TotalHours) == null) return false;
            Pair(with);
            return true;
        }

        private void Pair(PersonBrain p)
        {
            DropWork(); p.DropWork();
            partner = p; p.partner = this;
            asks = true; p.asks = false;
            partnerUntil = p.partnerUntil = Time.time + S.barterWalkSeconds;
        }

        private void Unpair()
        {
            if (partner != null) partner.partner = null;
            partner = null;
        }

        private bool ToPartner()
        {
            // the one they walk with has gone on, or something else came up
            bool leftBehind = Follows && Leader != null && Flat(Leader.position - transform.position) > S.barterRange;
            if (partner.partner != this || partner.IsDead || partner.Lying || partner.swimming || leftBehind || Time.time > partnerUntil) { Unpair(); return false; }
            Lying = Crouched = false;
            if (!asks) { Stop(); return true; }
            if (Flat(partner.transform.position - transform.position) > S.meetDistance + 0.6f) { Go(partner.transform.position, S.walkSpeed * S.workPace); return true; }
            Stop();
            var other = partner;
            Unpair();
            SwapWith(other);
            return true;
        }

        private void SwapWith(PersonBrain other)
        {
            double now = GameClock.TotalHours;
            var deal = Barter.Find(AsTrader, other.AsTrader, S, now); // the bags may have changed on the way
            // someone good with people finds the next swap sooner
            nextBarter = now + S.barterHours * Human.skills.XpCost(Skill.Creativity) / (1f + Skills.Level01(Skill.Creativity));
            other.nextBarter = System.Math.Max(other.nextBarter, now + S.barterHours * 0.5f);
            if (deal == null) return;
            var given = new List<StackSave>();
            foreach (var s in deal.give)
                for (int i = 0, left = s.count; i < Bag.SlotCount && left > 0; i++)
                {
                    if (Bag[i] == null || Bag[i].item.id != s.item || Bag[i].lit || Bag[i].IsSpoiled(now)) continue;
                    var part = Bag.TakeSlot(i, Mathf.Min(left, Bag[i].count));
                    left -= part.count;
                    given.Add(part.ToSave());
                }
            deal.give = given;
            var back = other.Swap(deal, 0f, WolfMaster.IdOf(this));
            foreach (var s in back.take)
            {
                var stack = s.ToStack(Items);
                if (stack == null) continue;
                int over = stack.count - Bag.AddStack(stack);
                if (over > 0) { stack.count = over; PutDown(stack); }
            }
            if (back.message != null && back.message != "msg.person.trade.full") return;
            string got = "item:" + deal.take[0].item;
            if (deal.give.Count > 0) Tribe.Say("msg.person.swapped", Data.name, other.Data.name, "item:" + deal.give[0].item, got);
            else Tribe.Say("msg.person.shared", other.Data.name, Data.name, got);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>Living together: they watch over the camp by turns, look after each other, pass on what they know,
    /// get out of the rain and keep a little of everything spare.</summary>
    public partial class PersonBrain
    {
        private float nextTribeCare;

        private static int Night => (int)((GameClock.TotalHours - 12.0) / 24.0);

        private bool SameCamp(PersonBrain p) => p != null && p.Data.joined && !p.IsDead && p.AtHome && Flat(p.Data.post - Data.post) < S.workRadius;

        /// <summary>One of them stays up each night, a different one every night. Somebody alone sleeps.</summary>
        private bool OnWatch()
        {
            if (!AtHome || !GameClock.IsNight) return false;
            var camp = CampIds();
            return camp.Count > 1 && camp[Mathf.Abs(Night) % camp.Count] == Data.id;
        }

        private List<string> CampIds() => All.Where(SameCamp).Select(p => p.Data.id).OrderBy(id => id, StringComparer.Ordinal).ToList();

        private Transform bedUnder; // the bed they are lying on

        /// <summary>Their own bed by home: each takes one, newest first, so the first one built stays free for you.</summary>
        private FurBed OwnBed()
        {
            int mine = CampIds().IndexOf(Data.id);
            if (mine < 0) return null;
            for (int i = PlacedStructures.All.Count - 1; i >= 0; i--)
            {
                var e = PlacedStructures.All[i];
                if (e.Instance == null || !e.Instance.TryGetComponent<FurBed>(out var bed) || Flat(bed.transform.position - Data.post) > S.homeRadius * 2f) continue;
                if (mine-- == 0) return bed;
            }
            return null;
        }

        /// <summary>Round the camp, stopping to look out.</summary>
        private void Patrol()
        {
            Data.doing = "watch";
            Lying = Crouched = false;
            if (!Arrived) { nextStroll = Time.time + UnityEngine.Random.Range(S.idleSeconds.x, S.idleSeconds.y); return; }
            if (Time.time < nextStroll) return;
            var r = UnityEngine.Random.insideUnitCircle.normalized * S.watchRadius;
            Go(Data.post + new Vector3(r.x, 0f, r.y), S.walkSpeed);
            nextStroll = Time.time + S.idleSeconds.y;
        }

        /// <summary>The careful sit the rain out under a roof; the brave work on in it.</summary>
        private bool KeepsDry()
        {
            if (!AtHome || Data.brave || Weather.Rain < S.shelterRain) return false;
            var roof = Closest<Shelter>(Data.post, S.homeRadius * 2f, _ => true);
            if (roof == null) return false;
            Vector3 inside = roof.transform.TransformPoint(roof.insideCenter);
            Data.doing = "shelter";
            Lying = false;
            if (Flat(inside - transform.position) > 1.2f) { Crouched = false; Go(inside, S.runSpeed); return true; }
            Stop();
            Crouched = true;
            return true;
        }

        /// <summary>
        /// Somebody hurt or starving within sight: a herb or food, from their own bag or a basket at home, until that one
        /// joins. Found while out with you they follow you; found near home they live there.
        /// </summary>
        private bool HelpsStranger()
        {
            if (Time.time < nextTribeCare || prey != null || Data.order == PersonOrder.Wait) return false;
            float sight = S.seesThings * (1f + Skills.Perception01);
            foreach (var p in All)
            {
                if (p == null || p.Data.joined || p.Data.visitor || p.IsDead || Flat(p.transform.position - transform.position) > sight) continue;
                System.Func<ItemDefinition, bool> what = Edible;
                if (p.Data.hurt) what = Heals;
                var give = Carried(what);
                var basket = give == null ? BasketWith(Data.order == PersonOrder.Live ? Data.post : transform.position, inv => FindItem(inv, what) != null) : null;
                if (give == null && basket == null) continue;
                Data.doing = "care";
                Vector3 at = give != null ? p.transform.position : basket.transform.position;
                if (Flat(at - transform.position) > 2f)
                {
                    Lying = Crouched = false;
                    Go(at, S.walkSpeed * 1.5f);
                    return true;
                }
                Stop();
                if (give == null)
                {
                    var found = FindItem(basket.Contents, what);
                    if (Bag.SpaceFor(found) <= 0 || !basket.Contents.Remove(found, 1)) return false;
                    Bag.Add(found, 1, GameClock.TotalHours);
                    return true;
                }
                var item = give.item;
                if (!Bag.Remove(item, 1)) return false;
                nextTribeCare = Time.time + S.lookSeconds;
                hands.Swing(true, 0.6f);
                var to = Follows && Leader != null ? Leader : transform;
                if (p.Data.hurt) p.Do(Act.Treat, item.healthChange, to);
                else p.Do(Act.Feed, item.hungerRestore, to);
                if (!p.Data.joined) return true;
                if (!Follows)
                {
                    p.Data.order = PersonOrder.Live;
                    p.Data.home = p.Data.post = Data.post;
                    p.Data.hasHome = true;
                    GameEvents.PersonJoined();
                }
                Tribe.Say("msg.person.rescues", Data.name);
                return true;
            }
            return false;
        }

        /// <summary>A herb for one of theirs who is hurt, food for one who is hungry.</summary>
        private bool CaresForTribe()
        {
            if (Time.time < nextTribeCare || prey != null) return false;
            foreach (var p in All)
            {
                if (p == this || p == null || !p.Data.joined || p.IsDead || Flat(p.transform.position - transform.position) > S.careRange) continue;
                ItemStack give = null;
                bool herb = p.Data.health < S.maxHealth * S.tribeHurtBelow && (give = Carried(Heals)) != null;
                // the last bite stays theirs
                if (!herb && p.Data.fed < S.eatsBelow) give = Carried(i => Edible(i) && Bag.Count(i) > 1);
                if (give == null) continue;
                Data.doing = "care";
                if (Flat(p.transform.position - transform.position) > 2f)
                {
                    Lying = Crouched = false;
                    Go(p.transform.position, S.walkSpeed * 1.5f);
                    return true;
                }
                Stop();
                var item = give.item;
                if (!Bag.Remove(item, 1)) return false;
                nextTribeCare = Time.time + S.careSeconds;
                if (herb) p.Data.health = Mathf.Min(S.maxHealth, p.Data.health + S.maxHealth * S.tribeHerbHeals * (0.5f + Skills.Level01(Skill.Hands)));
                else p.Eat(item.hungerRestore);
                hands.Swing(true, 0.6f);
                Tribe.Say("msg.person.cares", Data.name, p.Data.name);
                return true;
            }
            return false;
        }

        /// <summary>Over the evening meal they show each other one thing: a recipe or a food the other does not know.</summary>
        private void Teach()
        {
            foreach (var p in All)
            {
                if (p == this || !SameCamp(p) || Flat(p.transform.position - transform.position) > S.mealRange) continue;
                bool learned = false;
                foreach (var id in Book.KnownIds)
                    if (p.Book != null && p.Book.Learn(id)) { learned = true; break; }
                if (!learned)
                    foreach (var id in Data.foods)
                        if (p.LearnFood(id)) { learned = true; break; }
                if (!learned) continue;
                p.Version++;
                Tribe.Say("msg.person.teaches", Data.name, p.Data.name);
                return;
            }
        }

        private int Has(Vector3 centre, ItemDefinition item) => Bag.Count(item) + Stored(centre, i => i == item);

        private bool SpareShort(Vector3 centre, ItemDefinition item) => S.spares.Contains(item.id) && Stored(centre, i => i == item) < S.spareEach;

        /// <summary>A trip for something the camp has too little of by: a little of everything, for the day it is needed.</summary>
        private Chore Spare(Vector3 centre)
        {
            foreach (var item in S.spares.Select(id => Items.Get(id)).Where(i => i != null).OrderBy(i => Has(centre, i) + UnityEngine.Random.value))
            {
                if (Bag.SpaceFor(item) <= 0 || Has(centre, item) >= S.spareEach) continue;
                var c = TakeFromLand(centre, S.workRadius, item);
                if (c != null) return c;
            }
            return null;
        }

        private float nextGrab;

        /// <summary>Something useful right by their feet goes in the bag without stopping; keen eyes notice more of it.</summary>
        private void Grab()
        {
            if (Time.time < nextGrab || Bag.Load01 > S.fullBag) return;
            nextGrab = Time.time + 1f;
            var it = Spot<World.WorldItem>(transform.position, S.grabReach * (1f + Skills.Perception01), w => w.worldId >= 0 && w.item != null && Useful(w.item));
            if (it == null || !it.TakeInto(Bag)) return;
            hands.Swing(true, 0.5f);
            Practice(Skill.Gathering, "pickup");
        }

        private PersonJob trip; // the kind of trip they are on

        /// <summary>Somebody else is already at it (a store takes any number of hands).</summary>
        private bool Claimed(Component it) => !(it is Basket) && All.Any(p => p != this && p != null && p.chore != null && p.chore.On == it);


        /// <summary>"with you", and what they are busy with.</summary>
        public string Activity => Loc.Get("person.order." + (int)Data.order) + (string.IsNullOrEmpty(Data.doing) ? "" : ", " + Loc.Get("person.doing." + Data.doing));
    }
}

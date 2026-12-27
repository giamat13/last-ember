using System;
using System.Collections.Generic;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;
using UnityEngine.AI;

namespace LastEmber.AI
{
    /// <summary>
    /// What a person does with their day: the fire, cooking, gathering, making, building, traps and fishing. One chore at a
    /// time, by the player's own rules: things come out of the world and the bag, and take as long as their hands need.
    /// </summary>
    public partial class PersonBrain
    {
        private class Chore
        {
            public Component On;          // gone: the chore is over
            public bool Bound;
            public Vector3 At;
            public float Reach = 1.8f, Seconds = 1f, Left, GiveUpAt, StuckAt;
            public bool Stands;           // otherwise crouched over it
            public bool Search;           // walking about looking for something
            public ItemDefinition Tool;   // in the hand meanwhile
            public Func<bool> Do;         // true: once more
            public string What;           // person.doing.*
            public string Plan;           // what is being built
        }

        private Chore chore;
        private float nextLook, nextStroke, nextScan;
        private ItemDefinition inHand;
        private Taker taker;
        private readonly List<(Vector3 at, float until)> shunned = new List<(Vector3, float)>(); // could not get there, or nothing left

        private Taker Me => taker ??= new Taker
        {
            Body = transform,
            Give = (item, n) => Bag.Add(item, n, GameClock.TotalHours),
            Practice = (skill, action) => Practice(skill, action),
        };

        private Taker Hands()
        {
            Me.Bag = Bag; Me.Skills = Skills; Me.Items = Items; Me.Held = inHand;
            return taker;
        }

        private bool AtHome => Data.order == PersonOrder.Live;
        private bool Does(PersonJob job) => Data.job == job || Data.job == PersonJob.Any;
        private bool Daylight => !GameClock.IsNight && !cold;

        private void DropWork()
        {
            chore = null;
            prey = null;
            inHand = null;
        }

        /// <summary>Works around a spot. False when there is nothing to do now.</summary>
        private bool Work(Vector3 centre, float radius)
        {
            if (Data.job == PersonJob.Rest && Data.asked == null) { DropWork(); return false; }
            if (prey != null && Hunt(centre)) return true;
            if (chore == null)
            {
                if (Time.time < nextLook) return false;
                nextLook = Time.time + S.lookSeconds;
                chore = NextChore(centre, radius);
                if (chore == null && prey == null && AtHome && Daylight) chore = Search(centre, radius);
                if (chore == null) return prey != null;
                chore.Left = chore.Seconds;
                chore.GiveUpAt = Time.time + S.choreSeconds;
                chore.StuckAt = Time.time + 3f;
                inHand = chore.Tool;
            }
            var c = chore;
            Data.doing = Data.asked != null ? "fetch" : c.What;
            if ((c.Bound && c.On == null) || Time.time > c.GiveUpAt) { EndChore(Time.time > c.GiveUpAt); return true; }
            Lying = false;
            if (Flat(c.At - transform.position) > c.Reach)
            {
                Crouched = false;
                Go(c.At, S.walkSpeed * S.workPace);
                if (agent.velocity.sqrMagnitude > 0.05f) c.StuckAt = Time.time + 3f;
                else if (Time.time > c.StuckAt) { EndChore(true); return true; }
                Grab();
                if ((c.Search || c.What == "gather" || c.What == "wood") && Data.asked == null && Time.time > nextScan)
                {
                    nextScan = Time.time + 2f;
                    if (Seek(centre)) EndChore(false);
                }
                return true;
            }
            Stop();
            Vector3 to = c.At - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.04f) transform.rotation = Quaternion.LookRotation(to);
            Crouched = !c.Stands;
            if (Time.time >= nextStroke && !c.Search)
            {
                nextStroke = Time.time + S.strokeSeconds;
                hands.Swing(!c.Stands, S.strokeSeconds * 0.6f);
            }
            c.Left -= ThinkSeconds;
            if (c.Left > 0f) return true;
            if (c.Do())
            {
                c.Left = c.Seconds;
                c.GiveUpAt = Time.time + S.choreSeconds;
            }
            else EndChore(false);
            return true;
        }

        private void EndChore(bool failed)
        {
            if (failed && chore != null) Shun(chore.At);
            chore = null;
            inHand = null;
            Crouched = false;
        }

        private void Shun(Vector3 at)
        {
            shunned.RemoveAll(s => Time.time > s.until);
            shunned.Add((at, Time.time + S.shunSeconds));
        }

        private bool Shunned(Vector3 at) => shunned.Exists(s => Time.time < s.until && Flat(s.at - at) < 0.5f);

        // ---------- What next ----------

        private Chore NextChore(Vector3 centre, float radius)
        {
            bool mine = Data.job == PersonJob.Any;
            if (Data.asked != null) return AskChore(centre, radius); // what you asked for comes first
            Chore c = null;
            c = TendFire(centre, radius); // the fire is everyone's business, whatever their job
            if (c == null && Does(PersonJob.Cook)) c = Cook(centre, radius);
            if (c != null) return c;
            if (Daylight && (c = Arm(centre)) != null) return c;
            if ((c = FindFood(centre, radius)) != null || prey != null) return c; // nobody goes hungry
            if (AtHome && Daylight && (c = SetBasket(centre)) != null) return c;
            // no room left: put it by at home first, so nothing they kill or find is left behind
            if (AtHome && Bag.Load01 > S.fullBag && (c = Unload(centre)) != null) return c;
            if (Daylight && (c = PickUpThrown()) != null) return c;
            if ((mine && AtHome) || Data.job == PersonJob.Hunt || Data.job == PersonJob.Cook) c = CutUp(centre, radius) ?? TendTrap(centre, radius);
            if (c == null && AtHome && Daylight) c = TamePup(centre);
            if (c == null && AtHome && Data.talent == PersonTalent.Hunting) c = Build(centre, "snare");
            if (c == null && Does(PersonJob.Make)) c = (AtHome ? Build(centre) ?? MakeBasket(centre) : null) ?? Make(centre); // a fire and a roof before tools
            if (c == null && AtHome) c = Unload(centre);
            if (c != null || !Daylight) return c;
            bool full = Bag.Load01 > S.fullBag;
            // at your side they look for more of what you are picking up
            if (!AtHome && !full && Wanted != null && (mine || Data.job == PersonJob.Gather || Data.job == PersonJob.Wood))
            {
                c = TakeFromLand(centre, radius, Wanted) ?? (IsFuel(Wanted) ? Wood(centre, radius) : null);
                if (c != null) return c;
            }
            var job = Data.job;
            if (mine)
            {
                // a short breath between trips, shorter the stronger they are
                nextLook = Time.time + UnityEngine.Random.Range(S.busyRestSeconds.x, S.busyRestSeconds.y) / (1f + Skills.Level01(Skill.Strength));
                if (!AtHome) return full ? null : UnityEngine.Random.value < 0.5f ? Pick(centre, radius) : Wood(centre, radius); // with you: what is close by
                if (UnityEngine.Random.value < S.spareTripShare && (c = Spare(centre)) != null) return c;
                job = trip = NextTrip(centre);
            }
            switch (job)
            {
                case PersonJob.Hunt: return Armed ? Seek(centre) ? null : Search(centre, AtHome ? S.huntRadius * 0.7f : radius) : full ? null : Wood(centre, radius);
                case PersonJob.Fish: return full ? null : Fish(centre, Mathf.Max(radius, S.workRadius)) ?? Pick(centre, radius);
                case PersonJob.Gather: case PersonJob.Cook: return full ? null : Pick(centre, radius);
                case PersonJob.Make: return full ? null : UnityEngine.Random.value < 0.5f ? Pick(centre, radius) : Wood(centre, radius);
                default: return full ? null : Wood(centre, radius) ?? Search(centre, radius);
            }
        }

        /// <summary>
        /// They weigh it up: what the store is short of (more in winter), and how many are already after it. One thing badly
        /// short draws several of them; otherwise they spread out, so there is some of everything for when it is needed.
        /// </summary>
        private PersonJob NextTrip(Vector3 centre)
        {
            if (Fuel == null) return PersonJob.Wood; // never without something for the fire
            float foodShort = 0f, woodShort = 0f;
            if (BasketWith(centre, _ => true) != null)
            {
                int mouths = 0;
                foreach (var p in All) if (SameCamp(p)) mouths++;
                float winter = GameClock.Season == Season.Winter || GameClock.Season == Season.Autumn ? S.winterStock : 1f;
                foodShort = Mathf.Clamp01(1f - Stored(centre, Edible) / (S.storedFoodEach * Mathf.Max(1, mouths) * winter));
                woodShort = Mathf.Clamp01(1f - Stored(centre, IsFuel) / (S.storedFuel * winter));
            }
            int food = 0;
            foreach (var p in All) if (p != this && SameCamp(p) && IsFoodTrip(p.trip)) food++;
            var best = PersonJob.Wood;
            float top = 0f;
            foreach (var kind in S.anyJobs)
            {
                if (kind == PersonJob.Hunt && !Armed) continue; // nothing to hunt with
                bool feeds = IsFoodTrip(kind);
                int on = 0;
                foreach (var p in All) if (p != this && SameCamp(p) && p.trip == kind) on++;
                // the others after food count half: hunting and picking fill the same store
                float crowd = 1f + on + (feeds ? 0.5f * (food - on) : 0f);
                float want = S.idleWant + S.shortWant * (feeds ? foodShort : kind == PersonJob.Wood ? woodShort : 0f);
                float score = want / crowd * (kind == TalentJob ? S.talentWant : 1f) * UnityEngine.Random.Range(0.7f, 1.3f);
                if (score > top) { top = score; best = kind; }
            }
            return best;
        }

        private static bool IsFoodTrip(PersonJob kind) => kind == PersonJob.Hunt || kind == PersonJob.Gather || kind == PersonJob.Fish;

        private int Stored(Vector3 centre, Func<ItemDefinition, bool> what)
        {
            int count = 0;
            foreach (var e in PlacedStructures.All)
            {
                if (!e.Instance.TryGetComponent<Basket>(out var basket) || Flat(basket.transform.position - centre) > S.homeRadius * 2f) continue;
                foreach (var s in basket.Contents.Slots)
                    if (s != null && s.item != null && what(s.item) && !s.IsSpoiled(GameClock.TotalHours)) count += s.count;
            }
            return count;
        }

        private PersonJob TalentJob => Data.talent == PersonTalent.Hunting ? PersonJob.Hunt : Data.talent == PersonTalent.Cooking ? PersonJob.Gather : PersonJob.Wood;

        /// <summary>A walk to look around: nothing was close enough to see.</summary>
        private Chore Search(Vector3 centre, float radius)
        {
            var r = UnityEngine.Random.insideUnitCircle * radius;
            return new Chore { What = "look", At = centre + new Vector3(r.x, 0f, r.y), Reach = 3f, Seconds = 2f, Stands = true, Search = true, Do = () => false };
        }

        // ---------- The fire and the food ----------

        private T Closest<T>(Vector3 centre, float radius, Func<T, bool> fits) where T : Component
        {
            T best = null;
            float near = float.MaxValue;
            foreach (var e in PlacedStructures.All)
            {
                if (!e.Instance.TryGetComponent<T>(out var it) || Flat(it.transform.position - centre) > radius || Shunned(it.transform.position) || Claimed(it) || !fits(it)) continue;
                float d = Flat(it.transform.position - transform.position);
                if (d < near) { near = d; best = it; }
            }
            return best;
        }

        /// <summary>Good wood first; small stuff rather than letting the fire die.</summary>
        private ItemDefinition Fuel => FindLeast(Bag, i => IsFuel(i) && i.fuelMinutes >= S.goodFuelMinutes ? i.fuelMinutes : 0f)
            ?? FindLeast(Bag, i => IsFuel(i) ? i.fuelMinutes : 0f);

        private static bool IsFuel(ItemDefinition i) => i.toolType == ToolType.None && i.shoots == null && i.fuelMinutes > 0f;

        private static ItemDefinition FindLeast(Inventory from, Func<ItemDefinition, float> size)
        {
            ItemDefinition best = null;
            float least = float.MaxValue;
            foreach (var s in from.Slots)
            {
                float v = s != null && s.item != null ? size(s.item) : 0f;
                if (v > 0f && v < least) { least = v; best = s.item; }
            }
            return best;
        }

        private bool Raw(ItemDefinition i) => i.cookedResult != null;

        private Chore TendFire(Vector3 centre, float radius)
        {
            bool wanted = GameClock.IsNight || cold || FindItem(Bag, Raw) != null;
            var fire = Closest<Campfire>(centre, radius, f => f.IsLit ? !f.Eternal && f.Fuel01 < S.feedBelow
                : wanted && (WeatherSystemDry || LastEmber.Survival.Shelter.At(f.transform.position + Vector3.up * 0.3f) != null));
            if (fire == null) return null;
            if (fire.IsLit ? Fuel == null : !fire.HasStick(Bag))
                // from a basket, or else off the ground and the trees
                return Fetch(centre, IsFuel, 3) ?? (Daylight ? Loose(centre, radius, IsFuel) ?? Wood(centre, radius) : null);
            bool lights = !fire.IsLit;
            return new Chore
            {
                What = "fire",
                On = fire, Bound = true, At = fire.transform.position, Seconds = lights ? fire.LightSeconds / Skills.DrillSpeed : 1f,
                Do = () =>
                {
                    if (fire.IsLit) { fire.FeedFrom(Bag, Fuel); return fire.Fuel01 < S.feedBelow && Fuel != null; }
                    if (fire.LightFrom(Bag)) Practice(Skill.Hands, "fire");
                    return false;
                },
            };
        }

        private static bool WeatherSystemDry => Weather.Rain < 0.2f;

        private Chore Cook(Vector3 centre, float radius)
        {
            var fire = Closest<Campfire>(centre, radius, f => f.IsLit);
            if (fire == null) return null;
            if (FindItem(Bag, Raw) == null)
                return Data.job == PersonJob.Cook || Data.talent == PersonTalent.Cooking ? Fetch(centre, Raw, 5) : null;
            return new Chore
            {
                What = "cook",
                On = fire, Bound = true, At = fire.transform.position, Seconds = fire.CookSeconds,
                Do = () =>
                {
                    var raw = FindItem(Bag, Raw);
                    if (raw == null || !fire.IsLit || !Bag.Remove(raw, 1)) return false;
                    if (Bag.Add(raw.cookedResult, 1, GameClock.TotalHours) == 0) PutDown(new ItemStack(raw.cookedResult, 1, GameClock.TotalHours));
                    PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.5f);
                    Practice(Skill.Hands, raw.id);
                    return FindItem(Bag, Raw) != null;
                },
            };
        }

        private static bool Spear(ItemDefinition i) => i.throwable && i.toolType == ToolType.Spear;

        /// <summary>No weapon: a spear out of a basket, else one they make. Armed at home: a spare for the basket (Unload takes it there).</summary>
        private Chore Arm(Vector3 centre)
        {
            if (!Armed)
            {
                if (!AtHome) return MakeSpear(centre);
                return Fetch(centre, Spear, 1) ?? MakeSpear(centre);
            }
            int carried = 0;
            foreach (var s in Bag.Slots) if (s != null && s.item != null && Spear(s.item)) carried += s.count;
            return AtHome && carried == 1 && Stored(centre, Spear) == 0 && BasketWith(centre, _ => true) != null ? MakeSpear(centre) : null;
        }

        private Chore MakeSpear(Vector3 centre)
        {
            foreach (string id in S.makes)
            {
                var r = Book.FindRecipe(id);
                if (r != null && r.output != null && Spear(r.output) && Make(centre, id) is Chore c) return c;
            }
            return null;
        }

        /// <summary>Food for themself or a hungry one of theirs: out of a basket, else off the land, the hunt or the river.</summary>
        private Chore FindFood(Vector3 centre, float radius)
        {
            bool Starves(PersonBrain p) => p.Data.fed < S.eatsBelow && FindItem(p.Bag, Edible) == null;
            bool need = Starves(this) || FindItem(Bag, i => Edible(i) && Bag.Count(i) > 1) == null && All.Exists(p => p != this && SameCamp(p) && Starves(p));
            if (!need) return Rations(centre, radius);
            var c = Fetch(centre, Edible, 3);
            if (c != null || !Daylight) return c;
            float range = AtHome ? Mathf.Max(radius, S.workRadius) : radius;
            if ((c = Forage(centre, range)) != null) return c;
            if (Armed && Seek(centre)) return null; // the hunt is on
            return Fish(centre, range);
        }

        /// <summary>A little food to carry: they eat from the bag as soon as they are peckish, so it is filled up again.</summary>
        private Chore Rations(Vector3 centre, float radius)
        {
            int held = 0;
            foreach (var s in Bag.Slots) if (s != null && s.item != null && Edible(s.item) && !s.IsSpoiled(GameClock.TotalHours)) held += s.count;
            if (held >= S.keepFood) return null;
            return Fetch(centre, i => Edible(i) && Bag.SpaceFor(i) > 0, S.keepFood - held) ?? (Daylight ? Forage(centre, radius) : null);
        }

        private Chore Forage(Vector3 centre, float radius)
        {
            var plant = Spot<Harvestable>(centre, radius, h => h.Ready && h.gives != null && h.gives.IsFood && Useful(h.gives));
            if (plant == null) return null;
            return new Chore
            {
                What = "gather",
                On = plant, Bound = true, At = plant.transform.position, Reach = 2f, Seconds = Mathf.Max(0.5f, plant.holdSeconds) / Skills.GatherSpeed,
                Do = () => { plant.Take(Hands()); return plant.Ready && Useful(plant.gives); },
            };
        }

        private Chore CutUp(Vector3 centre, float radius)
        {
            if (!Carcass.HasEdge(Bag)) return null;
            Carcass body = null;
            float near = float.MaxValue;
            foreach (var a in AnimalsLying(centre, Mathf.Max(radius, AtHome && Does(PersonJob.Hunt) ? S.huntFollow : 0f)))
            {
                float d = Flat(a.transform.position - transform.position);
                if (d < near && !Shunned(a.transform.position) && a.TryGetComponent<Carcass>(out var c) && c.enabled && c.CanCut) { near = d; body = c; }
            }
            if (body == null) return null;
            return new Chore
            {
                What = "butcher",
                On = body, Bound = true, At = body.transform.position, Reach = 2.4f, Seconds = body.CutSeconds(Bag, Skills),
                Do = () =>
                {
                    if (!body.isActiveAndEnabled || !body.CanCut || !Carcass.HasEdge(Bag)) return false; // someone was faster
                    Practice(Skill.Gathering, "butcher");
                    return body.Cut(Hands()) && Bag.Load01 <= S.fullBag; // full: to camp, then back for the rest
                },
            };
        }

        private Chore TendTrap(Vector3 centre, float radius)
        {
            var trap = Closest<Trap>(centre, radius, t => t.CanTend(Bag));
            if (trap == null) return null;
            return new Chore
            {
                What = "trap",
                On = trap, Bound = true, At = trap.transform.position, Reach = 2f, Seconds = trap.TendSeconds(Skills, Human.carryMultiplier),
                Do = () => { if (trap.CanTend(Bag)) trap.Tend(Hands()); return false; },
            };
        }

        // ---------- A wolf of their own ----------

        private static int strayDay = -1;

        /// <summary>Someone with no wolf feeds a stray pup, a meal a day, until it is tame to them.</summary>
        private Chore TamePup(Vector3 centre)
        {
            string id = WolfMaster.IdOf(this);
            CompanionBrain pup = null;
            foreach (var a in AnimalBrain.All)
            {
                if (!(a is CompanionBrain w) || w.IsDead || !w.gameObject.activeInHierarchy) continue;
                if (w.Owner == id) { if (w.Tamed || w.FedToday) return null; pup = w; break; }
                if (w.Stray && w.Unfed && Flat(w.transform.position - centre) <= S.homeRadius * 2f && !Claimed(w)) pup = w;
            }
            if (pup == null)
            {
                if (strayDay == GameClock.Day) return null;
                strayDay = GameClock.Day; // one look a day for the whole tribe
                var spawner = FindAnyObjectByType<AnimalSpawner>();
                if (spawner != null && UnityEngine.Random.value < S.strayPupChance * (1f + S.strayPerceptionBonus * Skills.Perception01) && spawner.StrayPup(centre, S.strayPupRange))
                    Tribe.Say("msg.person.straypup");
                return null;
            }
            var meat = FindItem(Bag, i => pup.Kind.Eats(i.id));
            if (meat == null) return Fetch(centre, i => pup.Kind.Eats(i.id), 1);
            return new Chore
            {
                What = "tame",
                On = pup, Bound = true, At = pup.transform.position, Reach = 1.8f, Seconds = 3f,
                Do = () =>
                {
                    if (!pup.Unfed && pup.Owner != id || pup.FedToday || !Bag.Remove(meat, 1)) return false;
                    pup.Do(CompanionBrain.Act.Feed, Skills.Perception01, id);
                    if (pup.Tamed) GameEvents.Message(Loc.Format("msg.person.tamed", Data.name), MessageKind.Event);
                    return false;
                },
            };
        }

        // ---------- Baskets ----------

        private Basket BasketWith(Vector3 centre, Func<Inventory, bool> fits) => Closest<Basket>(centre, S.homeRadius * 2f, b => fits(b.Contents));

        /// <summary>Takes some of a thing out of a basket at home.</summary>
        private Chore Fetch(Vector3 centre, Func<ItemDefinition, bool> what, int most)
        {
            var basket = BasketWith(centre, inv => FindItem(inv, what) != null);
            if (basket == null) return null;
            return new Chore
            {
                What = "store",
                On = basket, Bound = true, At = basket.transform.position,
                Do = () =>
                {
                    for (int i = 0; i < basket.Contents.SlotCount && most > 0; i++)
                    {
                        var s = basket.Contents[i];
                        if (s == null || !what(s.item) || s.IsSpoiled(GameClock.TotalHours)) continue;
                        int n = Mathf.Min(most, s.count, Bag.SpaceFor(s.item));
                        if (n > 0) most -= Bag.AddStack(basket.Contents.TakeSlot(i, n));
                    }
                    return false;
                },
            };
        }

        /// <summary>Theirs to keep: tools, clothes, and a little of everything they work with.</summary>
        private int Keeps(ItemDefinition i) =>
            i.toolType != ToolType.None || i.shoots != null || i.IsArrow || i.clothingSlot != ClothingSlot.None || i.burnMinutes > 0f || i.extraSlots > 0 ? 1000
            : i.IsFood ? S.keepFood : S.keepEach;

        /// <summary>With a tribe store at home almost everything goes in: they keep a few meals, a herb, arrows, and one of each thing they use or wear.</summary>
        private int KeepsWithStore(ItemDefinition i) =>
            i.IsArrow ? 1000 : Heals(i) ? 1 : i.IsFood ? S.keepFood : i.toolType != ToolType.None || i.shoots != null || i.clothingSlot != ClothingSlot.None || i.extraSlots > 0 ? 1 : 0;

        /// <summary>What they carry goes into the tribe store or the baskets; without one, what lasts is put on a pile at home.</summary>
        private Chore Unload(Vector3 centre)
        {
            // into a store as soon as there is something to put by; onto a pile only when the bag weighs on them
            var hall = Closest<TribeStore>(centre, S.homeRadius * 2f, b => true);
            int Keep(ItemDefinition i) => Spear(i) ? (Bag[SpearSlot]?.item == i ? 1 : 0) : hall != null ? KeepsWithStore(i) : i.IsFood || i.toolType != ToolType.None ? Keeps(i) : SpareShort(centre, i) ? 1 : Mathf.Min(Keeps(i), S.keepAtHome);
            bool Spare(ItemStack s) => s != null && s.item != null && Bag.Count(s.item) > Keep(s.item);
            ItemStack first = null;
            foreach (var s in Bag.Slots) if (Spare(s)) { first = s; break; }
            if (first == null) return null;
            Basket basket = hall != null && hall.Contents.SpaceFor(first.item) > 0 ? hall : BasketWith(centre, inv => inv.SpaceFor(first.item) > 0);
            if (basket == null)
            {
                if (Bag.Load01 < S.unloadAt) return null;
                int lying = 0;
                foreach (var w in WorldItem.Dropped) if (w != null && Flat(w.transform.position - centre) < 5f) lying++;
                if (lying >= S.pileMost) return null;
            }
            var side = Quaternion.Euler(0f, Angle, 0f) * Vector3.forward * 2f;
            return new Chore
            {
                What = "store",
                On = basket, Bound = basket != null, At = basket != null ? basket.transform.position : centre + side,
                Do = () =>
                {
                    for (int i = 0; i < Bag.SlotCount; i++)
                    {
                        if (!Spare(Bag[i])) continue;
                        var item = Bag[i].item;
                        int n = Mathf.Min(Bag[i].count, Bag.Count(item) - Keep(item));
                        if (basket != null) n = Mathf.Min(n, basket.Contents.SpaceFor(item));
                        else if (item.IsFood && Bag.Load01 <= S.fullBag) continue; // it would only rot there
                        if (n <= 0) continue;
                        var s = Bag.TakeSlot(i, n);
                        if (basket != null) basket.Contents.AddStack(s); else PutDown(s);
                    }
                    return false;
                },
            };
        }

        // ---------- Gathering ----------

        private bool Useful(ItemDefinition i)
        {
            if (i == null || Bag.SpaceFor(i) <= 0) return false;
            bool strange = !string.IsNullOrEmpty(i.unknownName) && !Data.foods.Contains(i.id); // they leave alone what they do not know
            if (i.IsFood) return Edible(i) && !strange;
            return Bag.Count(i) < S.gatherEach;
        }

        private static readonly Collider[] seen = new Collider[512];

        private T Spot<T>(Vector3 centre, float radius, Func<T, bool> fits) where T : Component
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position, S.seesThings * (1f + Skills.Perception01), seen, ~0, QueryTriggerInteraction.Collide);
            T best = null;
            float near = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (seen[i] is TerrainCollider) continue;
                var it = seen[i].GetComponentInParent<T>();
                if (it == null || Flat(it.transform.position - centre) > radius) continue;
                float d = Flat(it.transform.position - transform.position);
                if (d >= near || Shunned(it.transform.position) || Claimed(it) || !fits(it)) continue;
                near = d; best = it;
            }
            return best;
        }

        /// <summary>Things the world made lie free for all; what somebody put down is left where it is.</summary>
        private Chore Loose(Vector3 centre, float radius, Func<ItemDefinition, bool> what)
        {
            var it = Spot<WorldItem>(centre, radius, w => w.worldId >= 0 && w.item != null && what(w.item) && Useful(w.item));
            if (it == null) return null;
            return new Chore
            {
                What = "gather",
                On = it, Bound = true, At = it.transform.position, Seconds = 0.8f / Skills.GatherSpeed,
                Do = () => { if (it.isActiveAndEnabled && it.TakeInto(Bag)) Practice(Skill.Gathering, "pickup"); return false; },
            };
        }

        private Chore Pick(Vector3 centre, float radius)
        {
            var plant = Spot<Harvestable>(centre, radius, h => h.Ready && Useful(h.gives));
            if (plant == null) return Loose(centre, radius, i => i.fuelMinutes < S.goodFuelMinutes) ?? Search(centre, radius);
            return new Chore
            {
                What = "gather",
                On = plant, Bound = true, At = plant.transform.position, Reach = 2f, Seconds = Mathf.Max(0.5f, plant.holdSeconds) / Skills.GatherSpeed,
                Do = () => { plant.Take(Hands()); return plant.Ready && Useful(plant.gives); },
            };
        }

        private Chore Wood(Vector3 centre, float radius)
        {
            int axe = FindSlot(i => i.toolType == ToolType.Axe ? 1f : 0f);
            if (axe < 0)
            {
                var loose = Loose(centre, radius, i => true);
                if (loose != null) return loose;
            }
            var world = WorldStreamer.Instance;
            var r = UnityEngine.Random.insideUnitCircle * radius;
            if (world == null || !world.TryNearestTree(centre + new Vector3(r.x, 0f, r.y), 20f, out var foot, out float trunk, out _) || Shunned(foot)) return null;
            var ground = world.TerrainAt(foot);
            var tree = ground != null ? ground.GetComponent<TreeBranches>() : null;
            if (tree == null) return null;
            Vector3 Bark() => foot + Vector3.up * 1.3f + Vector3.ProjectOnPlane(transform.position - foot, Vector3.up).normalized * trunk;
            var tool = axe >= 0 ? Bag[axe].item : null;
            return new Chore
            {
                What = "wood",
                On = tree, Bound = true, At = foot, Reach = trunk + 1.3f, Stands = true, Tool = tool,
                Seconds = tool != null ? S.strokeSeconds / Skills.SwingSpeed : world.Settings.branchHoldSeconds / Skills.GatherSpeed,
                Do = () =>
                {
                    int slot = tool != null ? FindSlot(i => i == tool ? 1f : 0f) : -1;
                    if (slot >= 0)
                    {
                        if (!tree.Chop(Hands(), Bark(), Human.carryMultiplier * Skills.ChopPower)) return false;
                        PlayerAudio.PlayAt(PlayerAudio.Sfx.Chop, foot + Vector3.up);
                        Practice(Skill.Strength, "chop");
                        Bag.WearSlot(slot);
                        return true;
                    }
                    if (tree.Break(Hands(), Bark())) return Bag.Load01 < S.fullBag;
                    Shun(foot);
                    return false;
                },
            };
        }

        // ---------- Fishing ----------

        private FishSpawner river;

        private Chore Fish(Vector3 centre, float radius)
        {
            int slot = FindSlot(i => i.toolType == ToolType.FishingRod ? 2f : i.toolType == ToolType.Spear ? 1f : 0f);
            if (slot < 0 || !RiverWater.HasWater || RiverWater.Frozen) return null;
            if (river == null) river = FindAnyObjectByType<FishSpawner>();
            if (river == null) return null;
            Fish fish = null;
            Vector3 shore = default;
            float near = float.MaxValue;
            foreach (var f in river.Alive)
            {
                float d = f != null ? Flat(f.transform.position - transform.position) : float.MaxValue;
                if (d >= near || Flat(f.transform.position - centre) > radius || Bag.SpaceFor(f.Definition.item) <= 0 || !Shore(f.transform.position, out var at) || Shunned(at)) continue;
                near = d; fish = f; shore = at;
            }
            if (fish == null) return null;
            var tool = Bag[slot].item;
            bool rod = tool.toolType == ToolType.FishingRod;
            return new Chore
            {
                What = "fish",
                On = fish, Bound = true, At = shore, Reach = 1f, Seconds = rod ? S.rodSeconds : S.spearFishSeconds, Stands = true, Tool = tool,
                Do = () =>
                {
                    if (!fish.isActiveAndEnabled || Flat(fish.transform.position - transform.position) > S.fishReach) return false;
                    Practice(rod ? Skill.Hands : Skill.Throwing, "fish");
                    int used = FindSlot(i => i == tool ? 1f : 0f);
                    if (used >= 0) Bag.WearSlot(used);
                    float chance = S.fishChance * (0.5f + Skills.Level01(rod ? Skill.Hands : Skill.Throwing));
                    if (UnityEngine.Random.value > chance || Bag.Add(fish.Definition.item, 1, GameClock.TotalHours) == 0)
                    {
                        if (!rod) fish.TakeHit(new HitInfo { Point = transform.position, Source = gameObject }); // it darts off
                        return false;
                    }
                    PlayerAudio.PlayAt(PlayerAudio.Sfx.HitFlesh, transform.position, 0.5f);
                    fish.Despawn();
                    return false;
                },
            };
        }

        /// <summary>Dry ground within reach of a fish.</summary>
        private static bool Shore(Vector3 fish, out Vector3 at)
        {
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = fish + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (i < 8 ? S.fishReach * 0.5f : S.fishReach * 0.9f);
                p.y = RiverWater.Level;
                if (NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas) && hit.position.y >= RiverWater.Level - 0.02f && Flat(hit.position - fish) < S.fishReach - 1f)
                { at = hit.position; return true; }
            }
            at = default;
            return false;
        }

        // ---------- Making and building ----------

        private bool HasEnough(ItemDefinition made)
        {
            if (made.clothingSlot != ClothingSlot.None) return Best(made.clothingSlot) is ItemDefinition on && on.insulationC >= made.insulationC;
            if (made.toolType == ToolType.Spear) return FindSlot(i => i.toolType == ToolType.Spear && i.damage >= made.damage ? 1f : 0f) >= 0;
            return Bag.Count(made) >= (made.maxStack > 1 && made.toolType == ToolType.None ? S.keepMade : 1);
        }

        private const string BasketId = "basket";

        private int BasketsAt(Vector3 centre)
        {
            int n = 0;
            foreach (var e in PlacedStructures.All) if (e.RecipeId == BasketId && Flat(e.Instance.transform.position - centre) < S.homeRadius * 2f) n++;
            return n;
        }

        private int BasketSlot()
        {
            for (int i = 0; i < Bag.BaseSlots; i++) if (Bag[i] != null && Bag[i].item.id == BasketId) return i;
            return -1;
        }

        private Chore MakeBasket(Vector3 centre) =>
            BasketsAt(centre) < S.homeBaskets && BasketSlot() < 0 ? Make(centre, BasketId) : null;

        /// <summary>A basket in the bag goes down by home, for everyone to fill.</summary>
        private Chore SetBasket(Vector3 centre)
        {
            if (BasketSlot() < 0 || BasketsAt(centre) >= S.homeBaskets) return null;
            var at = centre + Quaternion.Euler(0f, Angle, 0f) * Vector3.forward * UnityEngine.Random.Range(2.5f, 5f);
            if (!NavMesh.SamplePosition(at, out var spot, 1.5f, NavMesh.AllAreas)) return null;
            foreach (var e in PlacedStructures.All) if (Flat(e.Instance.transform.position - spot.position) < 1.5f) return null;
            return new Chore
            {
                What = "build",
                At = spot.position, Reach = 1.5f, Seconds = 2f,
                Do = () =>
                {
                    int i = BasketSlot();
                    if (i < 0 || BasketsAt(centre) >= S.homeBaskets) return false;
                    var item = Bag[i].item;
                    var go = Instantiate(item.placedPrefab, spot.position, Quaternion.Euler(0f, Angle, 0f));
                    var box = go.GetComponent<Basket>().Contents;
                    if (Bag.TryGetGroup(i, out int start, out int count))
                        for (int k = 0; k < count && k < box.SlotCount; k++)
                            if (Bag[start + k] != null) box.PutInSlot(k, Bag.TakeSlot(start + k, Bag[start + k].count));
                    Bag.TakeSlot(i, 1);
                    var s = new StructureSave { recipe = item.id, position = spot.position, yaw = go.transform.eulerAngles.y };
                    for (int k = 0; k < box.SlotCount; k++)
                        if (box[k] != null) s.contents.Add(new SlotSave { slot = k, stack = box[k].ToSave() });
                    GameEvents.StructureBuilt(s);
                    Tribe.Say("msg.person.built", Data.name, "recipe:" + BasketId);
                    return false;
                },
            };
        }

        private Chore Make(Vector3 centre, string only = null)
        {
            foreach (string id in S.makes)
            {
                var r = Book.FindRecipe(id);
                if (only != null && id != only || r == null || r.output == null || !Book.IsKnown(r) || only == null && HasEnough(r.output)) continue;
                // no room for it: it would drop, they would still have none, and make another, and another
                if (Bag.SpaceFor(r.output) < Mathf.Max(1, r.outputCount)) continue;
                if (!RecipeBook.CanCraft(r, Bag))
                {
                    var fetch = AtHome ? FetchFor(centre, r) ?? (only != null ? GatherFor(centre, r) : null) : null;
                    if (fetch != null) return fetch;
                    continue;
                }
                return new Chore
                {
                    What = "make",
                    At = transform.position, Seconds = r.craftSeconds / Skills.CraftSpeed,
                    Do = () =>
                    {
                        if (!RecipeBook.ConsumeIngredients(r, Bag)) return false;
                        var made = new ItemStack(r.output, Mathf.Max(1, r.outputCount), GameClock.TotalHours);
                        if (r.output.knapped) made.durabilityLeft = Mathf.RoundToInt(r.output.durability * Skills.KnapQuality);
                        if (Bag.AddStack(made) == 0) PutDown(made);
                        if (r.ingredients.Count > 0 && UnityEngine.Random.value < Skills.SaveIngredientChance) Bag.Add(r.ingredients[0].item, 1, GameClock.TotalHours);
                        PlayerAudio.PlayAt(PlayerAudio.Sfx.Craft, transform.position);
                        Practice(Skill.Hands, r.id, 3f);
                        return false;
                    },
                };
            }
            return null;
        }

        /// <summary>One missing ingredient out of the baskets, when they hold enough of it.</summary>
        private Chore FetchFor(Vector3 centre, RecipeDefinition r)
        {
            foreach (var need in r.ingredients)
            {
                int missing = need.count - need.Held(Bag);
                if (missing <= 0 || need.anySkin) continue;
                if (BasketWith(centre, inv => inv.Has(need.item, missing)) != null) return Fetch(centre, i => i == need.item, missing);
            }
            return null;
        }

        /// <summary>Picks up or cuts what the camp still lacks, however much of it they already carry.</summary>
        private Chore GatherFor(Vector3 centre, RecipeDefinition r)
        {
            if (!Daylight) return null;
            foreach (var need in r.ingredients)
            {
                if (need.anySkin || need.Held(Bag) >= need.count || Bag.SpaceFor(need.item) <= 0) continue;
                var chore = TakeFromLand(centre, S.workRadius, need.item);
                if (chore != null) return chore;
            }
            return null;
        }

        private Chore TakeFromLand(Vector3 centre, float radius, ItemDefinition item)
        {
            var it = Spot<WorldItem>(centre, radius, w => w.worldId >= 0 && w.item == item);
            if (it != null) return new Chore { What = "gather", On = it, Bound = true, At = it.transform.position, Seconds = 0.8f / Skills.GatherSpeed, Do = () => { it.TakeInto(Bag); return false; } };
            var plant = Spot<Harvestable>(centre, radius, h => h.Ready && h.gives == item);
            if (plant == null) return null;
            return new Chore
            {
                What = "gather",
                On = plant, Bound = true, At = plant.transform.position, Reach = 2f, Seconds = Mathf.Max(0.5f, plant.holdSeconds) / Skills.GatherSpeed,
                Do = () => { plant.Take(Hands()); return false; },
            };
        }

        private Chore Build(Vector3 centre, string only = null)
        {
            var builder = PlayerContext.Local.GetComponent<BuildMode>();
            if (builder == null) return null;
            foreach (var plan in S.builds)
            {
                var r = Book.FindRecipe(plan.recipe);
                if (only != null && plan.recipe != only || r == null || !r.IsStructure || !Book.IsKnown(r) || (!Daylight && plan.distance.y > S.homeRadius)) continue;
                int there = 0;
                foreach (var e in PlacedStructures.All) if (e.RecipeId == r.id && Flat(e.Instance.transform.position - centre) < S.workRadius) there++;
                int most = plan.most;
                if (most == 0) foreach (var p in All) if (SameCamp(p)) most += most == 0 ? 2 : 1;
                if (there >= most || All.Exists(p => p != this && p != null && p.chore != null && p.chore.Plan == plan.recipe)) continue;
                if (!RecipeBook.CanCraft(r, Bag))
                {
                    var fetch = only != null || Does(PersonJob.Make) ? FetchFor(centre, r) ?? GatherFor(centre, r) : null;
                    if (fetch != null) return fetch;
                    continue;
                }
                if (!builder.FindSpot(r, centre, plan.distance, out var pos, out float heading)) continue;
                return new Chore
                {
                    What = "build", Plan = plan.recipe,
                    At = pos, Reach = 2.5f, Seconds = S.buildSeconds / Skills.CraftSpeed,
                    Do = () =>
                    {
                        if (!builder.BuildFrom(Bag, r, pos, heading)) return false;
                        Practice(Skill.Hands, r.id, 3f);
                        Tribe.Say("msg.person.built", Data.name, "recipe:" + r.id);
                        return false;
                    },
                };
            }
            return null;
        }

        /// <summary>You were far away: what they brought in meanwhile, in short.</summary>
        // shortcut: only the common finds of each job, no fire, traps or building while away; simulate more if players miss it
        public void WorkedAway(double hours)
        {
            if (!Data.joined || !AtHome || Data.job == PersonJob.Rest) return;
            var job = Data.job == PersonJob.Any ? TalentJob : Data.job;
            if (job == PersonJob.Hunt && !Armed) job = PersonJob.Wood;
            float days = Mathf.Min((float)hours / 24f, S.awayMostDays) * (1f + Skills.ExtraYieldChance);
            foreach (var find in S.awayFinds)
            {
                var item = find.job == job ? Items.Get(find.item) : null;
                if (item != null) Bag.Add(item, Mathf.FloorToInt(find.perDay * days), GameClock.TotalHours);
            }
        }
    }
}

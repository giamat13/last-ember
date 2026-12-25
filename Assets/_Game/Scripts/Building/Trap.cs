using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.Building
{
    /// <summary>
    /// A hare snare or a covered pit (#69). Animals that walk in while the player is near are caught for real; while
    /// the player is far off (no animals there) the catch is worked out from the hours away. A dead catch left too long
    /// rots or is taken by a scavenger. The pit is not cut into the terrain: a caught animal is sunk into the ground.
    /// </summary>
    public class Trap : MonoBehaviour, IInteractable
    {
        public enum State { Dig, Set, Caught, Sprung }

        [SerializeField] private TrapDefinition definition;
        [SerializeField] private GameObject setView;
        [SerializeField] private GameObject openView;
        [Tooltip("Shown with a dead catch (a snare).")]
        [SerializeField] private GameObject catchView;

        private const float Tick = 0.25f;

        private State state;
        private string detail = ""; // caught: the animal; sprung: why ("eaten", "rotted", "broken", "")
        private double since, checkedAt;
        private float quality = 1f, heldHealth01 = 1f, timer;
        private bool armed; // the player has stepped away since it was set, so walking back onto it is a fall
        private AnimalBrain held;
        private readonly HashSet<AnimalBrain> inside = new HashSet<AnimalBrain>();
        private bool started;

        public TrapDefinition Definition => definition;
        public State Current => state;
        /// <summary>Something is in it: it cannot be taken apart.</summary>
        public bool Occupied => state == State.Caught;
        /// <summary>A living animal sits in this pit and can be let out.</summary>
        public bool HoldsLiving => state == State.Caught && definition.holdsAlive;

        /// <summary>Lets the animal in the pit go (it stays free, the pit is empty again).</summary>
        public void ReleaseHeld()
        {
            if (!HoldsLiving) return;
            if (held != null) held.Release();
            held = null;
            Change(State.Sprung);
        }

        private void Start()
        {
            if (!started) Init();
        }

        private void Init()
        {
            started = true;
            state = definition.digSeconds > 0f ? State.Dig : State.Set;
            checkedAt = since = GameClock.TotalHours;
            var p = PlayerContext.Local;
            if (p != null && p.Skills != null) quality = 1f + 0.5f * p.Skills.Model.Level01(Skill.Perception);
            Show();
        }

        private void Show()
        {
            if (openView != null)
            {
                openView.SetActive(state != State.Set);
                // not dug yet: only a small scrape marks the spot
                if (definition.digSeconds > 0f) openView.transform.localScale = state == State.Dig ? new Vector3(0.45f, 0.3f, 0.45f) : Vector3.one;
            }
            if (setView != null)
            {
                bool snare = definition.digSeconds <= 0f;
                setView.SetActive(state == State.Set || snare);
                if (snare) setView.transform.localRotation = state == State.Sprung ? Quaternion.Euler(75f, 0f, 0f) : Quaternion.identity;
            }
            if (catchView != null) catchView.SetActive(state == State.Caught && !definition.holdsAlive);
        }

        private void Change(State to, string why = "")
        {
            state = to;
            detail = why;
            since = GameClock.TotalHours;
            if (to != State.Caught) held = null;
            inside.Clear();
            armed = false;
            Show();
            Share();
        }

        private void Share()
        {
            if (PlacedStructures.ApplyingRemote) return;
            var s = new StructureSave { recipe = RecipeId, position = transform.position, yaw = transform.eulerAngles.y };
            Capture(s);
            GameEvents.StructureChanged(s);
        }

        private string RecipeId => definition.digSeconds > 0f ? "pit_trap" : "snare";

        private void Update()
        {
            if (!started) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Tick;
            if (AnimalSpawner.ShowingHostAnimals) return; // online, the host decides
            var p = PlayerContext.Local;
            if (p == null) return;
            var to = p.transform.position - transform.position; to.y = 0f;
            float dist = to.magnitude;
            double now = GameClock.TotalHours;

            if (state == State.Set)
            {
                if (dist > definition.awayDistance) Away(now);
                else
                {
                    checkedAt = now;
                    CheckPlayer(p, dist);
                    if (state == State.Set) CheckAnimals();
                }
            }
            else if (state == State.Caught)
            {
                if (definition.holdsAlive) Hold(dist, now);
                else Age(dist, now);
            }
        }

        private void CheckPlayer(PlayerContext p, float dist)
        {
            if (definition.playerHurt <= 0f) return;
            if (dist > definition.triggerRadius + 0.8f) { armed = true; return; }
            if (!armed || dist > definition.triggerRadius * 0.7f || p.Vitals.IsDead) return;
            p.Vitals.TakeDamage(definition.playerHurt, DamageType.Fall, RecipeId);
            p.Look.Shake(0.8f);
            GameEvents.Message(Loc.Get("msg.fellinpit"), MessageKind.Denied);
            Change(State.Sprung);
        }

        private void CheckAnimals()
        {
            float rangeSq = definition.triggerRadius * definition.triggerRadius;
            foreach (var a in AnimalBrain.All)
            {
                if (a == null || !a.isActiveAndEnabled || a.IsDead || a.IsProxy || a.IsTrapped) continue;
                if (System.Array.IndexOf(definition.catches, a.Definition.id) < 0) continue;
                var d = a.transform.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude > rangeSq) { inside.Remove(a); continue; }
                if (!inside.Add(a)) continue; // one roll each time it walks in
                if (Random.value < definition.catchChance * quality) { Take(a); return; }
                if (Random.value < BreakChance) { Change(State.Sprung, "broken"); return; }
            }
        }

        private float BreakChance
        {
            get
            {
                var p = PlayerContext.Local;
                float hands = p != null && p.Skills != null ? p.Skills.Model.Level01(Skill.Hands) : 0f;
                return definition.breakChance * (1f - 0.5f * hands);
            }
        }

        private void Take(AnimalBrain a)
        {
            PlayerAudio.PlayNamedAt("squeak", transform.position, 0.8f, 40f);
            string id = a.Definition.id;
            if (definition.holdsAlive)
            {
                held = a;
                a.Trap(transform.position, definition.sinkDepth, definition.animalHurt);
                heldHealth01 = a.Health01;
                if (a.IsDead) { Change(State.Sprung); return; } // the fall killed it: an ordinary carcass now
            }
            else a.Despawn();
            Change(State.Caught, id);
        }

        /// <summary>A live animal in the pit: kept there until it is killed, or starves.</summary>
        private void Hold(float dist, double now)
        {
            if (held != null && (!held.gameObject.activeSelf || (held.transform.position - transform.position).sqrMagnitude > 16f)) held = null;
            if (held != null)
            {
                if (held.IsDead) { Change(State.Sprung); return; }
                heldHealth01 = held.Health01;
            }
            if (now - since > definition.spoilHours)
            {
                if (held != null) held.Despawn();
                Change(State.Sprung, "rotted");
                return;
            }
            if (held != null || dist > definition.awayDistance * 1.5f) return;
            // loaded from a save, or caught while the player was away: put the animal in the pit
            foreach (var a in AnimalBrain.All)
                if (a != null && a.isActiveAndEnabled && !a.IsDead && !a.IsTrapped && a.Definition.id == detail &&
                    (a.transform.position - transform.position).sqrMagnitude < 16f) { held = a; break; }
            if (held == null)
            {
                var spawner = FindAnyObjectByType<AnimalSpawner>();
                if (spawner == null || !spawner.TrySpawnDebug(detail, transform.position, out var spawned, out _)) return;
                held = spawned;
            }
            held.Trap(transform.position, definition.sinkDepth, 0f);
            held.ShowHealth(heldHealth01);
        }

        /// <summary>A dead catch in a snare: it rots, or something finds it first.</summary>
        private void Age(float dist, double now)
        {
            double age = now - since;
            float hours = (float)System.Math.Max(0.0, now - checkedAt);
            checkedAt = now;
            if (age > definition.spoilHours) Change(State.Sprung, "rotted");
            else if (dist > definition.awayDistance && age > definition.scavengeAfterHours &&
                     Random.value < 1f - Mathf.Exp(-definition.scavengePerHour * hours)) Change(State.Sprung, "eaten");
        }

        private void Away(double now)
        {
            float hours = (float)(now - checkedAt);
            if (hours < 0.5f) return; // roll in half-hour steps
            checkedAt = now;
            var bait = Bait();
            if (Random.value >= definition.AwayChance(hours, quality * (bait != null ? definition.baitFactor : 1f))) return;
            if (bait != null)
            {
                bait.count--;
                GameEvents.ItemTaken(bait.netId, bait.count);
                if (bait.count <= 0) Destroy(bait.gameObject);
            }
            heldHealth01 = 1f - definition.animalHurt;
            double when = now - Random.value * hours;
            Change(State.Caught, definition.awayAnimal);
            since = when;
        }

        private WorldItem Bait()
        {
            if (definition.baitIds == null) return null;
            foreach (var w in WorldItem.Dropped)
                if (w != null && w.item != null && w.count > 0 && System.Array.IndexOf(definition.baitIds, w.item.id) >= 0 &&
                    (w.transform.position - transform.position).sqrMagnitude < 9f) return w;
            return null;
        }

        // ---------- Player ----------

        private AnimalDefinition Catch
        {
            get
            {
                var spawner = FindAnyObjectByType<AnimalSpawner>();
                var prefab = spawner != null ? spawner.PrefabFor(detail) : null;
                return prefab != null ? prefab.Definition : null;
            }
        }

        public string GetDisplayName(PlayerContext p)
        {
            string name = Loc.Get(definition.digSeconds > 0f ? "name.pit" : "name.snare");
            string note = state == State.Dig ? "trap.notdug" : state == State.Set ? "trap.set" : state == State.Caught ? "trap.caught"
                : detail == "" ? "trap.sprung" : "trap." + detail;
            return Loc.Format("trap.name", name, Loc.Get(note));
        }

        public string GetActionLabel(PlayerContext p)
        {
            if (state == State.Dig) return Loc.Get("hud.dig");
            if (state == State.Sprung) return Loc.Get("hud.setagain");
            return state == State.Caught && !definition.holdsAlive ? Loc.Get("hud.butcher") : null;
        }

        public float GetHoldSeconds(PlayerContext p)
        {
            if (state == State.Dig)
                return Has(p, definition.digTool, 1)
                    ? definition.digSeconds / (GameSession.Human.carryMultiplier * (1f + 0.5f * p.Skills.Model.Level01(Skill.Strength)))
                    : 0f;
            if (state != State.Caught || definition.holdsAlive || !HasEdge(p)) return 0f;
            var animal = Catch;
            return animal != null ? animal.butcherSeconds / p.Skills.Model.GatherSpeed : 0f;
        }

        public void Interact(PlayerContext p)
        {
            if (state == State.Dig)
            {
                if (!Has(p, definition.digTool, 1)) { Deny(Loc.Format("msg.needtool", definition.digTool.Title.ToLowerInvariant())); return; }
                if (!p.Vitals.Model.TrySpendStamina(definition.digStamina)) return;
                Tend(Taker.Of(p));
                GameEvents.Message(Loc.Get("msg.pitready"));
            }
            else if (state == State.Sprung) SetAgain(p);
            else if (state == State.Caught && !definition.holdsAlive) Butcher(p);
        }

        private void SetAgain(PlayerContext p)
        {
            foreach (var c in ResetCost())
                if (!Has(p, c.item, c.count)) { Deny(Loc.Format("msg.trapneeds", c.count, c.item.Title.ToLowerInvariant())); return; }
            Tend(Taker.Of(p));
            GameEvents.InventoryChanged();
        }

        private List<ItemAmount> ResetCost()
        {
            var cost = new List<ItemAmount>(definition.resetCost);
            if (detail == "broken") cost.AddRange(definition.repairCost);
            return cost;
        }

        /// <summary>It needs work that someone with this bag can do: digging, setting again, or taking a dead catch.</summary>
        public bool CanTend(Inventory bag) =>
            state == State.Dig ? definition.digTool != null && bag.Has(definition.digTool)
            : state == State.Sprung ? ResetCost().TrueForAll(c => c.item != null && bag.Has(c.item, c.count))
            : state == State.Caught && !definition.holdsAlive && Carcass.HasEdge(bag);

        public float TendSeconds(SkillModel skills, float carry) =>
            state == State.Dig ? definition.digSeconds / (carry * (1f + 0.5f * skills.Level01(Skill.Strength)))
            : state == State.Caught && Catch != null ? Catch.butcherSeconds / skills.GatherSpeed : 2f;

        /// <summary>The work itself, for whoever does it (ask <see cref="CanTend"/> first).</summary>
        public void Tend(Taker t)
        {
            if (state == State.Caught)
            {
                var animal = Catch;
                if (animal == null) return;
                Carcass.GiveDrops(t, animal, transform.position);
                Change(State.Sprung);
                return;
            }
            if (state == State.Dig) t.Practice(Skill.Strength, "dig");
            else
            {
                foreach (var c in ResetCost()) t.Bag.Remove(c.item, c.count);
                quality = 1f + 0.5f * t.Skills.Level01(Skill.Perception);
                checkedAt = GameClock.TotalHours;
            }
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Craft, transform.position);
            Change(State.Set);
        }

        private void Butcher(PlayerContext p)
        {
            if (!HasEdge(p)) { Deny(Loc.Get("msg.neededge")); return; }
            var animal = Catch;
            if (animal == null) return;
            Tend(Taker.Of(p));
            GameEvents.Message(Loc.Format("msg.butchered", animal.Title));
        }

        private static void Deny(string message) => GameEvents.Message(message, MessageKind.Denied);
        private static bool Has(PlayerContext p, ItemDefinition item, int count) => item != null && p.Bag.Inventory.Count(item) >= count;
        private static bool HasEdge(PlayerContext p) => Carcass.HasCuttingTool(p);

        // ---------- Saving ----------

        public void Capture(StructureSave s)
        {
            if (!started) Init();
            s.trapState = (int)state;
            s.trapDetail = detail;
            s.trapSince = since;
            s.trapChecked = checkedAt;
            s.trapQuality = quality;
            s.trapHealth = heldHealth01;
        }

        public void Restore(StructureSave s)
        {
            started = true;
            state = (State)s.trapState;
            detail = s.trapDetail ?? "";
            since = s.trapSince;
            checkedAt = s.trapChecked;
            quality = s.trapQuality > 0f ? s.trapQuality : 1f;
            heldHealth01 = s.trapHealth;
            if (state != State.Caught) held = null;
            Show();
        }
    }
}

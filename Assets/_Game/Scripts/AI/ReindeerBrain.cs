using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>
    /// Reindeer: a shy herd animal of the forest edge, steppe and tundra (#202, #34). The herd grazes with heads down
    /// while one of them keeps its head up and watches (#152); a grazing one notices far less than the watcher.
    /// When one notices the hunter it snorts and the whole herd runs together. Hurt, it bleeds: it leaves drops of
    /// blood behind, slows as it weakens and may fall later. A fly agaric left on the ground draws it in (#203);
    /// while it eats it barely looks up. In spring it sheds its antlers where it grazes.
    /// </summary>
    public class ReindeerBrain : AnimalBrain
    {
        private enum State { Graze, Watch, Flee, Bait }

        [Header("Herd")]
        [Tooltip("Herd mates within this distance (m) count as one herd: they share the watch and run together.")]
        [SerializeField] private float herdRadius = 60f;
        [Tooltip("Real seconds of grazing in one spot before it moves on (random in this range).")]
        [SerializeField] private Vector2 grazeSeconds = new Vector2(6f, 16f);
        [Tooltip("Real seconds one animal keeps watch before another takes over (random in this range).")]
        [SerializeField] private Vector2 watchSeconds = new Vector2(8f, 18f);

        [Header("Noticing (awareness 0-1 at which it runs)")]
        [SerializeField, Range(0f, 1f)] private float watcherNotice = 0.25f;
        [SerializeField, Range(0f, 1f)] private float grazerNotice = 0.6f;
        [SerializeField, Range(0f, 1f)] private float eatingNotice = 0.85f;

        [Header("Bait (fly agaric on the ground)")]
        [SerializeField] private string baitItemId = "fly_agaric";
        [Tooltip("A bait this close (m) is smelled and walked to.")]
        [SerializeField] private float baitRange = 60f;
        [Tooltip("Real seconds it takes to eat one mushroom.")]
        [SerializeField] private float eatSeconds = 20f;
        [SerializeField] private float baitCheckSeconds = 3f;

        [Header("Wounds")]
        [Tooltip("Health lost per real second while it bleeds.")]
        [SerializeField] private float bleedPerSecond = 0.8f;
        [Tooltip("Seconds of bleeding a hit adds, per point of damage.")]
        [SerializeField] private float bleedSecondsPerDamage = 3f;
        [Tooltip("At no health left it runs this share of its full speed.")]
        [SerializeField, Range(0f, 1f)] private float weakSpeedFactor = 0.45f;
        [Tooltip("A drop of blood every this many metres while it bleeds.")]
        [SerializeField] private float bloodSpacing = 1.6f;
        [SerializeField] private BloodDrop bloodPrefab;

        [Header("Antlers")]
        [Tooltip("Chance that a reindeer met in spring sheds an antler while you are near.")]
        [SerializeField, Range(0f, 1f)] private float springShedChance = 0.5f;
        [SerializeField] private ItemDefinition antler;
        [Tooltip("Real seconds of grazing before it sheds (random in this range).")]
        [SerializeField] private Vector2 shedAfterSeconds = new Vector2(20f, 120f);

        private static readonly List<ReindeerBrain> all = new List<ReindeerBrain>();
        public static IReadOnlyList<ReindeerBrain> All => all;

        private State state;
        private float stateTime, watchFor, nextMove, bleedLeft, nextBaitCheck, shedAt = -1f;
        private Vector3 fleeFrom, lastBlood;
        private float chasedUntil;
        private WorldItem bait;

        public bool IsWatching => state == State.Watch;
        public override bool? HeadDown => IsProxy || !agent.enabled ? (bool?)null : state == State.Graze ? !agent.hasPath || agent.velocity.sqrMagnitude < 0.04f
            : state == State.Bait ? Arrived(1.2f) : false;

        protected override void OnEnable()
        {
            base.OnEnable();
            all.Add(this);
        }

        protected override void OnDisable()
        {
            all.Remove(this);
            base.OnDisable();
        }

        protected override void OnSpawned()
        {
            bleedLeft = 0f;
            chasedUntil = 0f;
            bait = null;
            shedAt = GameClock.Season == Season.Spring && antler != null && Random.value < springShedChance
                ? Time.time + Random.Range(shedAfterSeconds.x, shedAfterSeconds.y) : -1f;
            SetState(State.Graze);
        }

        private void SetState(State s)
        {
            state = s;
            stateTime = 0f;
            if (s == State.Watch) watchFor = Random.Range(watchSeconds.x, watchSeconds.y);
        }

        protected override void Think(float dt, float distToPlayer)
        {
            stateTime += dt;
            TickBleeding(dt);
            if (IsDead) return;
            // only a predator's chase wears it down
            bool chased = Time.time < chasedUntil;
            endurance.Tick(dt, chased);
            if (chased && agent.enabled) agent.speed = FleeSpeed();

            float notice = state == State.Watch ? watcherNotice : state == State.Bait ? eatingNotice : grazerNotice;
            if (state != State.Flee && !PlayerDead && senses.Awareness >= notice)
            {
                Snort();
                AlarmHerd(player.position);
                return;
            }

            switch (state)
            {
                case State.Graze:
                    if (NobodyWatching() && Random.value < dt * 0.5f) { Stop(); SetState(State.Watch); break; }
                    if (TryShed()) break;
                    if (FindBait()) { SetState(State.Bait); break; }
                    Graze();
                    break;

                case State.Watch:
                    if (player != null && !PlayerDead && senses.Awareness > 0.1f) FaceTowards(senses.LastKnownPosition, dt);
                    if (stateTime > watchFor && SomeoneElseCanWatch()) SetState(State.Graze);
                    break;

                case State.Bait:
                    if (bait == null || bait.count <= 0) { bait = null; SetState(State.Graze); break; }
                    if (!Arrived(1.2f)) { if (stateTime > 40f) SetState(State.Graze); break; } // could not get there
                    if (stateTime > eatSeconds) { EatBait(); SetState(State.Graze); }
                    break;

                case State.Flee:
                    Vector3 away = transform.position - fleeFrom; away.y = 0f;
                    if (Arrived(3f)) MoveAwayFrom(fleeFrom, 30f, FleeSpeed());
                    if (away.magnitude > definition.fleeDistance && senses.Awareness < 0.3f) SetState(State.Graze);
                    break;
            }
        }

        private float FleeSpeed() =>
            (IsTired ? definition.tiredRunSpeed : definition.runSpeed) * Mathf.Lerp(weakSpeedFactor, 1f, Health01);

        // ---------- Herd ----------

        private bool SameHerd(ReindeerBrain r) =>
            r != this && !r.IsDead && (r.transform.position - transform.position).sqrMagnitude < herdRadius * herdRadius;

        private bool NobodyWatching()
        {
            foreach (var r in all) if (SameHerd(r) && r.IsWatching) return false;
            return true;
        }

        /// <summary>Hands the watch on only when a herd mate is free to take it (a lone reindeer just looks up now and then).</summary>
        private bool SomeoneElseCanWatch()
        {
            foreach (var r in all) if (SameHerd(r) && r.state == State.Graze) return true;
            return stateTime > watchSeconds.y * 2f;
        }

        /// <summary>One sees the danger: the whole herd runs from it.</summary>
        private void AlarmHerd(Vector3 from)
        {
            Panic(from);
            foreach (var r in all) if (SameHerd(r)) r.Panic(from);
        }

        private void Panic(Vector3 from)
        {
            fleeFrom = from;
            bait = null;
            SetState(State.Flee);
            MoveAwayFrom(from, 35f, FleeSpeed());
        }

        private Vector3 HerdCentre()
        {
            Vector3 sum = transform.position;
            int n = 1;
            foreach (var r in all) if (SameHerd(r)) { sum += r.transform.position; n++; }
            return sum / n;
        }

        private void Graze()
        {
            if (!Arrived(1.5f) || Time.time < nextMove) return;
            nextMove = Time.time + Random.Range(grazeSeconds.x, grazeSeconds.y);
            MoveTo(RandomPointAround(HerdCentre(), definition.wanderRadius), definition.walkSpeed);
        }

        private void MoveAwayFrom(Vector3 from, float metres, float speed)
        {
            Vector3 d = transform.position - from; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = transform.forward;
            // a little sideways, so a herd fans out instead of running in one line
            d = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * d.normalized;
            MoveTo(transform.position + d * metres, speed);
        }

        private void Snort() => PlayerAudio.PlayNamedAt("snort", transform.position, 0.9f, 70f);

        protected override void OnChased(Vector3 from)
        {
            chasedUntil = Time.time + 1f;
            if (state != State.Flee) { Snort(); AlarmHerd(from); }
            else fleeFrom = from;
        }

        // ---------- Wounds ----------

        protected override void OnHurt(HitInfo hit)
        {
            bleedLeft += hit.Damage * bleedSecondsPerDamage;
            AlarmHerd(player != null ? player.position : hit.Point - hit.Direction * 5f);
        }

        private void TickBleeding(float dt)
        {
            if (bleedLeft <= 0f) return;
            bleedLeft -= dt;
            if ((transform.position - lastBlood).sqrMagnitude > bloodSpacing * bloodSpacing)
            {
                lastBlood = transform.position;
                if (bloodPrefab != null)
                {
                    var ctx = PlayerContext.Local;
                    BloodDrop.Place(bloodPrefab, transform.position, ctx != null ? ctx.Skills.Model.Perception01 : 0f);
                }
            }
            LoseHealth(bleedPerSecond * dt);
            if (!IsDead && state == State.Flee && agent.enabled) agent.speed = FleeSpeed();
        }

        // ---------- Bait and antlers ----------

        private bool FindBait()
        {
            if (Time.time < nextBaitCheck) return false;
            nextBaitCheck = Time.time + baitCheckSeconds;
            WorldItem best = null;
            float bestSq = baitRange * baitRange;
            foreach (var w in WorldItem.Dropped)
            {
                if (w == null || w.item == null || w.count <= 0 || (w.item.id != baitItemId && !definition.Eats(w.item.id))) continue;
                float d = (w.transform.position - transform.position).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = w; }
            }
            if (best == null || !MoveTo(best.transform.position, definition.walkSpeed * 1.3f)) return false;
            bait = best;
            return true;
        }

        private void EatBait()
        {
            if (bait == null) return;
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.4f, 15f);
            bait.count--;
            GameEvents.ItemTaken(bait.netId, bait.count);
            if (bait.count <= 0) Destroy(bait.gameObject);
            bait = null;
        }

        private bool TryShed()
        {
            if (shedAt < 0f || Time.time < shedAt) return false;
            shedAt = -1f;
            WorldItem.Spawn(new ItemStack(antler, 1, GameClock.TotalHours), transform.position + transform.right * 0.4f + Vector3.up * 0.3f,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 90f));
            return true;
        }
    }
}

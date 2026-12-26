using UnityEngine;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.AI
{
    /// <summary>
    /// Wolves go about in packs and mostly only watch. They come for a player who struck first, or, at night only, one who is bleeding, carries meat, or
    /// in a hungry winter; even then they warn first and back off from one who stands firm, and after a bite they break away.
    /// They steal meat left lying or hung to smoke. Never steps into the light of a fire: by a fire you only see their eyes at the edge of the dark.
    /// Breaks off and runs when badly hurt; the spawner changes packs at dusk.
    /// </summary>
    public class WolfBrain : AnimalBrain
    {
        private enum State { Roam, Stalk, Warn, Attack, Retreat, Flee }

        [SerializeField] private Renderer[] eyes;
        [SerializeField] private float minStalkSeconds = 7f;
        [SerializeField] private float maxStalkSeconds = 16f;
        [SerializeField] private float retreatSeconds = 4f;
        [SerializeField] private float stalkAwareness = 0.4f;
        [SerializeField] private float circleDegreesPerSecond = 14f;
        [SerializeField] private float fireMargin = 1.5f;
        [Tooltip("The moon amulet (a wolf's gift): worn at night, a wolf circles this many times longer before it attacks.")]
        [SerializeField] private float amuletStalkMultiplier = 2.5f;
        [SerializeField] private string amuletId = "moon_amulet";

        [Header("Only watching, warning, breaking off")]
        [SerializeField] private float watchRadiusMultiplier = 2f;
        [SerializeField] private float warnSeconds = 2.5f;
        [SerializeField] private float bluffStopDistance = 4f;
        [Tooltip("Seconds of standing firm before the wolf gives up; the strong make it give up sooner.")]
        [SerializeField] private float standSeconds = 4f;
        [SerializeField, Range(0f, 1f)] private float standStrengthCut = 0.4f;
        [Tooltip("Moving away faster than this (m/s) is running: the wolf gives chase.")]
        [SerializeField] private float runAwaySpeed = 3.5f;
        [SerializeField] private float provokedSeconds = 90f;
        [SerializeField] private float calmSeconds = 90f;
        [SerializeField] private float deterHitDamage = 15f;
        [SerializeField] private float mateDeathRange = 40f;
        [SerializeField] private float rackStealRange = 40f;

        private static WolfBrain attacker; // one biter at a time
        private static float provokedUntil; // the whole pack remembers who struck one of them
        private float calmUntil, lastDistance, stood;
        private bool bluffed;
        private SmokingRack rack;

        private bool Provoked => Time.time < provokedUntil;

        /// <summary>Has a wolf a reason to come for this player? By day only one who struck first.</summary>
        public static bool Motivated(bool night, bool provoked, bool calm, bool hungryWinter, bool bleeding, bool meat) =>
            provoked || (night && !calm && (hungryWinter || bleeding || meat));

        public static bool IsMeat(string id) => id == "raw_meat" || id == "cooked_meat" || (id.StartsWith("fish_"));

        private static bool HungryWinter => GameClock.Season == Season.Winter && GameClock.Day >= 4 * GameClock.DaysPerSeason;

        private bool WantsPlayer()
        {
            bool bleeding = false, meat = false;
            var local = LocalTarget();
            // shortcut: another player's wounds and bag are not known here; send them to the host if guests are never hunted enough
            if (local != null)
            {
                bleeding = local.Vitals.Model.IsWounded;
                meat = local.Bag.Inventory.Count("raw_meat") + local.Bag.Inventory.Count("cooked_meat") > 0;
            }
            return Motivated(GameClock.IsNight, Provoked, Time.time < calmUntil, HungryWinter, bleeding, meat);
        }

        private PlayerContext LocalTarget() =>
            PlayerContext.Local != null && player == PlayerContext.Local.transform ? PlayerContext.Local : null;

        private void CalmDown()
        {
            calmUntil = Time.time + calmSeconds;
            SetState(State.Retreat);
        }

        private State state;
        private float stateTime;
        private float stalkFor;
        private float angle;
        private int circleDir = 1;
        private float lastBite = -10f;
        private Vector3 fleeFrom;

        public bool IsLeaving { get; private set; }

        protected override void OnSpawned()
        {
            IsLeaving = false;
            angle = Random.value * 360f;
            circleDir = Random.value < 0.5f ? -1 : 1;
            SetState(State.Roam);
        }

        protected override void OnDisable()
        {
            if (attacker == this) attacker = null;
            base.OnDisable();
        }

        private const float DangerPingSeconds = 1f;
        private float dangerPing;

        private bool FireGuardsPlayer() =>
            definition.fearsFire && player != null && HeatSource.FearSourceAt(player.position) != null;

        private void SetState(State s)
        {
            if (attacker == this && s != State.Attack) attacker = null;
            state = s;
            stateTime = 0f;
            if (s == State.Stalk) stalkFor = Random.Range(minStalkSeconds, maxStalkSeconds) * (HungryWinter ? definition.hungryWinterStalkMultiplier : 1f);
            if (s == State.Warn) { bluffed = false; stood = 0f; lastDistance = -1f; }
        }

        protected override void Update()
        {
            base.Update();
            if (eyes == null || IsDead) return;
            bool show = GameClock.IsNight && player != null && Vector3.Distance(player.position, transform.position) > 3f;
            for (int i = 0; i < eyes.Length; i++) if (eyes[i] != null && eyes[i].enabled != show) eyes[i].enabled = show;
        }

        protected override void Think(float dt, float distToPlayer)
        {
            stateTime += dt;
            if (courierDrop != null) { TickCourier(); return; }
            // a hunting wolf keeps telling a sleeper where it is, so one that creeps close still wakes them
            // ...but not one kept off by the fire you sleep beside
            if ((state == State.Attack || state == State.Warn || (state == State.Stalk && WantsPlayer())) && (dangerPing -= dt) <= 0f && !FireGuardsPlayer())
            {
                dangerPing = DangerPingSeconds;
                GameEvents.Danger(transform.position);
            }

            // Fire: never come into its fear radius. If we are inside, back out.
            var fireNearMe = HeatSource.FearSourceAt(transform.position);
            if (definition.fearsFire && fireNearMe != null && state != State.Flee)
            {
                Vector3 outDir = transform.position - fireNearMe.transform.position; outDir.y = 0f;
                if (outDir.sqrMagnitude < 0.01f) outDir = transform.forward;
                MoveTo(fireNearMe.transform.position + outDir.normalized * (fireNearMe.fearRadius + fireMargin + 1f), definition.runSpeed * 0.8f);
                if (state == State.Attack) SetState(State.Retreat);
                return;
            }

            if (PlayerDead && state != State.Flee && state != State.Roam) SetState(State.Roam);

            switch (state)
            {
                case State.Roam:
                    // over its meal it only minds a player who comes close
                    if (!PlayerDead && (Provoked || Time.time >= calmUntil) && senses.Awareness > stalkAwareness && (!IsEating || distToPlayer < definition.circleRadius)) { SetState(State.Stalk); break; }
                    if (TickHunt(dt) || TickForage(dt) || TickRaid()) break;
                    if (Arrived() && stateTime > 3f)
                    {
                        // Drift towards the player's area: the pack is hunting.
                        Vector3 center = player != null && !PlayerDead ? player.position : transform.position;
                        MoveTo(RandomPointAround(center, 35f), definition.walkSpeed * 1.4f);
                        stateTime = 0f;
                    }
                    break;

                case State.Stalk:
                    bool wants = WantsPlayer();
                    Circle(dt, distToPlayer, wants ? 1f : watchRadiusMultiplier);
                    if (stateTime <= stalkFor * AmuletDelay()) break;
                    // nothing to gain: it has seen enough and goes its way
                    if (!wants) { calmUntil = Time.time + calmSeconds; SetState(State.Roam); MoveTo(transform.position + (transform.position - player.position).normalized * 35f, definition.walkSpeed * 1.4f); break; }
                    if (attacker == null && !RareEvents.WolvesAtPeace && !PlayerProtectedByFire())
                    {
                        attacker = this;
                        SetState(Provoked ? State.Attack : State.Warn);
                        PlayerAudio.PlayNamedAt("growl", transform.position, 1f, 30f);
                    }
                    break;

                case State.Warn:
                    TickWarn(dt, distToPlayer);
                    break;

                case State.Attack:
                    if (PlayerProtectedByFire()) { SetState(State.Stalk); break; }
                    MoveTo(player.position, definition.runSpeed);
                    if (distToPlayer < definition.attackRange && Time.time - lastBite > definition.attackCooldown)
                    {
                        lastBite = Time.time;
                        Bite();
                        // one bite, unless it is a fight the player started
                        if (Provoked) SetState(State.Retreat); else CalmDown();
                    }
                    else if (stateTime > 6f) SetState(State.Stalk);
                    break;

                case State.Retreat:
                    Vector3 away = transform.position - player.position; away.y = 0f;
                    MoveTo(player.position + away.normalized * definition.circleRadius * 1.4f, definition.runSpeed);
                    if (stateTime > retreatSeconds) SetState(Time.time < calmUntil && !Provoked ? State.Roam : State.Stalk);
                    break;

                case State.Flee:
                    Vector3 dir = transform.position - fleeFrom; dir.y = 0f;
                    if (Arrived(2f)) MoveTo(transform.position + dir.normalized * 25f, definition.runSpeed);
                    if (dir.magnitude > definition.fleeDistance * 2f)
                    {
                        if (IsLeaving) { Despawn(); return; }
                        if (Health01 > definition.fleeHealthFraction) SetState(State.Roam);
                    }
                    break;
            }
        }

        private float AmuletDelay() =>
            GameClock.IsNight && player != null && player.TryGetComponent<PlayerVitals>(out var v) && v.IsWearingId(amuletId)
                ? amuletStalkMultiplier : 1f;

        private bool PlayerProtectedByFire() =>
            definition.fearsFire && player != null && HeatSource.FearSourceAt(player.position) != null;

        // Growl, one false charge, then wait to see what the player does: running invites the chase, standing firm ends it.
        private void TickWarn(float dt, float distToPlayer)
        {
            if (Provoked) { SetState(State.Attack); return; }
            if (PlayerProtectedByFire()) { SetState(State.Stalk); return; }
            float leaving = lastDistance < 0f || dt <= 0f ? 0f : (distToPlayer - lastDistance) / dt;
            lastDistance = distToPlayer;
            if (stateTime < warnSeconds) { Stop(); FaceTowards(player.position, dt); return; }
            if (!bluffed && distToPlayer > bluffStopDistance)
            {
                MoveTo(player.position + (transform.position - player.position).normalized * bluffStopDistance * 0.8f, definition.runSpeed);
                if (stateTime < warnSeconds + 3f) return;
            }
            if (!bluffed) { bluffed = true; lastDistance = -1f; PlayerAudio.PlayNamedAt("growl", transform.position, 1f, 30f); return; }
            Stop();
            FaceTowards(player.position, dt);
            // the wolf's own run does not count: only the player's distance growing while it stands
            if (leaving > runAwaySpeed) { SetState(State.Attack); return; }
            var local = LocalTarget();
            float strength = local != null ? local.Skills.Model.Level01(Skill.Strength) : 0f;
            if ((stood += dt) > standSeconds * (1f - standStrengthCut * strength)) CalmDown();
        }

        // ---------- Stealing meat ----------

        private bool TickRaid()
        {
            if (rack == null)
            {
                if (Time.time < calmUntil) return false;
                float best = rackStealRange * rackStealRange;
                foreach (var r in SmokingRack.All)
                {
                    float d = (r.transform.position - transform.position).sqrMagnitude;
                    if (d < best && r.HasMeat && (!definition.fearsFire || HeatSource.FearSourceAt(r.transform.position) == null)) { best = d; rack = r; }
                }
                if (rack == null) return false;
                MoveTo(rack.transform.position, definition.walkSpeed * 1.4f);
            }
            if (!rack.HasMeat || (definition.fearsFire && HeatSource.FearSourceAt(rack.transform.position) != null)) { rack = null; return false; }
            Vector3 to = rack.transform.position - transform.position; to.y = 0f;
            if (to.magnitude > definition.attackRange + 1f) { if (Arrived()) MoveTo(rack.transform.position, definition.walkSpeed * 1.4f); return true; }
            bool got = rack.StealMeat();
            rack = null;
            if (got) OnAte();
            return got;
        }

        // Off with the meat.
        protected override void OnAte()
        {
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.6f, 20f);
            calmUntil = Time.time + calmSeconds;
            fleeFrom = player != null ? player.position : transform.position - transform.forward;
            SetState(State.Flee);
            MoveTo(transform.position + (transform.position - fleeFrom).normalized * 25f, definition.runSpeed);
        }

        protected override void Die()
        {
            base.Die();
            foreach (var other in living)
                if (other is WolfBrain mate && mate != this && !mate.IsDead && !mate.IsLeaving
                    && (mate.transform.position - transform.position).sqrMagnitude < mateDeathRange * mateDeathRange)
                    mate.Scare();
        }

        private void Scare()
        {
            calmUntil = Time.time + calmSeconds;
            provokedUntil = 0f;
            fleeFrom = player != null ? player.position : transform.position - transform.forward;
            SetState(State.Flee);
            MoveTo(transform.position + (transform.position - fleeFrom).normalized * 25f, definition.runSpeed);
        }

        private void Circle(float dt, float distToPlayer, float widen)
        {
            angle += circleDegreesPerSecond * circleDir * dt;
            Vector3 center = player.position;
            float radius = definition.circleRadius * widen;

            // When the player sits by a fire, circle the edge of the firelight instead.
            var fire = definition.fearsFire ? HeatSource.FearSourceAt(player.position) : null;
            if (fire != null)
            {
                center = fire.transform.position;
                radius = Mathf.Max(radius, fire.fearRadius + fireMargin + 1.5f);
            }

            Vector3 target = center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            MoveTo(target, distToPlayer > radius * 2f ? definition.runSpeed * 0.7f : definition.walkSpeed * 1.6f);
            if (Random.value < 0.01f) circleDir = -circleDir;
        }

        private void Bite()
        {
            if (!HurtTarget(definition.attackDamage, 0.6f)) return;
            PlayerAudio.PlayNamedAt("growl", transform.position, 1f, 25f);
        }

        protected override void OnHurt(HitInfo hit)
        {
            DropHunt();
            // a stone thrown in answer to its warning only drives it off; any other blow starts a fight
            if (state == State.Warn && hit.Damage <= deterHitDamage && !hit.Fire) { CalmDown(); return; }
            provokedUntil = Time.time + provokedSeconds;
            if (Health01 < definition.fleeHealthFraction || (hit.Fire && definition.fearsFire))
            {
                fleeFrom = player != null ? player.position : hit.Point;
                SetState(State.Flee);
                MoveTo(transform.position + (transform.position - fleeFrom).normalized * 25f, definition.runSpeed);
            }
            else SetState(State.Retreat);
        }

        /// <summary>Dawn: the pack melts away.</summary>
        private System.Action<Vector3> courierDrop;
        private Vector3 courierTo;

        /// <summary>The double full moon: walk calmly up to a spot, lay something down, and go.</summary>
        public void Deliver(Vector3 to, System.Action<Vector3> drop)
        {
            courierTo = to;
            courierDrop = drop;
            MoveTo(to, definition.walkSpeed);
        }

        private void TickCourier()
        {
            var fire = HeatSource.FearSourceAt(transform.position);
            Vector3 d = courierTo - transform.position; d.y = 0f;
            if (d.magnitude > definition.attackRange + 0.5f && (fire == null || !definition.fearsFire))
            {
                if (Arrived()) MoveTo(courierTo, definition.walkSpeed);
                return;
            }
            var drop = courierDrop;
            courierDrop = null;
            drop(transform.position + transform.forward * 0.6f);
            Leave();
        }

        public void Leave()
        {
            if (IsLeaving && state == State.Flee) return;
            IsLeaving = true;
            fleeFrom = player != null ? player.position : transform.position;
            SetState(State.Flee);
            MoveTo(transform.position + (transform.position - fleeFrom).normalized * 25f, definition.walkSpeed * 2f);
        }
    }
}

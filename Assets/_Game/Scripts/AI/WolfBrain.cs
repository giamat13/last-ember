using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.AI
{
    /// <summary>
    /// Wolves hunt in packs by day and night. They circle the player at a distance, and one wolf at a time darts in to bite,
    /// then backs off. Never steps into the light of a fire: by a fire you only see their eyes at the edge of the dark.
    /// Breaks off and runs when badly hurt; the spawner changes packs at dusk.
    /// </summary>
    public class WolfBrain : AnimalBrain
    {
        private enum State { Roam, Stalk, Attack, Retreat, Flee }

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

        private static WolfBrain attacker; // one biter at a time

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
            if (s == State.Stalk)
            {
                bool hungryWinter = GameClock.Season == Season.Winter && GameClock.Day >= 4 * GameClock.DaysPerSeason;
                stalkFor = Random.Range(minStalkSeconds, maxStalkSeconds) * (hungryWinter ? definition.hungryWinterStalkMultiplier : 1f);
            }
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
            if ((state == State.Stalk || state == State.Attack) && (dangerPing -= dt) <= 0f && !FireGuardsPlayer())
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
                    if (!PlayerDead && senses.Awareness > stalkAwareness && (!IsEating || distToPlayer < definition.circleRadius)) { SetState(State.Stalk); break; }
                    if (TickHunt(dt)) break;
                    if (Arrived() && stateTime > 3f)
                    {
                        // Drift towards the player's area: the pack is hunting.
                        Vector3 center = player != null && !PlayerDead ? player.position : transform.position;
                        MoveTo(RandomPointAround(center, 35f), definition.walkSpeed * 1.4f);
                        stateTime = 0f;
                    }
                    break;

                case State.Stalk:
                    Circle(dt, distToPlayer);
                    if (stateTime > stalkFor * AmuletDelay() && attacker == null && !RareEvents.WolvesAtPeace && !PlayerProtectedByFire())
                    {
                        attacker = this;
                        SetState(State.Attack);
                        PlayerAudio.PlayNamedAt("growl", transform.position, 1f, 30f);
                    }
                    break;

                case State.Attack:
                    if (PlayerProtectedByFire()) { SetState(State.Stalk); break; }
                    MoveTo(player.position, definition.runSpeed);
                    if (distToPlayer < definition.attackRange && Time.time - lastBite > definition.attackCooldown)
                    {
                        lastBite = Time.time;
                        Bite();
                        SetState(State.Retreat);
                    }
                    else if (stateTime > 6f) SetState(State.Stalk);
                    break;

                case State.Retreat:
                    Vector3 away = transform.position - player.position; away.y = 0f;
                    MoveTo(player.position + away.normalized * definition.circleRadius * 1.4f, definition.runSpeed);
                    if (stateTime > retreatSeconds) SetState(State.Stalk);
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

        private void Circle(float dt, float distToPlayer)
        {
            angle += circleDegreesPerSecond * circleDir * dt;
            Vector3 center = player.position;
            float radius = definition.circleRadius;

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

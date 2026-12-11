using UnityEngine;
using UnityEngine.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>
    /// Brown bear: a lone giant that wanders its range by day. It does not hunt people, but it guards its ground:
    /// come too close and it stands its ground and roars; keep coming and it charges, strikes, then backs off once
    /// the threat is down. Hurt it and it fights; hurt it badly and it runs. Respects a burning fire.
    /// In autumn it walks to the river bank to catch salmon and leaves the half-eaten fish behind.
    /// Sleeps through the winter: out of sight it is gone, but some caves hold a sleeping bear (#85).
    /// Come too close, make noise or hurt it, and it wakes up angry.
    /// </summary>
    public class BearBrain : AnimalBrain
    {
        private enum State { Roam, Fish, Warn, Charge, Retreat, Flee, Sleep }

        [Tooltip("The player this close (m) is in the bear's space: it turns and warns.")]
        [SerializeField] private float personalSpace = 16f;
        [Tooltip("Coming this close (m), or staying in its space past the warning, brings a charge.")]
        [SerializeField] private float chargeDistance = 8f;
        [SerializeField] private float warnSeconds = 4f;
        [Tooltip("Seconds it backs off after striking, and then keeps calm before it would warn again.")]
        [SerializeField] private float retreatSeconds = 8f;
        [SerializeField] private float calmSeconds = 20f;
        [Tooltip("Strikes in one charge before the bear thinks the threat is down.")]
        [SerializeField] private int strikesPerCharge = 2;

        [Header("Winter sleep in a cave den")]
        [Tooltip("The player this close (m) always wakes it.")]
        [SerializeField] private float wakeDistance = 4f;
        [Tooltip("Within this distance (m) it wakes when it notices the player (noise, light, smell; sneaking helps).")]
        [SerializeField] private float wakeHearDistance = 12f;
        [Range(0f, 1f), Tooltip("How sure its senses must be to wake it (higher than when awake: it sleeps deeply).")]
        [SerializeField] private float wakeAwareness = 0.7f;

        [Header("Fishing (autumn salmon run)")]
        [SerializeField] private ItemDefinition fishLeftover;
        [Tooltip("Real seconds between two catches (random in this range).")]
        [SerializeField] private Vector2 catchSeconds = new Vector2(25f, 60f);
        [SerializeField] private float bankSearchRadius = 45f;
        [Tooltip("A bank spot is ground at most this high (m) above the river surface.")]
        [SerializeField] private float bankHeight = 0.35f;

        private State state;
        private float stateTime, calmUntil, nextCatch, lastStrike = -10f;
        private int strikes;
        private Vector3 fleeFrom, fishSpot;
        private bool hasFishSpot;

        protected override void OnSpawned()
        {
            hasFishSpot = false;
            calmUntil = 0f;
            SetState(State.Roam);
        }

        private const float DangerPingSeconds = 1f;
        private float dangerPing;

        public bool Asleep => state == State.Sleep;

        /// <summary>Lies down for the winter where it stands (the spawner puts it in a cave's hall).</summary>
        public void Sleep()
        {
            Stop();
            SetState(State.Sleep);
        }

        private void SetState(State s)
        {
            state = s;
            stateTime = 0f;
            if (s == State.Charge) strikes = 0;
            if (s == State.Fish) nextCatch = Time.time + Random.Range(catchSeconds.x, catchSeconds.y);
        }

        private bool FireGuardsPlayer() =>
            definition.fearsFire && player != null && HeatSource.FearSourceAt(player.position) != null;

        protected override void Think(float dt, float distToPlayer)
        {
            stateTime += dt;
            if ((state == State.Warn || state == State.Charge) && (dangerPing -= dt) <= 0f && !FireGuardsPlayer())
            {
                dangerPing = DangerPingSeconds;
                GameEvents.Danger(transform.position);
            }
            bool threat = !PlayerDead && senses.Awareness > 0.3f;

            switch (state)
            {
                case State.Sleep:
                    if (PlayerDead || player == null) break;
                    if (distToPlayer < wakeDistance || (distToPlayer < wakeHearDistance && senses.Awareness > wakeAwareness))
                    {
                        calmUntil = 0f;
                        SetState(State.Warn);
                    }
                    break;

                case State.Roam:
                case State.Fish:
                    if (threat && distToPlayer < personalSpace && Time.time > calmUntil) { Stop(); SetState(State.Warn); break; }
                    if (TickHunt(dt) || TickForage(dt)) break;
                    if (state == State.Roam) Roam(); else FishAtBank();
                    break;

                case State.Warn:
                    // Stands its ground facing the intruder, roaring now and then.
                    FaceTowards(player.position, dt);
                    if (stateTime < dt * 1.5f || Random.value < dt * 0.4f)
                        PlayerAudio.PlayNamedAt("roar", transform.position, 1f, 60f);
                    if (PlayerDead || distToPlayer > personalSpace * 1.3f) { calmUntil = Time.time + calmSeconds * 0.5f; SetState(State.Roam); break; }
                    if (FireGuardsPlayer()) break;
                    if (distToPlayer < chargeDistance || stateTime > warnSeconds) SetState(State.Charge);
                    break;

                case State.Charge:
                    if (PlayerDead || FireGuardsPlayer()) { SetState(State.Retreat); break; }
                    MoveTo(player.position, definition.runSpeed);
                    if (distToPlayer < definition.attackRange && Time.time - lastStrike > definition.attackCooldown)
                    {
                        lastStrike = Time.time;
                        Strike();
                        if (++strikes >= strikesPerCharge) SetState(State.Retreat);
                    }
                    else if (stateTime > 10f) SetState(State.Retreat);
                    break;

                case State.Retreat:
                    if (player != null)
                    {
                        Vector3 away = transform.position - player.position; away.y = 0f;
                        if (Arrived(1.5f)) MoveTo(transform.position + away.normalized * 15f, definition.walkSpeed * 1.8f);
                    }
                    if (stateTime > retreatSeconds) { calmUntil = Time.time + calmSeconds; SetState(State.Roam); }
                    break;

                case State.Flee:
                    Vector3 dir = transform.position - fleeFrom; dir.y = 0f;
                    if (Arrived(2f)) MoveTo(transform.position + dir.normalized * 30f, definition.runSpeed);
                    if (dir.magnitude > definition.fleeDistance) { calmUntil = Time.time + calmSeconds * 3f; SetState(State.Roam); }
                    break;
            }
        }

        private void Roam()
        {
            if (GameClock.Season == Season.Autumn && RiverWater.HasWater && (hasFishSpot || FindBankSpot()))
            {
                MoveTo(fishSpot, definition.walkSpeed);
                SetState(State.Fish);
                return;
            }
            if (Arrived() && stateTime > 6f)
            {
                MoveTo(RandomPointAround(transform.position, definition.wanderRadius), definition.walkSpeed);
                stateTime = 0f;
            }
        }

        /// <summary>A walkable spot right at the water's edge, where salmon pass in the shallows.</summary>
        private bool FindBankSpot()
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 r = Random.insideUnitCircle * bankSearchRadius;
                Vector3 p = transform.position + new Vector3(r.x, 0f, r.y);
                p.y = RiverWater.Level;
                if (!NavMesh.SamplePosition(p, out var hit, 6f, NavMesh.AllAreas)) continue;
                float above = hit.position.y - RiverWater.Level;
                if (above < 0f || above > bankHeight) continue;
                fishSpot = hit.position;
                hasFishSpot = true;
                return true;
            }
            return false;
        }

        private void FishAtBank()
        {
            if (GameClock.Season != Season.Autumn) { hasFishSpot = false; SetState(State.Roam); return; }
            if (!Arrived(1.5f)) return;
            // Watching the water: the head swings to follow the fish.
            if (Time.time < nextCatch) return;
            nextCatch = Time.time + Random.Range(catchSeconds.x, catchSeconds.y);
            PlayerAudio.PlayNamedAt("step_water", transform.position + transform.forward, 0.9f, 35f);
            if (fishLeftover == null) return;
            // Bears in a rich run eat the best parts and drop the rest on the bank.
            var spot = transform.position + transform.right * Random.Range(-1f, 1f) - transform.forward * 0.5f + Vector3.up * 0.3f;
            WorldItem.Spawn(new ItemStack(fishLeftover, 1, GameClock.TotalHours), spot, Quaternion.Euler(0f, Random.value * 360f, 90f));
        }

        private void Strike()
        {
            if (!HurtTarget(definition.attackDamage, 1f)) return;
            PlayerAudio.PlayNamedAt("roar", transform.position, 1f, 40f);
        }

        protected override void OnHurt(HitInfo hit)
        {
            DropHunt();
            if (Health01 < definition.fleeHealthFraction)
            {
                fleeFrom = player != null ? player.position : hit.Point;
                SetState(State.Flee);
                MoveTo(transform.position + (transform.position - fleeFrom).normalized * 30f, definition.runSpeed);
            }
            else if (state != State.Charge) SetState(State.Charge);
        }
    }
}

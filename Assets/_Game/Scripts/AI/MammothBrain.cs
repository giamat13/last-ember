using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.AI
{
    /// <summary>
    /// Woolly mammoth: a calm giant that grazes the steppe in a small herd. It hears and smells well but sees poorly.
    /// Come too close and it lifts its head, trumpets and walks off; step right under it and it shoves you.
    /// Hurt it and it charges with its tusks while the rest of the herd runs. Only badly hurt does it run itself.
    /// A lone hunter can hardly bring one down (that waits for a tribe or a trap); a burning fire turns it away.
    /// </summary>
    public class MammothBrain : AnimalBrain
    {
        private enum State { Graze, Wary, Charge, Flee }

        [Tooltip("The player this close (m), noticed, makes it stop grazing and watch.")]
        [SerializeField] private float personalSpace = 22f;
        [Tooltip("Closer than this (m) while it watches, it walks away from the player.")]
        [SerializeField] private float walkAwayDistance = 12f;
        [Tooltip("Closer than this (m) it shoves the player even unhurt.")]
        [SerializeField] private float shoveDistance = 4f;
        [Tooltip("Closer than this (m) it charges even unhurt (0: never; the woolly rhinoceros does, #87).")]
        [SerializeField] private float chargeDistance;
        [Tooltip("Real seconds of grazing in one spot before it moves on (random in this range).")]
        [SerializeField] private Vector2 grazeSeconds = new Vector2(8f, 20f);
        [Tooltip("Herd mates within this distance (m) run when one of them is hurt.")]
        [SerializeField] private float herdAlarmRadius = 70f;
        [Tooltip("Strikes in one charge before it turns back to the herd.")]
        [SerializeField] private int strikesPerCharge = 3;
        [SerializeField] private float chargeSeconds = 14f;

        private static readonly List<MammothBrain> all = new List<MammothBrain>();

        private State state;
        private float stateTime, nextMove, lastStrike = -10f;
        private int strikes;
        private Vector3 fleeFrom;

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

        protected override void OnSpawned() => SetState(State.Graze);

        private void SetState(State s)
        {
            state = s;
            stateTime = 0f;
            if (s == State.Charge) strikes = 0;
        }

        private bool FireGuardsPlayer() =>
            definition.fearsFire && player != null && HeatSource.FearSourceAt(player.position) != null;

        protected override void Think(float dt, float distToPlayer)
        {
            stateTime += dt;
            bool noticed = !PlayerDead && senses.Awareness > 0.3f;

            switch (state)
            {
                case State.Graze:
                    if (noticed && distToPlayer < personalSpace) { Stop(); Trumpet(); SetState(State.Wary); break; }
                    Graze();
                    break;

                case State.Wary:
                    if (PlayerDead || distToPlayer > personalSpace * 1.3f) { SetState(State.Graze); break; }
                    if (distToPlayer < chargeDistance && noticed && !FireGuardsPlayer()) { Trumpet(); SetState(State.Charge); break; }
                    if (distToPlayer < shoveDistance && !FireGuardsPlayer()) { TryStrike(); break; }
                    if (distToPlayer < walkAwayDistance) { if (Arrived(2f)) MoveAwayFrom(player.position, 20f, definition.walkSpeed * 1.6f); }
                    else FaceTowards(player.position, dt);
                    if (Random.value < dt * 0.08f) Trumpet();
                    break;

                case State.Charge:
                    if (PlayerDead || FireGuardsPlayer()) { fleeFrom = player != null ? player.position : transform.position; SetState(State.Flee); break; }
                    MoveTo(player.position, definition.runSpeed);
                    if (distToPlayer < definition.attackRange && TryStrike() && ++strikes >= strikesPerCharge) SetState(State.Wary);
                    else if (stateTime > chargeSeconds) SetState(State.Wary);
                    break;

                case State.Flee:
                    Vector3 away = transform.position - fleeFrom; away.y = 0f;
                    if (Arrived(3f)) MoveAwayFrom(fleeFrom, 35f, IsTired ? definition.tiredRunSpeed : definition.runSpeed);
                    if (away.magnitude > definition.fleeDistance) SetState(State.Graze);
                    break;
            }
        }

        /// <summary>Slow steps from one patch of grass to the next, keeping near the herd.</summary>
        private void Graze()
        {
            if (!Arrived(1.5f) || Time.time < nextMove) return;
            nextMove = Time.time + Random.Range(grazeSeconds.x, grazeSeconds.y);
            MoveTo(RandomPointAround(HerdCentre(), definition.wanderRadius), definition.walkSpeed);
        }

        private Vector3 HerdCentre()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var m in all)
                if (!m.IsDead && (m.transform.position - transform.position).sqrMagnitude < herdAlarmRadius * herdAlarmRadius)
                { sum += m.transform.position; n++; }
            return n > 0 ? sum / n : transform.position;
        }

        private void MoveAwayFrom(Vector3 from, float metres, float speed)
        {
            Vector3 d = transform.position - from; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = transform.forward;
            MoveTo(transform.position + d.normalized * metres, speed);
        }

        private bool TryStrike()
        {
            if (Time.time - lastStrike < definition.attackCooldown) return false;
            lastStrike = Time.time;
            if (!HurtTarget(definition.attackDamage, 1.5f)) return true;
            Trumpet();
            return true;
        }

        protected override void Die()
        {
            base.Die();
            // A great hunt: a rare music moment for a player close enough to have taken part.
            if (!restoring && player != null && (player.position - transform.position).sqrMagnitude < 60f * 60f)
                PlayerAudio.PlayMusic(PlayerAudio.Sfx.Triumph);
        }

        private void Trumpet() => PlayerAudio.PlayNamedAt("trumpet", transform.position, 1f, 250f);

        protected override void OnHurt(HitInfo hit)
        {
            Vector3 from = player != null ? player.position : hit.Point;
            foreach (var m in all)
                if (m != this && !m.IsDead && (m.transform.position - transform.position).sqrMagnitude < herdAlarmRadius * herdAlarmRadius)
                    m.Panic(from);
            if (Health01 < definition.fleeHealthFraction) Panic(from);
            else if (state != State.Charge) { Trumpet(); SetState(State.Charge); }
        }

        /// <summary>Runs from a danger (a hurt herd mate, a fire, its own wounds).</summary>
        private void Panic(Vector3 from)
        {
            if (state == State.Charge && Health01 >= definition.fleeHealthFraction) return;
            fleeFrom = from;
            SetState(State.Flee);
            MoveAwayFrom(from, 35f, definition.runSpeed);
        }
    }
}

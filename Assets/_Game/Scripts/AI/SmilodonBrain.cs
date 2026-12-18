using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.AI
{
    /// <summary>
    /// Sabre-tooth cat (Smilodon fatalis): a lone ambush hunter, not a runner. It notices you, then creeps closer, freezing
    /// whenever you look straight at it, and pounces from a short distance with one heavy strike. After the pounce it
    /// backs off and waits before it tries again. It hunts the herds too. A burning fire keeps it out; badly hurt, it runs.
    /// </summary>
    public class SmilodonBrain : AnimalBrain
    {
        private enum State { Roam, Stalk, Pounce, Retreat, Flee }

        [Tooltip("It starts to stalk once its senses are this sure of you (0 to 1).")]
        [Range(0f, 1f), SerializeField] private float stalkAwareness = 0.45f;
        [Tooltip("The pounce starts from this distance (m).")]
        [SerializeField] private float pounceDistance = 7f;
        [Tooltip("Creeping speed as a share of its walk speed, when you are not looking at it.")]
        [SerializeField] private float creepSpeedFactor = 1.3f;
        [Tooltip("It freezes (no step) when you look within this angle (degrees) of it and it is closer than freezeDistance.")]
        [SerializeField] private float freezeAngle = 28f;
        [SerializeField] private float freezeDistance = 30f;
        [Tooltip("Real seconds of stalking before it gives up and goes back to roaming.")]
        [SerializeField] private float stalkGiveUpSeconds = 60f;
        [SerializeField] private float pounceGiveUpSeconds = 6f;
        [SerializeField] private float retreatSeconds = 10f;
        [Tooltip("Seconds after a pounce before it stalks you again.")]
        [SerializeField] private float calmSeconds = 25f;

        private State state;
        private float stateTime, calmUntil, lastStrike = -10f;
        private Vector3 fleeFrom;

        private const float DangerPingSeconds = 1f;
        private float dangerPing;

        protected override void OnSpawned()
        {
            calmUntil = 0f;
            SetState(State.Roam);
        }

        private void SetState(State s)
        {
            state = s;
            stateTime = 0f;
        }

        private bool FireGuardsPlayer() =>
            definition.fearsFire && player != null && HeatSource.FearSourceAt(player.position) != null;

        /// <summary>The player is looking straight towards the cat (so it holds still instead of creeping).</summary>
        private bool PlayerLooksAtMe()
        {
            var cam = Camera.main;
            Vector3 look = cam != null ? cam.transform.forward : player.forward;
            Vector3 to = transform.position - player.position; to.y = 0f; look.y = 0f;
            if (to.sqrMagnitude < 0.01f || look.sqrMagnitude < 0.01f) return false;
            return Vector3.Angle(look, to) < freezeAngle;
        }

        protected override void Think(float dt, float distToPlayer)
        {
            stateTime += dt;
            if ((state == State.Stalk || state == State.Pounce) && (dangerPing -= dt) <= 0f && !FireGuardsPlayer())
            {
                dangerPing = DangerPingSeconds;
                GameEvents.Danger(transform.position);
            }

            // never walk into the light of a fire: back out of it
            var fireNearMe = HeatSource.FearSourceAt(transform.position);
            if (definition.fearsFire && fireNearMe != null && state != State.Flee)
            {
                Vector3 outDir = transform.position - fireNearMe.transform.position; outDir.y = 0f;
                if (outDir.sqrMagnitude < 0.01f) outDir = transform.forward;
                MoveTo(fireNearMe.transform.position + outDir.normalized * (fireNearMe.fearRadius + 2.5f), definition.runSpeed * 0.7f);
                if (state == State.Pounce || state == State.Stalk) SetState(State.Retreat);
                return;
            }
            if (PlayerDead && state != State.Flee && state != State.Roam) SetState(State.Roam);

            switch (state)
            {
                case State.Roam:
                    if (!PlayerDead && player != null && Time.time > calmUntil && senses.Awareness > stalkAwareness && !FireGuardsPlayer() && !IsEating)
                    {
                        SetState(State.Stalk);
                        break;
                    }
                    if (TickHunt(dt)) break;
                    if (Arrived() && stateTime > 5f)
                    {
                        MoveTo(RandomPointAround(transform.position, definition.wanderRadius), definition.walkSpeed);
                        stateTime = 0f;
                    }
                    break;

                case State.Stalk:
                    if (FireGuardsPlayer() || stateTime > stalkGiveUpSeconds) { calmUntil = Time.time + calmSeconds * 0.5f; SetState(State.Roam); break; }
                    if (distToPlayer < pounceDistance) { SetState(State.Pounce); PlayerAudio.PlayNamedAt("growl", transform.position, 1f, 40f); break; }
                    FaceTowards(player.position, dt);
                    if (distToPlayer < freezeDistance && PlayerLooksAtMe()) { Stop(); break; }
                    MoveTo(player.position, definition.walkSpeed * creepSpeedFactor);
                    break;

                case State.Pounce:
                    if (FireGuardsPlayer()) { SetState(State.Retreat); break; }
                    MoveTo(player.position, definition.runSpeed);
                    if (distToPlayer < definition.attackRange && Time.time - lastStrike > definition.attackCooldown)
                    {
                        lastStrike = Time.time;
                        if (HurtTarget(definition.attackDamage, 1.4f)) PlayerAudio.PlayNamedAt("roar", transform.position, 1f, 45f);
                        calmUntil = Time.time + calmSeconds;
                        SetState(State.Retreat);
                    }
                    else if (stateTime > pounceGiveUpSeconds) { calmUntil = Time.time + calmSeconds; SetState(State.Retreat); }
                    break;

                case State.Retreat:
                    if (player != null)
                    {
                        Vector3 away = transform.position - player.position; away.y = 0f;
                        if (Arrived(1.5f)) MoveTo(transform.position + away.normalized * 20f, definition.runSpeed * 0.6f);
                    }
                    if (stateTime > retreatSeconds) SetState(State.Roam);
                    break;

                case State.Flee:
                    Vector3 dir = transform.position - fleeFrom; dir.y = 0f;
                    if (Arrived(2f)) MoveTo(transform.position + dir.normalized * 30f, definition.runSpeed);
                    if (dir.magnitude > definition.fleeDistance) { calmUntil = Time.time + calmSeconds * 3f; SetState(State.Roam); }
                    break;
            }
        }

        protected override void OnHurt(HitInfo hit)
        {
            DropHunt();
            if (Health01 < definition.fleeHealthFraction || (hit.Fire && definition.fearsFire))
            {
                fleeFrom = player != null ? player.position : hit.Point;
                SetState(State.Flee);
                MoveTo(transform.position + (transform.position - fleeFrom).normalized * 30f, definition.runSpeed);
            }
            else if (state != State.Pounce && player != null && !PlayerDead) SetState(State.Pounce);
        }
    }
}

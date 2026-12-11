using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>
    /// Hare: grazes in short hops. When it notices you it freezes for a moment (ears up),
    /// then bolts away in a zigzag and settles somewhere far off. It only sprints in short bursts:
    /// keep after it and it tires and slows down.
    /// </summary>
    public class HareBrain : AnimalBrain
    {
        private enum State { Graze, Freeze, Flee }

        [SerializeField] private float zigzagInterval = 0.7f;
        [SerializeField] private float zigzagAngle = 40f;
        [Tooltip("Awareness above which the hare freezes.")]
        [SerializeField] private float freezeAwareness = 0.35f;
        [Tooltip("Awareness above which it runs at once.")]
        [SerializeField] private float fleeAwareness = 0.75f;

        private State state;
        private float stateTime;
        private float nextZig;
        private int zigSign = 1;
        private Vector3 home;
        private Vector3 threat;

        public bool IsFrozen => state == State.Freeze;
        public bool IsFleeing => state == State.Flee;

        protected override void OnSpawned()
        {
            home = transform.position;
            SetState(State.Graze);
        }

        private void SetState(State s)
        {
            state = s;
            stateTime = 0f;
            if (s == State.Freeze) Stop();
        }

        protected override void Think(float dt, float distToPlayer)
        {
            stateTime += dt;
            float a = senses.Awareness;
            endurance.Tick(dt, state == State.Flee);

            switch (state)
            {
                case State.Graze:
                    if (a > fleeAwareness || (a > freezeAwareness && distToPlayer < 6f)) { StartFlee(); break; }
                    if (a > freezeAwareness) { SetState(State.Freeze); break; }
                    if (TickForage(dt)) break;
                    if (Arrived() && stateTime > Random.Range(2f, 6f))
                    {
                        MoveTo(RandomPointAround(home, definition.wanderRadius), definition.walkSpeed);
                        stateTime = 0f;
                    }
                    break;

                case State.Freeze:
                    FaceTowards(senses.LastKnownPosition, dt);
                    if (a > fleeAwareness || distToPlayer < 7f || stateTime > definition.suspicionSeconds + 1.5f && a > freezeAwareness)
                        StartFlee();
                    else if (a < freezeAwareness * 0.5f && stateTime > 2f)
                        SetState(State.Graze);
                    break;

                case State.Flee:
                    Vector3 away = transform.position - threat; away.y = 0f;
                    float far = away.magnitude;
                    if (far > definition.fleeDistance && a < fleeAwareness)
                    {
                        home = transform.position;
                        SetState(State.Graze);
                        Stop();
                        break;
                    }
                    float speed = endurance.IsTired ? definition.tiredRunSpeed : definition.runSpeed;
                    agent.speed = speed; // slow down at once, not only at the next zig
                    if (stateTime >= nextZig)
                    {
                        nextZig = stateTime + zigzagInterval * Random.Range(0.7f, 1.3f);
                        zigSign = -zigSign;
                        Vector3 dir = Quaternion.Euler(0f, zigzagAngle * zigSign, 0f) * (far > 0.1f ? away / far : transform.forward);
                        if (!MoveTo(transform.position + dir * 8f, speed))
                            MoveTo(transform.position + Quaternion.Euler(0f, 90f * zigSign, 0f) * dir * 8f, speed);
                    }
                    if (senses.CanSeeTarget || senses.HeardSomething) threat = senses.LastKnownPosition;
                    break;
            }
        }

        private void StartFlee()
        {
            threat = senses.LastKnownPosition;
            nextZig = 0f;
            SetState(State.Flee);
        }

        protected override void OnHurt(HitInfo hit) => StartFlee();

        protected override void OnChased(Vector3 from)
        {
            if (state != State.Flee) { nextZig = 0f; SetState(State.Flee); }
            threat = from;
        }
    }
}

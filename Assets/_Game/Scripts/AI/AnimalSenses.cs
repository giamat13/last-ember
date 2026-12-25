using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>
    /// Sight (cone, shorter at night), hearing (player noise events) and smell (wind: you're smelled when the
    /// wind blows from you towards the animal). Gives an awareness level 0-1 and the last known position.
    /// </summary>
    public class AnimalSenses
    {
        private readonly AnimalDefinition def;
        private readonly Transform self;
        private Transform target;

        public float Awareness { get; private set; }
        public Vector3 LastKnownPosition { get; private set; }
        public bool CanSeeTarget { get; private set; }
        public bool HeardSomething { get; private set; }

        private float heardRadius;
        private static int sightMask;
        private Vector3 heardPos;
        private float heardTime = -10f;

        public AnimalSenses(AnimalDefinition def, Transform self)
        {
            this.def = def; this.self = self;
            GameEvents.OnNoise += OnNoise;
        }

        public void Dispose() => GameEvents.OnNoise -= OnNoise;

        public void SetTarget(Transform t) => target = t;

        private void OnNoise(Vector3 pos, float radius)
        {
            float r = radius * def.hearing;
            if ((pos - self.position).sqrMagnitude < r * r)
            {
                heardPos = pos; heardRadius = r; heardTime = Time.time;
            }
        }

        /// <summary>Night factor 0 (day) to 1 (dark night), scaled by moonlight.</summary>
        private static float Darkness()
        {
            if (!GameClock.IsNight) return 0f;
            return 1f - GameClock.MoonLight * 0.5f;
        }

        /// <summary>Fog contrast falls to 5% (what an eye can still pick out) at -ln(0.05) = 3 / density metres.</summary>
        private const float FogVisibilityOpticalDepth = 3f;

        /// <summary>Sight range cut by exponential fog; <paramref name="fogFactor"/> = how much this animal relies on its eyes.</summary>
        public static float FogLimitedRange(float range, float fogDensity, float fogFactor)
        {
            if (fogDensity <= 0f) return range;
            return Mathf.Lerp(range, Mathf.Min(range, FogVisibilityOpticalDepth / fogDensity), fogFactor);
        }

        public void Tick(float dt)
        {
            CanSeeTarget = false;
            HeardSomething = false;
            if (target == null) { Awareness = Mathf.MoveTowards(Awareness, 0f, dt * 0.2f); return; }

            Vector3 eye = self.position + Vector3.up * 0.5f;
            Vector3 targetPos = target.position + Vector3.up * 1.2f;
            Vector3 to = targetPos - eye;
            float dist = to.magnitude;
            float gain = 0f;

            // Sight
            float range = def.sightRange * Mathf.Lerp(1f, def.nightSightMultiplier, Darkness());
            range = FogLimitedRange(range, GameClock.FogDensity, def.fogSightFactor);
            bool creeps = target.TryGetComponent<Player.PlayerMotor>(out var motor) ? motor.IsCrouching
                : target.TryGetComponent<PersonBrain>(out var person) && person.Crouched; // your people hunt like you
            if (creeps) range *= 0.6f;
            if (dist < range && Vector3.Angle(self.forward, to) < def.sightAngle * 0.5f)
            {
                if (sightMask == 0) sightMask = ~LayerMask.GetMask("Player", "Animal", "FirstPerson", "Water"); // GetMask allocates
                int mask = sightMask;
                if (!Physics.Raycast(eye, to.normalized, dist - 0.5f, mask, QueryTriggerInteraction.Ignore))
                {
                    CanSeeTarget = true;
                    // Moving targets are noticed faster; close targets much faster.
                    float motion = motor != null ? Mathf.Clamp01(motor.HorizontalSpeed / 3f) : 0.5f;
                    gain += (1f - dist / range) * (0.4f + motion) * 1.6f;
                    LastKnownPosition = target.position;
                }
            }

            // Hearing
            if (Time.time - heardTime < 0.3f)
            {
                HeardSomething = true;
                float d = Vector3.Distance(heardPos, self.position);
                gain += (1f - d / Mathf.Max(1f, heardRadius)) * 2.5f;
                LastKnownPosition = heardPos;
                heardTime = -10f;
            }

            // Smell: strong when downwind of the player.
            Vector3 fromTarget = self.position - target.position; fromTarget.y = 0f;
            float fd = fromTarget.magnitude;
            float smellRange = def.smellRange * FoodScraps.SmellMultiplierAt(target.position);
            if (fd < smellRange)
            {
                float downwind = Vector3.Dot(WindSystem.Direction, fromTarget / Mathf.Max(0.01f, fd)); // 1 = wind carries scent to us
                float k = Mathf.Clamp01(downwind) * WindSystem.Strength + 0.15f;
                if (downwind > 0.3f)
                {
                    gain += (1f - fd / smellRange) * k * 0.9f;
                    LastKnownPosition = target.position;
                }
            }

            if (gain > 0f) Awareness = Mathf.Clamp01(Awareness + gain * dt);
            else Awareness = Mathf.MoveTowards(Awareness, 0f, dt * 0.08f);
        }

        public void Alert(Vector3 pos)
        {
            Awareness = 1f;
            LastKnownPosition = pos;
        }
    }
}

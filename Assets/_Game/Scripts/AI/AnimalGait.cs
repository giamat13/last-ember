using UnityEngine;
using UnityEngine.AI;

namespace LastEmber.AI
{
    /// <summary>
    /// Placeholder procedural animation for the blockout animals: legs swing, body bobs with speed,
    /// the head dips while grazing. Replaced by real rigs and clips in phase 3.
    /// </summary>
    public class AnimalGait : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private Transform head;
        [SerializeField] private Transform[] frontLegs;
        [SerializeField] private Transform[] backLegs;
        [SerializeField] private float strideMeters = 1.1f;
        [SerializeField] private float legSwingDegrees = 35f;
        [SerializeField] private float bobMeters = 0.05f;
        [Tooltip("Hares hop: front and back legs move together.")]
        [SerializeField] private bool hop;
        [SerializeField] private float grazeDipDegrees = 35f;

        private NavMeshAgent agent;
        private AnimalBrain brain;
        private float phase;
        private Vector3 bodyRest;
        private Quaternion headRest;
        private float graze;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            brain = GetComponent<AnimalBrain>();
            if (body != null) bodyRest = body.localPosition;
            if (head != null) headRest = head.localRotation;
        }

        private void Update()
        {
            if (brain != null && (brain.IsDead || brain.IsAsleep)) return;
            float speed = brain != null && brain.IsProxy ? brain.ProxySpeed : agent != null && agent.enabled ? agent.velocity.magnitude : 0f;
            phase += speed / Mathf.Max(0.1f, strideMeters) * Mathf.PI * 2f * Time.deltaTime;
            float move01 = Mathf.Clamp01(speed / 1.5f);

            float s = Mathf.Sin(phase);
            float swing = s * legSwingDegrees * move01;
            SetLegs(frontLegs, swing, 1f);
            SetLegs(backLegs, swing, hop ? 1f : -1f);

            if (body != null)
                body.localPosition = bodyRest + Vector3.up * (Mathf.Abs(Mathf.Cos(phase)) * bobMeters * move01 * (hop ? 2.5f : 1f));

            // Head down to graze when standing still and calm.
            bool calm = brain == null || !(brain is HareBrain h && (h.IsFrozen || h.IsFleeing));
            float target = speed < 0.1f && calm ? 1f : 0f;
            float idle = Mathf.PerlinNoise(Time.time * 0.3f, transform.position.x) > 0.45f ? 1f : 0f;
            var chosen = brain != null ? brain.HeadDown : null;
            if (chosen.HasValue) { target = chosen.Value ? 1f : 0f; idle = 1f; }
            graze = Mathf.MoveTowards(graze, target * idle, Time.deltaTime * 1.5f);
            if (head != null) head.localRotation = headRest * Quaternion.Euler(graze * grazeDipDegrees, 0f, 0f);
        }

        private void SetLegs(Transform[] legs, float swing, float sign)
        {
            if (legs == null) return;
            for (int i = 0; i < legs.Length; i++)
            {
                if (legs[i] == null) continue;
                // Walkers alternate left/right; hoppers move both legs of a pair together.
                float side = hop || i % 2 == 0 ? 1f : -1f;
                legs[i].localRotation = Quaternion.Euler(swing * sign * side, 0f, 0f);
            }
        }
    }
}

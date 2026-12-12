using System.Collections.Generic;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// A thrown spear: flies in a real ballistic arc, points along its velocity, damages what it hits
    /// (head / heart hits do more), then lies on the ground to be picked up again.
    /// </summary>
    public class ThrownProjectile : MonoBehaviour
    {
        private ItemStack stack;
        private Vector3 velocity;
        private GameObject thrower;
        private bool landed;
        private const float SpinDegrees = 720f;
        private float life;

        private static readonly List<ThrownProjectile> inFlight = new List<ThrownProjectile>();
        public static IReadOnlyList<ThrownProjectile> InFlight => inFlight;
        public ItemStack Stack => stack;

        private void OnEnable() => inFlight.Add(this);
        private void OnDisable() => inFlight.Remove(this);

        public static void Launch(ItemStack stack, Vector3 pos, Vector3 velocity, GameObject thrower)
        {
            if (stack?.item?.worldPrefab == null) return;
            var go = Instantiate(stack.item.worldPrefab, pos, Quaternion.LookRotation(velocity));
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            var wi = go.GetComponent<WorldItem>();
            if (wi != null) wi.enabled = false;
            var p = go.AddComponent<ThrownProjectile>();
            p.stack = stack; p.velocity = velocity; p.thrower = thrower;
        }

        private void Update()
        {
            if (landed) return;
            float dt = Time.deltaTime;
            life += dt;
            Vector3 start = transform.position;
            velocity += Physics.gravity * dt;
            Vector3 step = velocity * dt;
            if (Sweep(start, step, out var hit))
            {
                OnHit(hit);
                return;
            }
            transform.position = start + step;
            if (stack.item.throwableWhenMastered) transform.Rotate(SpinDegrees * dt, 0f, 0f); // an axe turns end over end
            else if (velocity.sqrMagnitude > 0.1f) transform.rotation = Quaternion.LookRotation(velocity);
            if (life > 8f) Land(transform.position, null);
        }

        private static bool Sweep(Vector3 start, Vector3 step, out RaycastHit hit) =>
            Physics.SphereCast(start, 0.05f, step.normalized, out hit, step.magnitude + 0.6f,
                ~LayerMask.GetMask("Player", "FirstPerson", "Water"), QueryTriggerInteraction.Ignore);

        /// <summary>The path a throw will fly. Returns the points used; on a hit the last one is where it lands.</summary>
        public static int Predict(Vector3 pos, Vector3 velocity, float dt, Vector3[] points, out bool hit)
        {
            hit = false;
            int n = 0;
            points[n++] = pos;
            while (n < points.Length)
            {
                velocity += Physics.gravity * dt;
                Vector3 step = velocity * dt;
                if (Sweep(pos, step, out var h)) { points[n++] = h.point; hit = true; break; }
                pos += step;
                points[n++] = pos;
            }
            return n;
        }

        private void OnHit(RaycastHit hit)
        {
            var target = hit.collider.GetComponentInParent<IDamageable>();
            // A miss teaches more than a hit.
            GameEvents.SkillPractice(Skill.Throwing, "throw", 2f, target == null);
            if (target != null)
            {
                bool vital = hit.collider.CompareTag("VitalSpot");
                float speedK = Mathf.Clamp01(velocity.magnitude / Mathf.Max(1f, stack.item.throwSpeed));
                float dmg = stack.item.damage * 1.4f * speedK * (vital ? 2.2f : 1f);
                target.TakeHit(new HitInfo { Damage = dmg, Point = hit.point, Direction = velocity.normalized, Source = thrower });
                PlayerAudio.PlayAt(PlayerAudio.Sfx.HitFlesh, hit.point);
                // The spear falls off the animal.
                Land(hit.point - velocity.normalized * 0.3f, null);
            }
            else
            {
                PlayerAudio.PlayAt(PlayerAudio.Sfx.HitHard, hit.point, 0.6f);
                Land(hit.point - velocity.normalized * 0.4f, hit.collider);
            }
        }

        private void Land(Vector3 pos, Collider stuckIn)
        {
            landed = true;
            if (stack.item.durability > 0)
            {
                stack.durabilityLeft--;
                if (stack.durabilityLeft <= 0)
                {
                    GameEvents.Message(Loc.Format("msg.toolbroke", stack.item.displayName.ToLowerInvariant()));
                    Destroy(gameObject);
                    return;
                }
            }
            Destroy(gameObject);
            var wi = WorldItem.Spawn(stack, pos, transform.rotation);
            if (wi != null && stuckIn != null && stuckIn is TerrainCollider)
            {
                // Stuck in the ground: no physics, angled into the earth.
                var rb = wi.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;
                wi.stuckInGround = true;
                wi.transform.position = pos + velocity.normalized * 0.35f;
            }
        }
    }
}

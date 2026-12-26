using LastEmber.Crafting;
using LastEmber.Survival;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// Another player's arms as you see them: the item they hold sits in the right fist, the forearm comes up to
    /// carry it, and a blow or a throw swings the arm. Posed on top of the walk animation, like the crouch.
    /// </summary>
    [DefaultExecutionOrder(10)] // after CharacterModel has crouched the body
    public class CharacterHands : MonoBehaviour
    {
        [Tooltip("Degrees the forearm comes forward to carry an item, and a torch.")]
        [SerializeField] private float holdElbow = 50f;
        [SerializeField] private float torchElbow = 85f;
        [Tooltip("Turn of a torch so it stands upright, as the first-person arm turns it.")]
        [SerializeField] private Vector3 torchTurn = new Vector3(0f, 0f, -62f);
        [Header("Blow: shoulder degrees (negative is forward and up)")]
        [SerializeField] private float chopRaise = -140f;
        [SerializeField] private float chopHit = -30f;
        [SerializeField] private float thrustBack = 35f;
        [SerializeField] private float thrustHit = -80f;

        private Animator animator;
        private Transform holder;
        private GameObject held;
        private ItemDefinition item;
        private bool lit;
        private float swing = -1f, seconds;
        private bool thrust;

        /// <summary>The hands are needed for something else: what they hold is out of sight (a torch still gives its light).</summary>
        public bool Free
        {
            get => free;
            set { free = value; ShowHeld(); }
        }
        private bool free;

        private void ShowHeld()
        {
            if (held != null) foreach (var r in held.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = free;
        }

        public void Hold(ItemDefinition now, bool burning)
        {
            if (now != item)
            {
                item = now;
                if (held != null) Destroy(held);
                held = null;
                if (item != null && item.worldPrefab != null) Spawn();
                lit = false;
            }
            if (lit == burning || held == null) return;
            lit = burning;
            var flame = held.GetComponentInChildren<TorchFlame>();
            if (flame != null) flame.Burning = lit;
        }

        public void Swing(bool isThrust, float duration)
        {
            swing = 0f;
            thrust = isThrust;
            seconds = Mathf.Clamp(duration, 0.1f, 3f); // came over the network
        }

        private Vector3 aimAt;
        private float aimTime, aimFor;
        private bool waves;

        /// <summary>The arm goes up towards a point for a while: pointing, or a wave.</summary>
        public void Aim(Vector3 point, float duration, bool wave)
        {
            aimAt = point;
            aimFor = duration;
            aimTime = 0f;
            waves = wave;
        }

        private void Spawn()
        {
            if (holder == null)
            {
                holder = new GameObject("Fist").transform;
                holder.SetParent(transform, false);
            }
            held = Instantiate(item.worldPrefab, holder);
            held.name = "Held_" + item.id;
            ShowHeld();
            HeldItemPose.Apply(held.transform, item);
            foreach (var col in held.GetComponentsInChildren<Collider>()) Destroy(col);
            foreach (var rb in held.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
            foreach (var mb in held.GetComponentsInChildren<MonoBehaviour>())
                if (!(mb is TorchFlame) && !(mb is HeatSource)) Destroy(mb);
        }

        private void LateUpdate()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(); // a new look brings a new body
            if (animator == null || !animator.isHuman) return;
            var upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null) return;

            bool torch = item != null && item.grip != HandGrip.Fist; // a bow is carried upright too
            float shoulder = 0f, elbow = held == null || free ? 0f : torch ? torchElbow : holdElbow;
            if (swing >= 0f)
            {
                swing += Time.deltaTime / seconds;
                float wind = thrust ? thrustBack : chopRaise, hit = thrust ? thrustHit : chopHit;
                shoulder = swing < 0.3f ? Mathf.SmoothStep(0f, wind, swing / 0.3f)
                         : swing < 0.5f ? Mathf.Lerp(wind, hit, (swing - 0.3f) / 0.2f)
                         : Mathf.SmoothStep(hit, 0f, (swing - 0.5f) / 0.5f);
                if (swing >= 1f) swing = -1f;
            }
            Vector3 right = transform.right;
            upper.rotation = Quaternion.AngleAxis(shoulder, right) * upper.rotation;
            lower.rotation = Quaternion.AngleAxis(-elbow, right) * lower.rotation;
            if (aimTime < aimFor && swing < 0f)
            {
                aimTime += Time.deltaTime;
                Vector3 to = aimAt - upper.position;
                if (waves) to = Quaternion.AngleAxis(Mathf.Sin(aimTime * 9f) * 25f, transform.forward) * to;
                var turn = Quaternion.FromToRotation(hand.position - upper.position, to);
                upper.rotation = Quaternion.Slerp(Quaternion.identity, turn, Mathf.Min(1f, aimTime * 4f, (aimFor - aimTime) * 4f)) * upper.rotation;
            }

            if (held == null) return;
            // the middle of the palm, turned with the body and with the blow
            var knuckle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            holder.SetPositionAndRotation(knuckle != null ? (hand.position + knuckle.position) * 0.5f : hand.position,
                Quaternion.AngleAxis(shoulder, right) * transform.rotation * (torch ? Quaternion.Euler(torchTurn) : Quaternion.identity));
        }
    }
}

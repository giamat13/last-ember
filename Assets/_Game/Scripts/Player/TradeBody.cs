using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// A body in a trade: plays the trade clips (made in Blender) over whatever it was doing, keeps the eyes on the other one,
    /// and lets <see cref="TradeShow"/> move the palms the last centimetres so two bodies of any height really touch.
    /// </summary>
    [DefaultExecutionOrder(20)] // after the crouch (CharacterModel) and the held item's arm (CharacterHands)
    public class TradeBody : MonoBehaviour
    {
        private const string Layer = "Trade";
        private const float Skin = 0.022f, MaxLook = 60f, LookSmoothing = 7f, FadeSeconds = 0.25f;
        private static readonly HumanBodyBones[] LeftFingers =
        {
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal,
        };
        private static readonly HumanBodyBones[] RightFingers =
        {
            HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal,
        };
        private static readonly Vector3 FistCurl = new Vector3(55f, 65f, 40f);

        /// <summary>What the eyes follow (world); null = as the clip has it.</summary>
        public Vector3? LookAt;

        private Animator animator;
        private AnimatorCullingMode culling;
        private int layer = -1;
        private Transform head;
        private Vector3 look = Vector3.forward; // where the head points now, body space
        private float weight;
        private bool playing, leaving;

        /// <summary>The body goes back to what it was doing, then this removes itself.</summary>
        public void Release() => leaving = true;

        private bool Ready()
        {
            if (animator != null)
            {
                if (layer < 0 && animator.isActiveAndEnabled) layer = animator.GetLayerIndex(Layer); // your own body wakes up a little later
                return animator.isActiveAndEnabled;
            }
            animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) { animator = null; return false; }
            culling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // the bones must be fresh each frame, or the turns add up
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            return Ready();
        }

        private void OnDestroy()
        {
            if (animator == null) return;
            animator.cullingMode = culling;
            if (layer >= 0) animator.SetLayerWeight(layer, 0f);
        }

        private Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);

        public Vector3 Chest => Ready() ? (Bone(HumanBodyBones.RightUpperArm).position + Bone(HumanBodyBones.LeftUpperArm).position) * 0.5f : transform.position + Vector3.up * 1.4f;
        public Vector3 Face => Ready() && head != null ? head.position + Vector3.up * 0.08f : transform.position + Vector3.up * 1.6f;

        /// <summary>Shows this moment (0..1) of a clip.</summary>
        public void Show(string clip, float t)
        {
            if (!Ready() || layer < 0) return;
            playing = true;
            animator.Play(clip, layer, Mathf.Min(t, 0.999f));
        }

        private void Update()
        {
            if (!Ready() || layer < 0) { if (leaving) Destroy(this); return; }
            weight = Mathf.MoveTowards(weight, playing && !leaving ? 1f : 0f, Time.deltaTime / FadeSeconds);
            animator.SetLayerWeight(layer, Mathf.SmoothStep(0f, 1f, weight));
            if (leaving && weight <= 0f) Destroy(this);
        }

        private void LateUpdate()
        {
            if (!Ready() || head == null) return;
            Vector3 want = Vector3.forward;
            if (LookAt.HasValue && !leaving) want = transform.InverseTransformDirection(LookAt.Value - Face).normalized;
            want = Vector3.RotateTowards(Vector3.forward, want, MaxLook * Mathf.Deg2Rad, 0f);
            look = Vector3.Slerp(look, want, 1f - Mathf.Exp(-LookSmoothing * Time.deltaTime));
            var turn = Quaternion.FromToRotation(transform.forward, transform.TransformDirection(look)); // on top of the clip's own nods
            var neck = Bone(HumanBodyBones.Neck);
            if (neck != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, turn, 0.4f) * neck.rotation;
            head.rotation = Quaternion.Slerp(Quaternion.identity, turn, neck != null ? 0.6f : 1f) * head.rotation;
        }

        // ---------- Palms ----------

        /// <summary>Out of the palm: with the fingers ahead and the thumb up, the right palm faces left and the left one right.</summary>
        public static Vector3 Out(bool left, Quaternion frame) => frame * (left ? Vector3.right : Vector3.left);

        /// <summary>Where the skin of the palm is now. Its frame: forward = fingers, up = thumb.</summary>
        public Vector3 Palm(bool left, out Quaternion frame)
        {
            frame = transform.rotation;
            if (!Ready()) return Chest;
            Hand(left, out var hand, out float half, out frame);
            return hand.position + frame * Vector3.forward * half + Out(left, frame) * Skin;
        }

        private void Hand(bool left, out Transform hand, out float half, out Quaternion frame)
        {
            hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var fingers = left ? LeftFingers : RightFingers;
            Vector3 along = Bone(fingers[1]).position - hand.position;
            half = along.magnitude * 0.5f;
            frame = Quaternion.LookRotation(along, Bone(fingers[0]).position - Bone(fingers[3]).position);
        }

        /// <summary>Puts the palm exactly there, the arm following from the pose it is in; fist closes the fingers further (0..1).</summary>
        public void Reach(bool left, Vector3 palm, Quaternion frame, float fist = 0f)
        {
            if (!Ready()) return;
            var upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var lower = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Hand(left, out var hand, out float half, out var now);
            Vector3 faces = Out(left, frame);
            Vector3 wrist = palm - faces * Skin - frame * Vector3.forward * half;
            var turned = frame * Quaternion.Inverse(now) * hand.rotation;

            Vector3 from = upper.position, to = wrist - from;
            float a = Vector3.Distance(from, lower.position), b = Vector3.Distance(lower.position, hand.position);
            float reach = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.997f);
            to.Normalize();
            Vector3 bend = Vector3.ProjectOnPlane(lower.position - from, to).normalized;
            float cos = Mathf.Clamp((a * a + reach * reach - b * b) / (2f * a * reach), -1f, 1f);
            Vector3 elbow = from + to * (a * cos) + bend * (a * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(lower.position - from, elbow - from) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, from + to * reach - lower.position) * lower.rotation;

            // half of the wrist's turn sits in the forearm, as in a real arm
            var twist = turned * Quaternion.Inverse(hand.rotation);
            Vector3 axis = (hand.position - lower.position).normalized;
            float round = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(twist.x, twist.y, twist.z), axis), twist.w) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, round) * 0.5f, axis) * lower.rotation;
            hand.rotation = turned;

            if (fist <= 0f) return;
            foreach (var finger in left ? LeftFingers : RightFingers)
            {
                var joint = Bone(finger);
                for (int i = 0; i < 3 && joint != null && joint.childCount > 0; i++)
                {
                    var next = joint.GetChild(0);
                    Vector3 over = Vector3.Cross(next.position - joint.position, faces);
                    if (over.sqrMagnitude > 1e-10f) joint.rotation = Quaternion.AngleAxis(FistCurl[i] * fist, over.normalized) * joint.rotation;
                    joint = next;
                }
            }
        }
    }
}

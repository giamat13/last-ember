using LastEmber.Core;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// Shows a character with a given look: the right body, its shape sliders, skin and hair.
    /// Walks or stands by how fast this object moves, so it works for the local player and for others alike.
    /// </summary>
    public class CharacterModel : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private GameObject model;
        private bool modelFemale;
        private Animator animator;
        private SkinnedMeshRenderer body;
        private MaterialPropertyBlock block;
        private Vector3 lastPosition;
        private float speed;
        private PlayerMotor motor;   // set for this computer's own player
        private float crouch;        // 0 standing .. 1 crouched

        [Header("Crouch (bent legs, no extra clip)")]
        [SerializeField] private float crouchThigh = 70f;
        [SerializeField] private float crouchKnee = 110f;
        [SerializeField] private float crouchLean = 20f;
        [SerializeField] private float crouchDrop = 0.38f;
        [SerializeField] private float crouchSpeed = 8f;

        /// <summary>Another player's crouch, as their computer said (the own player reads its motor).</summary>
        public bool Crouching { get; set; }

        /// <summary>Another player's hide cover (the own player reads its vitals).</summary>
        public bool Covered { get; set; }

        private PlayerVitals vitals;
        private GameObject cloak;

        public void Apply(CharacterLook look)
        {
            var art = CharacterArt.Instance;
            if (look == null || art == null) return;
            if (model == null || modelFemale != look.female) Spawn(art, look.female);

            SetShape("Heavy", Mathf.Clamp01(look.weight * 2f - 1f));
            SetShape("Thin", Mathf.Clamp01(1f - look.weight * 2f));
            SetShape("Muscular", look.muscle);
            SetShape("Old", look.age);
            SetShape("African", look.african);
            SetShape("Asian", look.asian);

            block ??= new MaterialPropertyBlock();
            block.SetColor(BaseColorId, art.skinTint.Evaluate(look.skin));
            body.SetPropertyBlock(block, 0);

            var styles = art.HairOf(look.female);
            string prefix = look.female ? "SK_Hair_F_" : "SK_Hair_M_";
            string chosen = look.hair > 0 && look.hair <= styles.Length ? prefix + styles[look.hair - 1] : null;
            var hairBlock = new MaterialPropertyBlock();
            hairBlock.SetColor(BaseColorId, art.hairTint.Evaluate(look.hairColor));
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.name.StartsWith("SK_Hair_")) continue;
                r.gameObject.SetActive(r.name == chosen);
                r.SetPropertyBlock(hairBlock);
            }
        }

        private void Spawn(CharacterArt art, bool isFemale)
        {
            if (model != null) Destroy(model);
            model = Instantiate(isFemale ? art.female : art.male, transform, false);
            modelFemale = isFemale;
            animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = art.controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("SK_Human_")) body = r;
            lastPosition = transform.position;
            motor = GetComponentInParent<PlayerMotor>();
            vitals = GetComponentInParent<PlayerVitals>();
            cloak = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("SK_Cloak_")) cloak = r.gameObject;
        }

        private void SetShape(string shape, float value)
        {
            int i = body.sharedMesh.GetBlendShapeIndex(shape);
            if (i >= 0) body.SetBlendShapeWeight(i, value * 100f);
        }

        private void Update()
        {
            if (animator == null || Time.deltaTime <= 0f) return;
            var art = CharacterArt.Instance;
            Vector3 moved = transform.position - lastPosition;
            lastPosition = transform.position;
            moved.y = 0f;
            float now = Mathf.Min(moved.magnitude / Time.deltaTime, 20f); // a teleport is not a sprint
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-art.speedSmoothing * Time.deltaTime));
            animator.SetFloat(SpeedId, Mathf.Min(speed, art.walkClipSpeed));
            animator.speed = speed > art.walkClipSpeed ? speed / art.walkClipSpeed : 1f;
        }
    
        private void LateUpdate()
        {
            if (animator == null || !animator.isHuman) return;
            bool covered = vitals != null ? vitals.IsCoveredWithHide : Covered;
            if (cloak != null && cloak.activeSelf != covered) cloak.SetActive(covered);
            bool want = motor != null ? motor.IsCrouching : Crouching;
            crouch = Mathf.MoveTowards(crouch, want ? 1f : 0f, crouchSpeed * Time.deltaTime);
            if (crouch <= 0f) return;
            Vector3 right = transform.right;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            hips.position -= transform.up * (crouchDrop * crouch);
            Bend(HumanBodyBones.Spine, crouchLean, right);
            foreach (var side in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                                         (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot) })
            {
                Bend(side.Item1, -crouchThigh, right);
                Bend(side.Item2, crouchKnee, right);
                Bend(side.Item3, crouchThigh - crouchKnee, right); // keeps the foot flat
            }
        }

        private void Bend(HumanBodyBones bone, float degrees, Vector3 axis)
        {
            var t = animator.GetBoneTransform(bone);
            if (t != null) t.rotation = Quaternion.AngleAxis(degrees * crouch, axis) * t.rotation;
        }
    }
}

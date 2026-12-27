using LastEmber.Core;
using LastEmber.Crafting;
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
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        private GameObject model;
        private bool modelFemale;
        private Animator animator;
        private SkinnedMeshRenderer body;
        private SkinnedMeshRenderer[] parts; // body, eyes, brows, hair, cloak: all carry the look's shape keys
        private SkinnedMeshRenderer eyes;
        private Mesh baked;
        private Vector3 faceInHead; // the eyes' centre in head-bone space, so shapes that move the face are followed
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

        [Header("Swimming (lies on the water and strokes, no extra clip)")]
        [SerializeField] private float swimFromDepth = 1f;   // feet this far under the surface: swimming
        [SerializeField] private float swimHips = 0.15f;     // hips this far under the surface
        [SerializeField] private float treadLean = 30f, strokeLean = 75f;
        [SerializeField] private float strokesPerSecond = 0.7f;
        [SerializeField] private float kickAngle = 22f;
        private float swim, stroke;

        private bool Swims => motor != null ? motor.IsSwimming :
            LastEmber.World.RiverWater.HasWater && !LastEmber.World.RiverWater.FrozenAt(transform.position) &&
            transform.position.y < LastEmber.World.RiverWater.Level - swimFromDepth;

        /// <summary>Another player's crouch, as their computer said (the own player reads its motor).</summary>
        public bool Crouching { get; set; }
        public bool Lying { get; set; }

        /// <summary>Another player's hide cover (the own player reads its vitals).</summary>
        public bool Covered { get; set; }

        private PlayerVitals vitals;
        private GameObject cloak;
        private WornClothes worn;

        /// <summary>The head bone (the creator's camera looks at it), null before a look is applied.</summary>
        public Transform Head => animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

        /// <summary>Between the eyes, where the creator's close-up looks.</summary>
        public Vector3 FacePoint => Head != null ? Head.TransformPoint(faceInHead) : transform.position;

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

            SetPair("Neck", look.neck);
            SetPair("NoseSize", look.noseSize);
            SetPair("NoseWidth", look.noseWidth);
            SetPair("NoseHump", look.noseHump);
            SetPair("NoseTip", look.noseTip);
            SetPair("Jaw", look.jaw);
            SetPair("Chin", look.chin);
            SetPair("MouthWidth", look.mouthWidth);
            SetPair("Lips", look.lips);
            SetPair("Cheeks", look.cheeks);
            SetPair("Ears", look.ears);
            SetPair("EarShape", look.earShape);
            model.transform.localScale = Vector3.one * Mathf.Lerp(art.heightScale.x, art.heightScale.y, look.height);
            var head = Head; // humanoid clips don't animate scale, so this stays
            if (head != null) head.localScale = Vector3.one * Mathf.Lerp(art.headScale.x, art.headScale.y, look.headSize);
            if (head != null && eyes != null)
            {
                baked ??= new Mesh();
                eyes.BakeMesh(baked);
                var t = eyes.transform;
                faceInHead = head.InverseTransformPoint(Matrix4x4.TRS(t.position, t.rotation, Vector3.one).MultiplyPoint3x4(baked.bounds.center));
            }

            block ??= new MaterialPropertyBlock();
            block.SetColor(BaseColorId, art.skinTint.Evaluate(look.skin));
            body.SetPropertyBlock(block, 0);
            if (art.clothesTint != null && body.sharedMaterials.Length > 1)
            {
                var clothes = new MaterialPropertyBlock();
                clothes.SetColor(BaseColorId, art.clothesTint.Evaluate(look.clothes));
                body.SetPropertyBlock(clothes, 1);
            }

            var styles = art.HairOf(look.female);
            string prefix = look.female ? "SK_Hair_F_" : "SK_Hair_M_";
            string chosen = look.hair > 0 && look.hair <= styles.Length ? prefix + styles[look.hair - 1] : null;
            var hairBlock = new MaterialPropertyBlock();
            hairBlock.SetColor(BaseColorId, art.hairTint.Evaluate(look.hairColor));
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name.StartsWith("SK_Brows_")) r.SetPropertyBlock(hairBlock);
                if (r.name.StartsWith("SK_Eyes_") && art.eyeColours != null && art.eyeColours.Length > 0)
                {
                    var eyeBlock = new MaterialPropertyBlock();
                    eyeBlock.SetTexture(BaseMapId, art.eyeColours[Mathf.Clamp(look.eyes, 0, art.eyeColours.Length - 1)]);
                    r.SetPropertyBlock(eyeBlock);
                }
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
            parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in parts)
            {
                if (r.name.StartsWith("SK_Human_")) body = r;
                if (r.name.StartsWith("SK_Eyes_")) eyes = r;
            }
            lastPosition = transform.position;
            motor = GetComponentInParent<PlayerMotor>();
            vitals = GetComponentInParent<PlayerVitals>();
            cloak = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("SK_Cloak_")) cloak = r.gameObject;
        }

        // A middle-is-average slider drives two shapes: "<name>Less" below 0.5, "<name>More" above.
        private void SetPair(string shape, float value)
        {
            SetShape(shape + "Less", Mathf.Clamp01(1f - value * 2f));
            SetShape(shape + "More", Mathf.Clamp01(value * 2f - 1f));
        }

        private void SetShape(string shape, float value)
        {
            float weight = value * 100f * CharacterArt.Instance.StrengthOf(shape);
            foreach (var r in parts)
            {
                int i = r.sharedMesh.GetBlendShapeIndex(shape);
                if (i >= 0) r.SetBlendShapeWeight(i, weight);
            }
        }

        private void OnEnable()
        {
            lastPosition = transform.position; // hidden while you walked: that was no sprint
            speed = 0f;
        }

        private void OnDestroy()
        {
            if (baked != null) Destroy(baked);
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
            swim = Mathf.MoveTowards(swim, Swims ? 1f : 0f, 3f * Time.deltaTime);
            animator.SetFloat(SpeedId, swim > 0f ? 0f : Mathf.Min(speed, art.walkClipSpeed)); // no walking in the water
            animator.speed = swim <= 0f && speed > art.walkClipSpeed ? speed / art.walkClipSpeed : 1f;
        }
    
        private void LateUpdate()
        {
            if (animator == null || !animator.isHuman) return;
            bool covered = vitals != null ? vitals.IsCoveredWithHide : Covered;
            if (cloak != null && cloak.activeSelf != covered) cloak.SetActive(covered);
            if (vitals != null)
            {
                if (worn == null && !TryGetComponent(out worn)) worn = gameObject.AddComponent<WornClothes>();
                worn.Show(vitals.WornItem(ClothingSlot.Head), vitals.WornItem(ClothingSlot.Body));
            }
            if (swim > 0f) { PoseSwimming(); return; }
            if (Lying) { PoseLying(); return; }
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

        private void PoseSwimming()
        {
            float go = Mathf.Clamp01(speed); // treading water when still, a crawl when moving
            stroke = Mathf.Repeat(stroke + Time.deltaTime * strokesPerSecond * Mathf.Lerp(0.6f, 1f, go), 1f);
            Vector3 right = transform.right;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            float lean = Mathf.Lerp(treadLean, strokeLean, go) * swim;
            var at = hips.position;
            at.y = Mathf.Lerp(at.y, LastEmber.World.RiverWater.Level - swimHips, swim);
            hips.position = at;
            hips.rotation = Quaternion.AngleAxis(lean, right) * hips.rotation;
            Turn(HumanBodyBones.Head, -lean * 0.8f, right); // face out of the water
            float kick = Mathf.Sin(stroke * Mathf.PI * 4f) * kickAngle * swim;
            Turn(HumanBodyBones.LeftUpperLeg, kick, right);
            Turn(HumanBodyBones.RightUpperLeg, -kick, right);
            Turn(HumanBodyBones.LeftUpperArm, -stroke * 360f * swim, right);
            Turn(HumanBodyBones.RightUpperArm, -(stroke + 0.5f) * 360f * swim, right);
        }

        /// <summary>Asleep: the arms rest along the body, not up in the air as the standing clip holds them once laid back.</summary>
        private void PoseLying()
        {
            foreach (var (top, mid, end) in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
                                                    (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) })
            {
                Point(top, mid);
                Point(mid, end);
            }
        }

        private void Point(HumanBodyBones bone, HumanBodyBones next)
        {
            var from = animator.GetBoneTransform(bone);
            var to = animator.GetBoneTransform(next);
            if (from == null || to == null) return;
            Vector3 side = transform.right * Mathf.Sign(Vector3.Dot(from.position - transform.position, transform.right));
            from.rotation = Quaternion.FromToRotation(to.position - from.position, -transform.up + side * 0.12f) * from.rotation;
        }

        private void Turn(HumanBodyBones bone, float degrees, Vector3 axis)
        {
            var t = animator.GetBoneTransform(bone);
            if (t != null) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        private void Bend(HumanBodyBones bone, float degrees, Vector3 axis)
        {
            var t = animator.GetBoneTransform(bone);
            if (t != null) t.rotation = Quaternion.AngleAxis(degrees * crouch, axis) * t.rotation;
        }
    }
}

using LastEmber.Core;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// V switches between first-person and a camera behind the player, where your own character shows.
    /// Portrait (the character creator) puts the camera in front, looking at you.
    /// </summary>
    [DefaultExecutionOrder(50)] // after PlayerLook has placed the eye
    public class ThirdPersonView : MonoBehaviour
    {
        private CharacterModel model;
        [SerializeField] private Vector3 behind = new Vector3(0.35f, 0.15f, -2.4f);
        [Header("Character creator: whole body .. face")]
        [SerializeField] private float bodyAimHeight = 0.95f;
        [SerializeField] private Vector2 bodyDistance = new Vector2(2.15f, 0.48f);
        [Tooltip("Sideways shift of the camera, so the character stands right of the menus.")]
        [SerializeField] private Vector2 sideShift = new Vector2(0.62f, 0.14f);
        [SerializeField] private float faceAimUp = -0.04f;
        [SerializeField, Min(0.1f)] private float zoomSpeed = 6f;
        [SerializeField, Min(0f)] private float wallMargin = 0.2f;
        [SerializeField, Min(0.01f)] private float cameraRadius = 0.15f;

        /// <summary>Camera in front of the player (character creator).</summary>
        public bool Portrait { get; set; }
        public bool Active { get; private set; }

        private PlayerContext ctx;
        private Renderer[] hands;
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private bool wasAway;
        private float creatorTurn, creatorClose, closeNow;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            model = GetComponentInChildren<CharacterModel>(true);
            GameEvents.OnCreatorView += SetCreatorView;
        }

        private void OnDestroy() => GameEvents.OnCreatorView -= SetCreatorView;

        private void SetCreatorView(float turn, float close)
        {
            creatorTurn = turn;
            creatorClose = close;
        }

        private void LateUpdate()
        {
            if (ctx == null || ctx.Camera == null) return;
            if (!ctx.InputBlocked && ctx.Controls.View.WasPressedThisFrame()) Active = !Active;
            bool away = Active || Portrait;
            if (model != null) model.gameObject.SetActive(away);

            var cam = ctx.Camera.transform;
            if (away)
            {
                var eye = cam.parent;
                if (Portrait) PlacePortrait(cam);
                else
                {
                    cam.position = Clear(eye.position, eye.position + eye.rotation * behind);
                    cam.rotation = eye.rotation;
                }
            }
            else if (wasAway)
            {
                cam.localPosition = Vector3.zero;
                cam.localRotation = Quaternion.identity;
            }
            if (away || wasAway) HideHands(away);
            wasAway = away;
            if (!Portrait && closeNow != 0f) // the creator closed: face forward again
            {
                closeNow = creatorTurn = creatorClose = 0f;
                if (model != null) model.transform.localRotation = Quaternion.identity;
            }
        }

        // In front of the character, from the whole body to a close-up of the face, the character turned by the creator.
        private void PlacePortrait(Transform cam)
        {
            closeNow = Mathf.Lerp(closeNow, creatorClose, 1f - Mathf.Exp(-zoomSpeed * Time.deltaTime));
            if (closeNow == 0f) closeNow = 1e-5f; // marks the portrait as used
            Quaternion facing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Vector3 aim = transform.position + Vector3.up * bodyAimHeight;
            if (model != null && model.Head != null) aim = Vector3.Lerp(aim, model.FacePoint + Vector3.up * faceAimUp, closeNow);
            if (model != null) model.transform.localRotation = Quaternion.Euler(0f, creatorTurn, 0f);
            Vector3 side = facing * Vector3.right * Mathf.Lerp(sideShift.x, sideShift.y, closeNow);
            Vector3 want = aim + side + facing * Vector3.forward * Mathf.Lerp(bodyDistance.x, bodyDistance.y, closeNow);
            cam.position = Clear(aim + side, want);
            cam.rotation = Quaternion.LookRotation(facing * Vector3.back);
        }

        // Stops the camera before walls and ground instead of looking through them.
        private Vector3 Clear(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float length = dir.magnitude;
            if (length < 0.001f) return to;
            int n = Physics.SphereCastNonAlloc(from, cameraRadius, dir / length, hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = length;
            for (int i = 0; i < n; i++)
                if (!hits[i].collider.transform.IsChildOf(transform) && hits[i].distance < best) best = hits[i].distance;
            return from + dir / length * Mathf.Max(0f, best - wallMargin);
        }

        private void HideHands(bool hide)
        {
            var fp = GetComponentInChildren<FirstPersonHands>(true);
            if (fp == null) return;
            hands = fp.GetComponentsInChildren<Renderer>(true); // held items change, so look again
            foreach (var r in hands) r.forceRenderingOff = hide;
        }
    }
}

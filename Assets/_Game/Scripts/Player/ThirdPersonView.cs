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
        [SerializeField] private Vector3 portrait = new Vector3(0f, -0.2f, 1.5f);
        [SerializeField, Min(0f)] private float wallMargin = 0.2f;
        [SerializeField, Min(0.01f)] private float cameraRadius = 0.15f;

        /// <summary>Camera in front of the player (character creator).</summary>
        public bool Portrait { get; set; }
        public bool Active { get; private set; }

        private PlayerContext ctx;
        private Renderer[] hands;
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private bool wasAway;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            model = GetComponentInChildren<CharacterModel>(true);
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
                Vector3 offset = Portrait ? portrait : behind;
                Quaternion turn = Portrait ? Quaternion.Euler(0f, transform.eulerAngles.y, 0f) : eye.rotation;
                Vector3 want = eye.position + turn * offset;
                cam.position = Clear(eye.position, want);
                cam.rotation = Portrait ? Quaternion.LookRotation(eye.position + Vector3.down * 0.12f - cam.position) : eye.rotation;
            }
            else if (wasAway)
            {
                cam.localPosition = Vector3.zero;
                cam.localRotation = Quaternion.identity;
            }
            if (away || wasAway) HideHands(away);
            wasAway = away;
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

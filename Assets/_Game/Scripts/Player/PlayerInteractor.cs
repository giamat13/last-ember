using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// Looks at what's in front of the camera. Shows the name of what you look at up close and handles E (press or hold).
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private PlayerSettings settings;
        [SerializeField] private LayerMask mask = ~0;

        private PlayerContext ctx;
        private float holdTime;
        private IInteractable holding;

        public IInteractable Current { get; private set; }
        public Vector3 CurrentPoint { get; private set; }
        public string CurrentName { get; private set; }
        public string CurrentAction { get; private set; }
        /// <summary>0-1 while holding E on a hold interaction, else -1.</summary>
        public float HoldProgress { get; private set; } = -1f;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private void Update()
        {
            Current = null; CurrentName = null; CurrentAction = null;
            if (ctx.InputBlocked || ctx.Vitals.IsDead) { ResetHold(); return; }

            var cam = ctx.Camera.transform;
            if (Physics.Raycast(cam.position, cam.forward, out var hit, settings.interactDistance, mask, QueryTriggerInteraction.Collide))
            {
                var it = hit.collider.GetComponentInParent<IInteractable>();
                if (it == null && hit.collider.TryGetComponent<IPointInteractable>(out var spots)) it = spots.At(hit.point);
                if (it != null && !(it is Component c && c.transform.IsChildOf(transform)))
                {
                    Current = it;
                    CurrentPoint = hit.point;
                    CurrentName = it.GetDisplayName(ctx);
                    CurrentAction = it.GetActionLabel(ctx);
                }
            }

            if (Current == null || CurrentAction == null) { ResetHold(); return; }

            float hold = Current.GetHoldSeconds(ctx);
            if (hold <= 0f)
            {
                ResetHold();
                if (ctx.Controls.Interact.WasPressedThisFrame()) Current.Interact(ctx);
                return;
            }

            if (ctx.Controls.Interact.IsPressed())
            {
                if (holding != Current) { holding = Current; holdTime = 0f; }
                holdTime += Time.deltaTime;
                HoldProgress = Mathf.Clamp01(holdTime / hold);
                if (holdTime >= hold)
                {
                    var target = Current;
                    ResetHold();
                    target.Interact(ctx);
                }
            }
            else ResetHold();
        }

        private void ResetHold()
        {
            holding = null; holdTime = 0f; HoldProgress = -1f;
        }
    }
}

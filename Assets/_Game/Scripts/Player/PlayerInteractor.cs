using UnityEngine;
using LastEmber.AI;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// Looks at what's in front of the camera. Shows the name of what you look at up close and handles E (press or hold).
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private PlayerSettings settings;
        [SerializeField] private LayerMask mask = ~0;

        private readonly RaycastHit[] interactionHits = new RaycastHit[32];
        private PlayerContext ctx;
        private float holdTime;
        private IInteractable holding;
        private IKeepsProgress keeps;

        public IInteractable Current { get; private set; }
        public Vector3 CurrentPoint { get; private set; }
        public string CurrentName { get; private set; }
        public string CurrentAction { get; private set; }
        /// <summary>0-1 while holding E on a hold interaction, else -1.</summary>
        public float HoldProgress { get; private set; } = -1f;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private void Update()
        {
            if (ctx.Controls.Command.WasPressedThisFrame()) CompanionOrders.SicLooked(ctx);
            Current = null; CurrentName = null; CurrentAction = null;
            // While a line is out, E belongs to the rod (strike or pull in).
            if (ctx.InputBlocked || ctx.Vitals.IsDead || ctx.Fishing.Active) { ResetHold(); return; }

            var cam = ctx.Camera.transform;
            if (TryFindTarget(cam, out var interactable, out var hit) &&
                !(interactable is Component c && c.transform.IsChildOf(transform)))
            {
                Current = interactable;
                CurrentPoint = hit.point;
                CurrentName = interactable.GetDisplayName(ctx);
                CurrentAction = interactable.GetActionLabel(ctx);
            }

            else if (GroundDig.TryAim(ctx, cam, settings.interactDistance, mask, out hit))
            {
                Current = GroundDig.Instance;
                CurrentPoint = hit.point;
                CurrentName = Current.GetDisplayName(ctx);
                CurrentAction = Current.GetActionLabel(ctx);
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
                if (holding != Current)
                {
                    holding = Current;
                    keeps = Current is Component on ? on.GetComponent<IKeepsProgress>() : null;
                    holdTime = keeps != null ? keeps.Progress * hold : 0f;
                }
                holdTime += Time.deltaTime;
                HoldProgress = Mathf.Clamp01(holdTime / hold);
                if (keeps != null) keeps.Progress = holdTime < hold ? HoldProgress : 0f;
                if (holdTime >= hold)
                {
                    var target = Current;
                    ResetHold();
                    target.Interact(ctx);
                }
            }
            else ResetHold();
        }

        /// <summary>
        /// The water surface is a thin trigger. Look through that trigger only when it is the first hit,
        /// so a submerged pickup can win over the generic drink prompt without allowing interaction through solid ground.
        /// </summary>
        private bool TryFindTarget(Transform cam, out IInteractable target, out RaycastHit targetHit)
        {
            target = null;
            targetHit = default;

            int hitCount = Physics.RaycastNonAlloc(
                cam.position, cam.forward, interactionHits, settings.interactDistance, mask,
                QueryTriggerInteraction.Collide);
            if (hitCount == 0) return false;

            // RaycastNonAlloc does not guarantee distance order. Sort the small reusable buffer in place.
            for (int i = 1; i < hitCount; i++)
            {
                RaycastHit value = interactionHits[i];
                int j = i - 1;
                while (j >= 0 && interactionHits[j].distance > value.distance)
                {
                    interactionHits[j + 1] = interactionHits[j];
                    j--;
                }
                interactionHits[j + 1] = value;
            }

            IInteractable waterTarget = null;
            RaycastHit waterHit = default;
            // a tree's wide reach zone must not hide the fruit lying under it
            IInteractable plant = null;
            RaycastHit plantHit = default;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = interactionHits[i];
                if (hit.collider == null) continue;

                IInteractable candidate = hit.collider.GetComponentInParent<IInteractable>();
                if (candidate == null && hit.collider.TryGetComponent<IPointInteractable>(out var spots))
                    candidate = spots.At(hit.point);

                if (candidate is RiverWater)
                {
                    if (waterTarget == null)
                    {
                        waterTarget = candidate;
                        waterHit = hit;
                    }
                    continue;
                }

                if (candidate is Harvestable && hit.collider.isTrigger)
                {
                    if (plant == null) { plant = candidate; plantHit = hit; }
                    continue;
                }

                if (candidate != null)
                {
                    if (plant != null && !(candidate is WorldItem || candidate is LastEmber.AI.PersonBrain || candidate is LastEmber.AI.AnimalBrain)) break;
                    // Do not select an interactable on the far bank through the water surface.
                    if (waterTarget != null && hit.point.y > RiverWater.Level)
                        break;

                    target = candidate;
                    targetHit = hit;
                    return true;
                }

                // Ignore overlapping triggers behind the water surface, but keep ordinary colliders as blockers.
                if (waterTarget == null || !hit.collider.isTrigger) break;
            }

            if (plant != null)
            {
                target = plant;
                targetHit = plantHit;
                return true;
            }

            // Drinking remains available when no submerged interactable is behind the water trigger.
            if (waterTarget == null) return false;
            target = waterTarget;
            targetHit = waterHit;
            return true;
        }

        private void ResetHold()
        {
            holding = null; holdTime = 0f; HoldProgress = -1f;
        }
    }
}

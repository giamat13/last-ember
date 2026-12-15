using LastEmber.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// A small arrow near the edge of the screen pointing to where a heard call came from (#97), for one speaker or a
    /// hard-to-place sound. Direction only, never distance; it points to the spot of the call, not to the caller, and
    /// fades within seconds. Behind you it sits at the bottom of the screen pointing down.
    /// </summary>
    public class CallArrow : MonoBehaviour
    {
        [Tooltip("Real seconds the arrow shows, the last part fading.")]
        [SerializeField] private float showSeconds = 2.5f;
        [SerializeField] private float fadeSeconds = 0.8f;
        [Tooltip("Distance from the middle of the screen, as a share of its height.")]
        [SerializeField] private float radius = 0.36f;
        [SerializeField] private float size = 34f;

        private Image arrow;
        private Vector3 from;
        private float left;

        private void Awake()
        {
            arrow = UIFactory.Image("Arrow", transform, Color.white, HudIcons.Arrow());
            arrow.rectTransform.sizeDelta = new Vector2(size, size);
            arrow.raycastTarget = false;
            arrow.gameObject.SetActive(false);
        }

        private void OnEnable() => GameEvents.OnCallDirection += Show;
        private void OnDisable() => GameEvents.OnCallDirection -= Show;

        private void Show(Vector3 at)
        {
            from = at;
            left = showSeconds;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            left -= Time.unscaledDeltaTime;
            bool on = left > 0f && cam != null;
            if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (!on) return;
            float angle = ScreenAngle(cam.transform, from);
            var rt = arrow.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float r = radius * ((RectTransform)transform).rect.height;
            rt.anchoredPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * r;
            rt.localRotation = Quaternion.Euler(0f, 0f, -angle * Mathf.Rad2Deg);
            arrow.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / Mathf.Max(0.01f, fadeSeconds)) * 0.9f);
        }

        /// <summary>Angle (radians) of a world point around the view on the ground plane: 0 ahead, +π/2 right, π behind.</summary>
        public static float ScreenAngle(Transform view, Vector3 at)
        {
            Vector3 d = at - view.position;
            Vector3 fwd = view.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = view.up; // looking straight up or down
            fwd.y = 0f; fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            return Mathf.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, fwd));
        }
    }
}

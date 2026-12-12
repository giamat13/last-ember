using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace LastEmber.UI
{
    /// <summary>Drag to pan and use the wheel to zoom the technology map; gamepad: right stick pans, triggers zoom.</summary>
    public class TechnologyTreePanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        private RectTransform content;
        private float zoom = 1f;

        public void Initialize(RectTransform target)
        {
            content = target;
            ResetView();
        }

        public void ResetView()
        {
            if (content == null) return;
            zoom = 1f;
            content.localScale = Vector3.one;
            content.anchoredPosition = new Vector2(32f, -28f);
        }

        private const float PadPanSpeed = 900f, PadZoomPerSecond = 0.8f;

        private void Update()
        {
            var pad = Gamepad.current;
            if (content == null || pad == null) return;
            float dt = Time.unscaledDeltaTime;
            content.anchoredPosition -= pad.rightStick.ReadValue() * (PadPanSpeed * dt);
            SetZoom(zoom + (pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue()) * PadZoomPerSecond * dt);
        }

        private void SetZoom(float value)
        {
            zoom = Mathf.Clamp(value, 0.55f, 1.45f);
            content.localScale = Vector3.one * zoom;
        }

        public void OnBeginDrag(PointerEventData eventData) { }

        public void OnDrag(PointerEventData eventData)
        {
            if (content == null) return;
            var canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            content.anchoredPosition += eventData.delta / Mathf.Max(0.01f, scale);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (content == null) return;
            // The gamepad pointer turns the right stick into scroll; here that stick pans.
            if (Gamepad.current != null && Gamepad.current.rightStick.ReadValue() != Vector2.zero) return;
            SetZoom(zoom + eventData.scrollDelta.y * 0.08f);
            eventData.Use();
        }
    }
}

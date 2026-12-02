using UnityEngine;
using UnityEngine.EventSystems;

namespace LastEmber.UI
{
    /// <summary>Drag to pan and use the wheel to zoom the technology map.</summary>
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
            zoom = Mathf.Clamp(zoom + eventData.scrollDelta.y * 0.08f, 0.55f, 1.45f);
            content.localScale = Vector3.one * zoom;
            eventData.Use();
        }
    }
}

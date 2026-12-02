using UnityEngine;
using UnityEngine.EventSystems;

namespace LastEmber.UI
{
    /// <summary>Mouse drag pans the tree; the wheel zooms instead of scrolling the page.</summary>
    public class TechnologyTreePanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        private RectTransform content;
        private float zoom = 1f;

        public void Initialize(RectTransform target) => content = target;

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
            zoom = Mathf.Clamp(zoom + eventData.scrollDelta.y * 0.08f, 0.55f, 1.65f);
            content.localScale = Vector3.one * zoom;
            eventData.Use();
        }
    }
}

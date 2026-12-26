using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LastEmber.UI
{
    /// <summary>The picture of the brewing scene: drag to look around, click a thing in it.</summary>
    public class BrewView : MonoBehaviour, IDragHandler, IPointerClickHandler
    {
        public Action<float> Turned;
        public Action<Vector2> Clicked;

        public void OnDrag(PointerEventData e) => Turned?.Invoke(e.delta.x * 0.25f);

        public void OnPointerClick(PointerEventData e)
        {
            if (e.dragging) return;
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var at)) return;
            var r = rt.rect;
            Clicked?.Invoke(new Vector2((at.x - r.xMin) / r.width, (at.y - r.yMin) / r.height));
        }
    }
}

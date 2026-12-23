using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LastEmber.UI
{
    /// <summary>One area of the touch screen that follows a single finger from press to release.</summary>
    public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        public Action<PointerEventData> Pressed, Dragged;
        private const int NoFinger = int.MinValue;
        private const float TapSeconds = 0.25f;
        private int finger = NoFinger;
        private float pressedAt;
        private bool latched, wasLatched;

        /// <summary>A quick tap keeps the button down until the next tap; holding works as usual.</summary>
        public bool Latches;
        public bool Held => finger != NoFinger;
        public bool Down => Held || latched;

        public void Release() { finger = NoFinger; latched = false; }
        public void Unlatch() => latched = false;
        private void OnDisable() => Release();

        public void OnPointerDown(PointerEventData e)
        {
            if (Held) return;
            finger = e.pointerId;
            pressedAt = Time.unscaledTime;
            wasLatched = latched;
            latched = false;
            Pressed?.Invoke(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != finger) return;
            finger = NoFinger;
            latched = Latches && !wasLatched && Time.unscaledTime - pressedAt < TapSeconds;
        }

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnDrag(PointerEventData e) { if (e.pointerId == finger) Dragged?.Invoke(e); }
    }
}

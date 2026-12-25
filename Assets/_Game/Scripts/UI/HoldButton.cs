using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>A button that has to be held (pointer, touch, Enter or the gamepad) while its ring fills, so nothing is given away by a slip.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float Seconds = 0.8f;
        public Image Ring;
        public Action Done;
        /// <summary>One press is enough (taking an agreement back).</summary>
        public bool Instant;

        private Button button;
        private bool pointer, fired;
        private float held;

        private void Awake() => button = GetComponent<Button>();
        private void OnDisable() { pointer = fired = false; held = 0f; }

        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) pointer = true; }
        public void OnPointerUp(PointerEventData e) => pointer = false;
        public void OnPointerExit(PointerEventData e) => pointer = false;

        private void Update()
        {
            var events = EventSystem.current;
            bool key = events != null && events.currentSelectedGameObject == gameObject
                && events.currentInputModule is InputSystemUIInputModule input && input.submit != null && input.submit.action.IsPressed();
            bool down = (pointer || key) && button.interactable;
            if (!down) fired = false;
            held = down && !fired ? held + Time.unscaledDeltaTime : 0f;
            if (Ring != null) Ring.fillAmount = held / Seconds;
            if (held <= 0f || held < Seconds && !Instant) return;
            fired = true; // let go before the next one
            held = 0f;
            Done?.Invoke();
        }
    }
}

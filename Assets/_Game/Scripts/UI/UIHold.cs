using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>A button that acts only after being held, so nothing is made by a slip of the finger.</summary>
    public class UIHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, ISubmitHandler
    {
        private const float Seconds = 0.8f;
        private Button button;
        private RectTransform fill;
        private Action done;
        private float held = -1f;

        public void Init(Button b, RectTransform bar, Action action) { button = b; fill = bar; done = action; Show(0f); }

        public void OnPointerDown(PointerEventData e) { if (button.interactable) held = 0f; }
        public void OnPointerUp(PointerEventData e) => Stop();
        public void OnPointerExit(PointerEventData e) => Stop();
        // shortcut: a key or pad button acts at once; give it the hold too if slips happen there
        public void OnSubmit(BaseEventData e) { if (button.interactable) done?.Invoke(); }

        private void OnDisable() => Stop();
        private void Stop() { held = -1f; Show(0f); }
        private void Show(float t) { if (fill != null) fill.anchorMax = new Vector2(t, 1f); }

        private void Update()
        {
            if (held < 0f) return;
            held += Time.unscaledDeltaTime;
            Show(Mathf.Clamp01(held / Seconds));
            if (held < Seconds) return;
            Stop();
            done?.Invoke();
        }
    }
}

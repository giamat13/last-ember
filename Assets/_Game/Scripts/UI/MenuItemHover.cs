using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>Text menu choice: on hover the label warms to ember, slides right and an ember mark appears beside
    /// it. Runs on unscaled time so it works while the game is paused.</summary>
    public class MenuItemHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private float speed = 10f;
        [SerializeField] private float slide = 18f;
        [SerializeField] private Color idle = new Color(0.88f, 0.84f, 0.77f);
        [SerializeField] private Color hot = new Color(1f, 0.66f, 0.32f);

        private TextMeshProUGUI label;
        private Image marker;
        private bool over;
        private float t;

        public void Init(TextMeshProUGUI text, Image mark)
        {
            label = text;
            marker = mark;
            Apply();
        }

        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) => over = false;
        public void OnSelect(BaseEventData e) => over = true;
        public void OnDeselect(BaseEventData e) => over = false;

        private void OnDisable()
        {
            over = false;
            t = 0f;
            Apply();
        }

        private void Update()
        {
            float target = over ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.unscaledDeltaTime * speed);
            Apply();
        }

        private void Apply()
        {
            if (label == null) return;
            float e = t * t * (3f - 2f * t);
            label.color = Color.Lerp(idle, hot, e);
            label.rectTransform.offsetMin = new Vector2(slide * e, label.rectTransform.offsetMin.y);
            label.rectTransform.offsetMax = new Vector2(slide * e, label.rectTransform.offsetMax.y);
            var c = marker.color;
            marker.color = new Color(c.r, c.g, c.b, e);
        }
    }
}

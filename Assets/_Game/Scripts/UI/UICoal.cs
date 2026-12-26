using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>A menu line's coal: cold until the line is pointed at or selected, then the words brighten and it glows.</summary>
    public class UICoal : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private static readonly Color Cold = new Color(0.23f, 0.18f, 0.13f), Lit = new Color(1f, 0.6f, 0.25f);
        private TextMeshProUGUI label;
        private Image coal, glow;
        private bool over, selected, kept;

        public void Init(TextMeshProUGUI text, Image dot, Image halo)
        {
            label = text; coal = dot; glow = halo;
            Apply();
        }

        /// <summary>Stays lit: the part of a menu that is open.</summary>
        public void Keep(bool on) { kept = on; Apply(); }

        public void OnPointerEnter(PointerEventData e) { over = true; Apply(); }
        public void OnPointerExit(PointerEventData e) { over = false; Apply(); }
        public void OnSelect(BaseEventData e) { selected = true; Apply(); }
        public void OnDeselect(BaseEventData e) { selected = false; Apply(); }
        private void OnDisable() { over = selected = false; Apply(); }

        private void Apply()
        {
            if (label == null) return;
            bool hot = over || selected || kept;
            label.color = hot ? UIStyle.Ink : UIStyle.Dim;
            coal.color = hot ? Lit : Cold;
            glow.color = new Color(UIFactory.Ember.r, UIFactory.Ember.g, UIFactory.Ember.b, hot ? 0.75f : 0f);
        }
    }
}

using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LastEmber.UI
{
    /// <summary>Makes the links inside a text clickable.</summary>
    public class TextLinks : MonoBehaviour, IPointerClickHandler
    {
        private TextMeshProUGUI text;
        private Action<string> clicked;

        public static void On(TextMeshProUGUI text, Action<string> clicked)
        {
            text.raycastTarget = true;
            var links = text.gameObject.AddComponent<TextLinks>();
            links.text = text;
            links.clicked = clicked;
        }

        public void OnPointerClick(PointerEventData click)
        {
            int at = TMP_TextUtilities.FindIntersectingLink(text, click.position, click.pressEventCamera);
            if (at >= 0) clicked(text.textInfo.linkInfo[at].GetLinkID());
        }
    }
}

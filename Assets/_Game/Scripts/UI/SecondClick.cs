using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LastEmber.UI
{
    /// <summary>The right mouse button on a button (the left one is the button itself).</summary>
    public class SecondClick : MonoBehaviour, IPointerClickHandler
    {
        public Action Done;
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Right) Done?.Invoke(); }
    }
}

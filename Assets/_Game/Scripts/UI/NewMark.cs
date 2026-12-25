using TMPro;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>The small "NEW" on something an update added.</summary>
    public static class NewMark
    {
        public static GameObject Add(Transform on, Vector2 corner)
        {
            var plate = UIFactory.Image("NewMark", on, new Color(0.85f, 0.38f, 0.1f, 0.95f));
            plate.raycastTarget = false;
            plate.rectTransform.Anchor(corner, corner, corner, Vector2.zero, new Vector2(38f, 17f));
            var text = UIFactory.Text("Text", plate.transform, Loc.Get("mark.new"), 12f, Color.white);
            text.fontStyle = FontStyles.Bold;
            text.rectTransform.Stretch();
            return plate.gameObject;
        }
    }
}

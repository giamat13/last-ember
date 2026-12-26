using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>Keeps a fixed-size page whole on screens narrower or lower than it.</summary>
    public class UIStage : MonoBehaviour
    {
        private void OnEnable() => Fit();
        private void Update() => Fit();

        private void Fit()
        {
            var rt = (RectTransform)transform;
            var room = ((RectTransform)rt.parent).rect.size;
            if (room.x <= 0f || room.y <= 0f) return;
            float s = Mathf.Min(1f, room.x / rt.sizeDelta.x, room.y / rt.sizeDelta.y);
            if (!Mathf.Approximately(rt.localScale.x, s)) rt.localScale = new Vector3(s, s, 1f);
        }
    }
}

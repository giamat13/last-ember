using TMPro;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>Asked once, on the first visit to the main menu: may the game send anonymous statistics?</summary>
    public static class StatsPrompt
    {
        public static void Show(RectTransform root)
        {
            var overlay = UIFactory.Rect("StatsOverlay", root).Stretch();
            var shade = UIFactory.Image("Shade", overlay, new Color(0f, 0f, 0f, 0.8f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            var frame = UIFactory.Panel("StatsFrame", overlay, new Vector2(820f, 380f), Loc.Get("analytics.title"));
            var text = UIFactory.Text("Text", frame, Loc.Get("analytics.text"), 22f, UIFactory.Ink);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-80f, 170f));
            Answer(frame, overlay, "analytics.yes", true, -150f);
            Answer(frame, overlay, "analytics.no", false, 150f);
        }

        private static void Answer(Transform frame, RectTransform overlay, string key, bool allow, float x) =>
            UIFactory.Button(key, frame, Loc.Get(key), () => { Analytics.Choose(allow); Object.Destroy(overlay.gameObject); }, 260f, 56f, 22f)
                .GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 30f), new Vector2(260f, 56f));
    }
}

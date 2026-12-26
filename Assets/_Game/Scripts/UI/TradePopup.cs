using LastEmber.Core;
using LastEmber.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>A card that jumps up when another player wants to swap, and stays until they are answered or give up.</summary>
    public class TradePopup : MonoBehaviour
    {
        private const float StaySeconds = 20f, PopSeconds = 0.25f;
        private RectTransform box;
        private TextMeshProUGUI body;
        private float shownAt = float.NegativeInfinity;

        public static TradePopup Create(Transform parent)
        {
            var root = UIFactory.Rect("TradePopup", parent).Stretch();
            var popup = root.gameObject.AddComponent<TradePopup>();
            var card = UIFactory.Image("Box", root, UIStyle.Bark, UIStyle.BarkSprite);
            card.raycastTarget = false;
            popup.box = card.rectTransform;
            var top = new Vector2(0.5f, 1f);
            popup.box.Anchor(top, top, top, new Vector2(0f, -40f), new Vector2(720f, 0f));
            var list = card.gameObject.AddComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset(36, 36, 28, 30);
            list.spacing = 8f;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var title = UIFactory.Text("Title", popup.box, Loc.Get("trade.popup.title"), 32f, UIStyle.BarkInk, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            popup.body = UIFactory.Text("Body", popup.box, "", 24f, UIStyle.BarkInk, TextAlignmentOptions.Center);
            popup.body.textWrappingMode = TextWrappingModes.Normal;
            card.gameObject.SetActive(false);
            GameEvents.OnTradeAsked += popup.Show;
            return popup;
        }

        private void OnDestroy() => GameEvents.OnTradeAsked -= Show;

        private void Show(string who)
        {
            body.text = Loc.Format("msg.trade.asked", who);
            shownAt = Time.unscaledTime;
            box.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!box.gameObject.activeSelf) return;
            float age = Time.unscaledTime - shownAt;
            // jumps: from small, a little past its size, and back
            float t = Mathf.Clamp01(age / PopSeconds);
            box.localScale = Vector3.one * (Mathf.Lerp(0.6f, 1f, t) + Mathf.Sin(t * Mathf.PI) * 0.12f);
            if (age > StaySeconds || CoopTrade.Friend != null || !CoopNet.Online) box.gameObject.SetActive(false);
        }
    }
}

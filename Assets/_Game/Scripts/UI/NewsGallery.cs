using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// The pictures of a news screen: they turn by themselves, with arrows, captions and dots; the arrow keys turn them
    /// too, and Esc closes the screen. Works with no pictures at all, for Esc alone.
    /// </summary>
    public class NewsGallery : MonoBehaviour
    {
        private const float Seconds = 5f;

        private IReadOnlyList<(Texture2D picture, string caption)> pictures;
        private Action close;
        private RawImage screen;
        private Image band;
        private TextMeshProUGUI caption, dots;
        private int shown;
        private float waited;

        public static void Create(RectTransform frame, IReadOnlyList<(Texture2D picture, string caption)> pictures, Action close)
        {
            var gallery = frame.gameObject.AddComponent<NewsGallery>();
            gallery.pictures = pictures;
            gallery.close = close;
            if (pictures.Count > 0) gallery.Build(frame);
        }

        private void Build(RectTransform frame)
        {
            screen = UIFactory.Rect("Picture", frame).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(40f, 20f), new Vector2(1056f, 594f)).gameObject.AddComponent<RawImage>();
            band = UIFactory.Image("CaptionBand", screen.transform, new Color(0f, 0f, 0f, 0.6f));
            band.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 46f));
            caption = UIFactory.Text("Caption", band.transform, "", 22f, UIFactory.Ink);
            caption.rectTransform.Stretch();
            if (pictures.Count > 1)
            {
                dots = UIFactory.Text("Dots", frame, "", 26f, UIFactory.InkDim);
                dots.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f), new Vector2(568f, 162f), new Vector2(700f, 30f));
                Arrow("Back", "<", -1, 0f, 10f);
                Arrow("Forward", ">", 1, 1f, -10f);
            }
            Turn(0);
        }

        private void Arrow(string name, string label, int step, float side, float x) =>
            UIFactory.Button(name, screen.transform, label, () => Turn(step), 56f, 90f, 30f).GetComponent<RectTransform>()
                .Anchor(new Vector2(side, 0.5f), new Vector2(side, 0.5f), new Vector2(side, 0.5f), new Vector2(x, 0f), new Vector2(56f, 90f));

        private void Turn(int step)
        {
            waited = 0f;
            shown = (shown + step + pictures.Count) % pictures.Count;
            screen.texture = pictures[shown].picture;
            caption.text = pictures[shown].caption;
            band.gameObject.SetActive(!string.IsNullOrEmpty(pictures[shown].caption));
            if (!dots) return;
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < pictures.Count; i++) text.Append(i == shown ? "<color=#FF9A47>•</color>  " : "•  ");
            dots.text = text.ToString().TrimEnd();
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame) { close?.Invoke(); return; }
            if (!screen || pictures.Count < 2) return;
            if (keys != null && keys.leftArrowKey.wasPressedThisFrame) Turn(-1);
            else if (keys != null && keys.rightArrowKey.wasPressedThisFrame) Turn(1);
            else if ((waited += Time.unscaledDeltaTime) > Seconds) Turn(1);
        }
    }
}

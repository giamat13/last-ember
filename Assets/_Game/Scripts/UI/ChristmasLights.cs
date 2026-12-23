using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>A string of small lights hanging along the top of a panel at Christmas, each one twinkling on its own.</summary>
    public class ChristmasLights : MonoBehaviour
    {
        private static readonly Color[] Colours =
        {
            new Color(0.95f, 0.22f, 0.18f), new Color(1f, 0.8f, 0.3f), new Color(0.3f, 0.85f, 0.4f), new Color(0.4f, 0.65f, 1f),
        };
        private const float Spacing = 46f, BulbSize = 13f, Sag = 14f, TwinkleSpeed = 1.6f;

        private bool eve; // Christmas Eve: brighter, livelier
        private readonly List<(Image bulb, Image glow, float phase, Color colour)> bulbs = new List<(Image, Image, float, Color)>();

        public static void Add(RectTransform panel)
        {
            var go = UIFactory.Rect("ChristmasLights", panel);
            go.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(-36f, 30f));
            go.gameObject.AddComponent<ChristmasLights>().Build(panel.rect.width > 0f ? panel.rect.width : panel.sizeDelta.x);
        }

        private void Build(float width)
        {
            eve = UIFactory.FestiveEve; // not a field initializer: it reads PlayerPrefs, which Unity forbids there
            var rt = (RectTransform)transform;
            int n = Mathf.Max(3, Mathf.FloorToInt((width - 36f) / Spacing));
            float span = width - 36f;
            // the wire: short segments following the sag between hooks
            Vector2 Point(float t) => new Vector2(-span * 0.5f + span * t, -Mathf.Sin(Mathf.Repeat(t * 4f, 1f) * Mathf.PI) * Sag);
            const int wireSteps = 96;
            for (int i = 0; i < wireSteps; i++)
            {
                Vector2 a = Point(i / (float)wireSteps), b = Point((i + 1) / (float)wireSteps);
                var w = UIFactory.Image("Wire", rt, new Color(0.12f, 0.2f, 0.12f, 0.9f), UIFactory.White);
                w.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), (a + b) * 0.5f, new Vector2((b - a).magnitude + 1f, 2f));
                w.raycastTarget = false;
                w.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < n; i++)
            {
                var c = Colours[i % Colours.Length];
                Vector2 p = Point((i + 0.5f) / n) + Vector2.down * (BulbSize * 0.6f);
                var glow = UIFactory.Image("Glow", rt, c, UIFactory.Glow);
                glow.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), p, Vector2.one * BulbSize * 3.2f);
                var bulb = UIFactory.Image("Bulb", rt, c, UIFactory.Circle);
                bulb.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), p, new Vector2(BulbSize * 0.8f, BulbSize));
                bulb.raycastTarget = glow.raycastTarget = false;
                bulbs.Add((bulb, glow, Random.value * Mathf.PI * 2f, c));
            }
        }

        private void Update()
        {
            float t = Time.unscaledTime * TwinkleSpeed * (eve ? 1.6f : 1f);
            foreach (var (bulb, glow, phase, colour) in bulbs)
            {
                if (bulb == null || glow == null) continue; // the panel was rebuilt: these were destroyed
                float k = 0.55f + 0.45f * Mathf.Sin(t + phase) * Mathf.Sin(t * 0.37f + phase * 2f);
                bulb.color = Color.Lerp(colour * 0.45f, Color.Lerp(colour, Color.white, 0.25f), k).WithAlpha(1f);
                glow.color = colour.WithAlpha((0.12f + 0.3f * k) * (eve ? 1.6f : 1f));
            }
        }
    }

    internal static class ColourExtensions
    {
        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}

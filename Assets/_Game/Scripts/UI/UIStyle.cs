using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// The camp look of the menus (docs/mockups/menus.html): pegged-out skins, birch-bark choices, a coal that glows on
    /// the chosen line. Positions and sizes are the mockup's own, on its 1600x900 page; K turns them into canvas units.
    /// </summary>
    public static class UIStyle
    {
        public const float K = 1.2f;
        public static readonly Color Ink = Hex(0xefe4d0), Dim = Hex(0xb3a48c), Moss = Hex(0x9dbb6a), Blood = Hex(0xd0614a),
            Bark = Hex(0xe6d8bb), BarkInk = Hex(0x2c2016), Tan = Hex(0xa98257), Chosen = Hex(0xf3b877);

        private static Color Hex(int rgb, float a = 1f) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);
        private static readonly Color Night = Hex(0x0c0907);

        // ---------- layout ----------

        /// <summary>The 16:9 page in the middle of the screen; it shrinks to fit narrower screens.</summary>
        public static RectTransform Stage(Transform parent)
        {
            var rt = UIFactory.Rect("Stage", parent);
            rt.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f * K, 900f * K));
            rt.gameObject.AddComponent<UIStage>();
            return rt;
        }

        /// <summary>Places a rect by its top left corner, in mockup units.</summary>
        public static T At<T>(this T c, float x, float y, float w, float h) where T : Component
        {
            ((RectTransform)c.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x * K, -y * K), new Vector2(w * K, h * K));
            return c;
        }

        /// <summary>A size in mockup units; layout groups use it too.</summary>
        public static T Size<T>(this T c, float w, float h) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.sizeDelta = new Vector2(w * K, h * K);
            var le = rt.GetComponent<LayoutElement>();
            if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w * K; le.preferredHeight = h * K; le.minHeight = h * K;
            return c;
        }

        public static RectTransform Box(string name, Transform parent, float x, float y, float w, float h) => UIFactory.Rect(name, parent).At(x, y, w, h);

        /// <summary>A column of things from the top down.</summary>
        public static RectTransform Stack(RectTransform rt, float spacing, TextAnchor align = TextAnchor.UpperLeft)
        {
            UIFactory.VerticalList(rt, spacing * K, align);
            return rt;
        }

        /// <summary>A row inside a column.</summary>
        public static RectTransform Row(Transform parent, float w, float h, float spacing = 12f, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rt = UIFactory.Rect("Row", parent).Size(w, h);
            UIFactory.HorizontalList(rt, spacing * K, align);
            return rt;
        }

        /// <summary>A list that scrolls; returns the column the rows go into.</summary>
        public static RectTransform Scroll(Transform parent, float x, float y, float w, float h, float spacing)
        {
            var view = UIFactory.Image("Viewport", parent, Color.clear);
            view.At(x, y, w, h);
            view.raycastTarget = true;
            view.gameObject.AddComponent<RectMask2D>();
            var content = UIFactory.Rect("List", view.transform);
            content.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            Stack(content, spacing);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;
            return content;
        }

        // ---------- words ----------

        public static TextMeshProUGUI Words(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft) =>
            UIFactory.Text("Text", parent, text, size * K, color, align);

        public static TextMeshProUGUI Heading(Transform parent, string text, float size = 26f, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var t = Words(parent, text, size, Hex(0xfbeed7), align);
            t.fontStyle = FontStyles.SmallCaps;
            return t;
        }

        /// <summary>The name of the screen at the top left.</summary>
        public static void Head(Transform stage, string title, string sub = null)
        {
            var t = Heading(stage, title, 44f).At(64f, 40f, 1200f, 58f);
            t.characterSpacing = 2f;
            if (sub != null) Words(stage, sub, 19f, Dim).At(64f, 100f, 1100f, 30f);
        }

        // ---------- the dark behind a screen ----------

        private static Sprite leftShade, fullShade;

        public static void ShadeLeft(RectTransform screen) => Shade(screen, leftShade ??= Gradient(true, (0f, .96f), (.38f, .85f), (.7f, .2f), (1f, 0f)));
        public static void ShadeFull(RectTransform screen) => Shade(screen, fullShade ??= Gradient(false, (0f, .98f), (.6f, .93f), (1f, .78f)));

        private static void Shade(RectTransform screen, Sprite s)
        {
            var img = UIFactory.Image("Shade", screen, Color.white, s);
            img.rectTransform.Stretch();
            img.raycastTarget = true;
        }

        // stops: (place 0..1 from the left or the bottom, how dark)
        private static Sprite Gradient(bool across, params (float at, float a)[] stops)
        {
            const int n = 256;
            var px = new Color[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), a = stops[stops.Length - 1].a;
                for (int s = 1; s < stops.Length; s++)
                    if (t <= stops[s].at) { a = Mathf.Lerp(stops[s - 1].a, stops[s].a, Mathf.InverseLerp(stops[s - 1].at, stops[s].at, t)); break; }
                px[i] = new Color(Night.r, Night.g, Night.b, a);
            }
            return ToSprite(px, across ? n : 1, across ? 1 : n);
        }

        private static Sprite ToSprite(Color[] px, int w, int h, int border = 0)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // ---------- buttons ----------

        private static Sprite barkSprite, plainSprite, goSprite;

        /// <summary>A strip of birch bark with a ragged edge.</summary>
        private static Sprite BarkSprite => barkSprite != null ? barkSprite : barkSprite = Shape(256, 64, new[]
            { new Vector2(0f, .08f), new Vector2(.03f, 0f), new Vector2(.97f, .04f), new Vector2(1f, .9f), new Vector2(.96f, 1f), new Vector2(.02f, .95f) });

        private static Sprite Shape(int w, int h, Vector2[] unit)
        {
            var poly = new List<Vector2>();
            foreach (var p in unit) poly.Add(new Vector2(p.x * w, p.y * h));
            var px = new Color[w * h];
            Fill(px, w, h, poly, Color.white);
            return ToSprite(px, w, h);
        }

        private static Sprite PlainSprite => plainSprite != null ? plainSprite : plainSprite = Rounded(48, 12f, 0f, Color.clear);

        private static Sprite GoSprite => goSprite != null ? goSprite : goSprite = Rounded(96, 40f, 4f, UIFactory.Ember);

        private static Sprite Rounded(int n, float rad, float ring, Color ringColor)
        {
            var px = new Color[n * n];
            float margin = ring > 0f ? 6f : 0f; // room for the glow around the ring
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, rad + margin, n - rad - margin), cy = Mathf.Clamp(y + 0.5f, rad + margin, n - rad - margin);
                float d = rad - Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                var c = Color.white;
                if (ring > 0f)
                {
                    c = Color.Lerp(Hex(0x4a230f), Hex(0x8a421a), Mathf.Clamp01(d / 36f));
                    c = Color.Lerp(c, ringColor, Mathf.Clamp01(ring - d + 0.5f));
                    if (d < 0f) { c = ringColor; c.a = 0.45f * Mathf.Clamp01(1f + d / margin); }
                    else c.a = 1f;
                }
                else c.a = Mathf.Clamp01(d + 0.5f);
                px[y * n + x] = c;
            }
            return ToSprite(px, n, n, n / 2 - 2);
        }

        private static Button Make(Transform parent, string name, Sprite sprite, Color color, Color normal, Color hot, Action onClick)
        {
            var img = UIFactory.Image(name, parent, color, sprite);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            c.normalColor = normal;
            c.highlightedColor = c.selectedColor = hot;
            c.pressedColor = hot * new Color(0.85f, 0.85f, 0.85f, 1f);
            c.disabledColor = normal * new Color(0.6f, 0.6f, 0.6f, 0.5f);
            c.fadeDuration = 0.08f;
            b.colors = c;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        private static TextMeshProUGUI Label(Button b, string text, float size, Color color, bool smallCaps)
        {
            var t = Words(b.transform, text, size, color, TextAlignmentOptions.Center);
            t.name = "Label";
            if (smallCaps) t.fontStyle = FontStyles.SmallCaps;
            t.rectTransform.Stretch(4f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMax = size * K;
            t.fontSizeMin = 12f;
            return t;
        }

        /// <summary>A small dark button.</summary>
        public static Button Plain(Transform parent, string name, string label, Action onClick, float w, float h = 44f, float size = 18f)
        {
            var b = Make(parent, name, PlainSprite, new Color(1f, 1f, 1f, 0.2f), new Color(1f, 1f, 1f, 0.45f), Color.white, onClick);
            Label(b, label, size, Ink, false);
            return b.Size(w, h);
        }

        /// <summary>A choice written on birch bark.</summary>
        public static Button BarkButton(Transform parent, string name, string label, Action onClick, float w, float h = 52f, bool chosen = false, string small = null)
        {
            var b = Make(parent, name, BarkSprite, chosen ? Chosen : Bark, new Color(0.93f, 0.93f, 0.93f, 1f), Color.white, onClick);
            var t = Label(b, label, 21f, BarkInk, true);
            if (small != null) { t.enableAutoSizing = false; t.textWrappingMode = TextWrappingModes.Normal; t.text = $"{label}\n<size=70%><color=#6d5234>{small}</color></size>"; }
            return b.Size(w, h);
        }

        /// <summary>
        /// One of a few, side by side; the chosen one is lit. Returns what repaints it, for when the value changes elsewhere.
        /// </summary>
        public static Action Choice(Transform row, string name, string[] labels, Func<int> get, Action<int> set, float w, float h = 44f)
        {
            var buttons = new Button[labels.Length];
            void Paint()
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    bool chosen = get() == i;
                    buttons[i].targetGraphic.color = chosen ? Chosen : new Color(1f, 1f, 1f, 0.2f);
                    var tint = buttons[i].colors;
                    tint.normalColor = chosen ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                    buttons[i].colors = tint;
                    buttons[i].GetComponentInChildren<TextMeshProUGUI>().color = chosen ? BarkInk : Ink;
                }
            }
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                buttons[i] = Plain(row, name + i, labels[i], () => { set(index); Paint(); }, w, h);
            }
            Paint();
            return Paint;
        }

        /// <summary>The one thing to do here: an ember in a ring.</summary>
        public static Button Go(Transform parent, string name, string label, Action onClick, float w, float h = 68f)
        {
            var b = Make(parent, name, GoSprite, Color.white, new Color(0.88f, 0.86f, 0.84f, 1f), Color.white, onClick);
            Label(b, label, 28f, Ink, true);
            return b.Size(w, h);
        }

        /// <summary>A line of a menu: dim, and its coal lights up when chosen.</summary>
        public static Button MenuLine(Transform parent, string name, string label, Action onClick, float w = 520f, float h = 50f, float size = 34f)
        {
            var img = UIFactory.Image(name, parent, Color.clear);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var glow = UIFactory.Image("Glow", img.transform, UIFactory.Ember, UIFactory.Glow);
            glow.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(11f * K, 0f), new Vector2(46f, 46f));
            var coal = UIFactory.Image("Coal", img.transform, Color.white, UIFactory.Circle);
            coal.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(11f * K, 0f), new Vector2(14f * K, 12f * K));
            var t = Words(img.transform, label, size, Dim, TextAlignmentOptions.MidlineLeft);
            t.name = "Label";
            t.fontStyle = FontStyles.SmallCaps;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.Stretch();
            t.rectTransform.offsetMin = new Vector2(40f * K, 0f);
            img.gameObject.AddComponent<UICoal>().Init(t, coal, glow);
            return b.Size(w, h);
        }

        public static TMP_InputField Input(Transform parent, string name, string placeholder, float w, float h = 52f)
        {
            var f = UIFactory.InputField(name, parent, placeholder, w * K, h * K, 24f * K);
            var bg = f.GetComponent<Image>();
            bg.sprite = UIFactory.White;
            bg.color = new Color(0f, 0f, 0f, 0.45f);
            var line = UIFactory.Image("Underline", f.transform, Tan);
            line.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), Vector2.zero, Vector2.zero, new Vector2(0f, 4f));
            return f;
        }

        public static RawImage Picture(Transform parent, Texture texture, float w, float h)
        {
            var frame = UIFactory.Image("Picture", parent, new Color(0f, 0f, 0f, 0.5f)).Size(w, h);
            var raw = UIFactory.Rect("Raw", frame.transform).Stretch().gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.texture = texture;
            raw.enabled = texture != null;
            if (texture != null)
            {
                // fill the frame, cutting what sticks out
                float want = w / h, have = (float)texture.width / texture.height;
                raw.uvRect = have > want ? new Rect((1f - want / have) / 2f, 0f, want / have, 1f) : new Rect(0f, (1f - have / want) / 2f, 1f, have / want);
            }
            return raw;
        }

        // ---------- the skin ----------

        private static readonly Dictionary<(int, int, bool), Sprite> skins = new Dictionary<(int, int, bool), Sprite>();

        /// <summary>A skin pegged out, where things you handle are laid. Returns the column inside its stitches.</summary>
        public static RectTransform Hide(Transform parent, float x, float y, float w, float h, float spacing = 10f)
        {
            var key = (Mathf.RoundToInt(w * K), Mathf.RoundToInt(h * K), UIFactory.Festive);
            if (!skins.TryGetValue(key, out var sprite) || sprite == null) skins[key] = sprite = Skin(key.Item1, key.Item2);
            var skin = UIFactory.Image("Hide", parent, Color.white, sprite);
            skin.At(x, y, w, h);
            var inner = Box("In", skin.transform, w * 0.11f, h * 0.15f, w * 0.78f, h * 0.74f);
            return Stack(inner, spacing);
        }

        // The outlines of the mockup's skin, on its own 610x360 page: a start, then pairs of (pull, end) curves.
        private static readonly float[] Edge = { 38,40, 96,6,160,28, 300,4,446,24, 540,0,588,44, 566,100,592,170, 604,240,570,278, 594,330,548,348,
            486,322,420,342, 300,356,180,338, 96,362,44,336, 52,292,24,256, 4,180,30,124, 6,80,38,40 };
        private static readonly float[] Stitch = { 58,58, 180,36,305,42, 440,34,556,54, 546,160,562,240, 546,312,522,322, 340,334,88,318, 40,220,52,160, 50,100,58,58 };

        private static List<Vector2> Curve(float[] p, int w, int h)
        {
            Vector2 At2(int i) => new Vector2(p[i] / 610f * w, (1f - p[i + 1] / 360f) * h);
            var list = new List<Vector2> { At2(0) };
            for (int i = 2; i + 3 < p.Length; i += 4)
            {
                Vector2 from = list[list.Count - 1], pull = At2(i), to = At2(i + 2);
                for (int s = 1; s <= 16; s++)
                {
                    float t = s / 16f, u = 1f - t;
                    list.Add(u * u * from + 2f * u * t * pull + t * t * to);
                }
            }
            return list;
        }

        private static Sprite Skin(int w, int h)
        {
            var px = new Color[w * h];
            var edge = Curve(Edge, w, h);
            var stitch = Curve(Stitch, w, h);
            bool festive = UIFactory.Festive;
            Fill(px, w, h, edge, festive ? Hex(0x17382a) : Hex(0x6b4a2d));
            Fill(px, w, h, stitch, festive ? Hex(0x122c21) : Hex(0x5b3f27));
            Line(px, w, h, edge, festive ? Hex(0x0a1a12) : Hex(0x2f2013), 3.5f, 0f);
            Line(px, w, h, stitch, festive ? Hex(0xf2c761) : Hex(0xc9a877), 1.5f, 13f);
            // the grain of the leather
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].a <= 0f) continue;
                float g = (Mathf.PerlinNoise(i % w * 0.045f, i / w * 0.045f) - 0.5f) * 0.09f;
                px[i] = new Color(px[i].r + g, px[i].g + g * 0.8f, px[i].b + g * 0.6f, px[i].a);
            }
            return ToSprite(px, w, h);
        }

        // Scanline fill with soft left and right edges.
        private static void Fill(Color[] px, int w, int h, List<Vector2> poly, Color color)
        {
            var cuts = new List<float>();
            for (int y = 0; y < h; y++)
            {
                float line = y + 0.5f;
                cuts.Clear();
                for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                    if (poly[i].y > line != poly[j].y > line)
                        cuts.Add(poly[i].x + (line - poly[i].y) / (poly[j].y - poly[i].y) * (poly[j].x - poly[i].x));
                cuts.Sort();
                for (int c = 0; c + 1 < cuts.Count; c += 2)
                    for (int x = Mathf.Max(0, (int)cuts[c]); x < w && x < cuts[c + 1]; x++)
                    {
                        float cover = Mathf.Clamp01(Mathf.Min(x + 1f, cuts[c + 1]) - Mathf.Max(x, cuts[c]));
                        var over = color; over.a = color.a * cover;
                        Blend(ref px[y * w + x], over);
                    }
            }
        }

        // dash = 0: a whole line; else stitches of that length with equal gaps.
        private static void Line(Color[] px, int w, int h, List<Vector2> path, Color color, float radius, float dash)
        {
            var seen = new HashSet<int>();
            float gone = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                float length = Vector2.Distance(path[i - 1], path[i]);
                for (float s = 0f; s < length; s += 0.7f, gone += 0.7f)
                {
                    if (dash > 0f && gone % (dash * 2f) > dash) continue;
                    var p = Vector2.Lerp(path[i - 1], path[i], s / length);
                    for (int y = Mathf.Max(0, (int)(p.y - radius)); y < h && y <= p.y + radius; y++)
                    for (int x = Mathf.Max(0, (int)(p.x - radius)); x < w && x <= p.x + radius; x++)
                        if ((new Vector2(x + 0.5f, y + 0.5f) - p).sqrMagnitude <= radius * radius && seen.Add(y * w + x))
                            Blend(ref px[y * w + x], color);
                }
            }
        }

        private static void Blend(ref Color under, Color over)
        {
            float a = over.a + under.a * (1f - over.a);
            if (a <= 0f) return;
            var c = (over * over.a + under * under.a * (1f - over.a)) / a;
            c.a = a;
            under = c;
        }
    }
}

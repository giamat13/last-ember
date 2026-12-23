using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>Builds the uGUI + TextMeshPro interface from code: framed panels, raised buttons, rounded slots.</summary>
    public static class UIFactory
    {
        public static readonly Color Ink = new Color(0.93f, 0.89f, 0.82f, 1f);
        public static readonly Color InkDim = new Color(0.93f, 0.89f, 0.82f, 0.55f);
        /// <summary>Christmas in the real world (Christmas.Now, read once at start): festive menus.</summary>
        public static bool Festive => festive ??= LastEmber.Core.Christmas.Now; // lazy: PlayerPrefs is not allowed in a static initializer
        private static bool? festive, festiveEve;
        /// <summary>Christmas Eve and Day: the strongest look (heavy snow, brighter lights).</summary>
        public static bool FestiveEve => festiveEve ??= LastEmber.Core.Christmas.EveNow;

        /// <summary>Read the date again and redraw the frames (after the christmas debug command; menus built later use it).</summary>
        public static void ResetTheme()
        {
            festive = festiveEve = null;
            panelSprite = buttonSprite = null;
        }
        // Christmas: ember gives way to warm gold, panels turn pine green with a red glow
        public static Color Ember => Festive ? new Color(1f, 0.78f, 0.32f, 1f) : new Color(1f, 0.55f, 0.2f, 1f);
        public static readonly Color PanelBg = new Color(0.05f, 0.045f, 0.04f, 0.86f);
        public static readonly Color SlotBg = new Color(1f, 1f, 1f, 0.07f);
        public static readonly Color Bad = new Color(0.85f, 0.3f, 0.25f, 1f);

        private static Sprite whiteSprite;
        private static Sprite vignetteSprite;
        private static Sprite circleSprite;
        private static Sprite slotSprite;

        /// <summary>Rounded slot: dark see-through inside, a thin light rim and a soft inner shadow. 9-sliced.</summary>
        public static Sprite SlotFrame
        {
            get
            {
                if (slotSprite != null) return slotSprite;
                const int n = 48; const float rad = 10f, rim = 2f;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, rad, n - rad), cy = Mathf.Clamp(y + 0.5f, rad, n - rad);
                    float d = rad - Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy)); // depth inside
                    float inside = Mathf.Clamp01(d + 0.5f);
                    float edge = Mathf.Clamp01(rim + 0.5f - d) * inside;
                    float shade = Mathf.Lerp(0.38f, 0.62f, Mathf.Clamp01(d / 9f));
                    var c = Color.Lerp(new Color(0.05f, 0.045f, 0.04f, shade), new Color(0.92f, 0.88f, 0.8f, 0.85f), edge);
                    c.a *= inside;
                    px[y * n + x] = c;
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                slotSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
                return slotSprite;
            }
        }

        private static Sprite panelSprite, buttonSprite, dividerSprite;

        /// <summary>Big rounded panel: warm charcoal, lighter at the top, a thin light rim and a faint ember glow inside it. 9-sliced.</summary>
        public static Sprite PanelFrame => panelSprite != null ? panelSprite : panelSprite = Festive
            ? RoundedFrame(96, 18f, 2.4f, new Color(0.03f, 0.08f, 0.05f, 0.95f), new Color(0.07f, 0.16f, 0.1f, 0.95f),
                new Color(0.95f, 0.78f, 0.38f, 0.85f), new Color(0.9f, 0.12f, 0.1f, 0.2f), 34)
            : RoundedFrame(96, 18f, 2f,
            new Color(0.06f, 0.05f, 0.04f, 0.95f), new Color(0.12f, 0.1f, 0.08f, 0.95f),
            new Color(0.86f, 0.74f, 0.58f, 0.6f), new Color(1f, 0.5f, 0.18f, 0.12f), 34);

        /// <summary>Button face: a rounded, slightly raised stone-grey plate. Tinted by the button states. 9-sliced.</summary>
        public static Sprite ButtonFrame => buttonSprite != null ? buttonSprite : buttonSprite = Festive
            ? RoundedFrame(48, 10f, 1.8f, new Color(0.3f, 0.05f, 0.05f, 0.95f), new Color(0.5f, 0.1f, 0.09f, 0.95f),
                new Color(1f, 0.82f, 0.45f, 0.8f), new Color(1f, 0.9f, 0.6f, 0.06f), 16)
            : RoundedFrame(48, 10f, 1.6f,
            new Color(0.2f, 0.17f, 0.14f, 0.95f), new Color(0.34f, 0.3f, 0.25f, 0.95f),
            new Color(0.95f, 0.85f, 0.7f, 0.65f), new Color(1f, 1f, 1f, 0.05f), 16);

        /// <summary>Thin line that fades out at both ends (under titles).</summary>
        public static Sprite Divider
        {
            get
            {
                if (dividerSprite != null) return dividerSprite;
                const int w = 128, h = 4;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = Mathf.Pow(Mathf.Sin(Mathf.PI * (x + 0.5f) / w), 1.6f) * (y == 0 || y == h - 1 ? 0.35f : 1f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                dividerSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
                return dividerSprite;
            }
        }

        private static Sprite RoundedFrame(int n, float rad, float rim, Color bottom, Color top, Color rimColor, Color glow, int border)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, rad, n - rad), cy = Mathf.Clamp(y + 0.5f, rad, n - rad);
                float d = rad - Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float inside = Mathf.Clamp01(d + 0.5f);
                float edge = Mathf.Clamp01(rim + 0.5f - d) * inside;
                var c = Color.Lerp(bottom, top, (y + 0.5f) / n);
                float g = Mathf.Exp(-Mathf.Max(0f, d - rim) / 5f) * glow.a;
                c.r += glow.r * g; c.g += glow.g * g; c.b += glow.b * g;
                c = Color.Lerp(c, new Color(rimColor.r, rimColor.g, rimColor.b, Mathf.Max(c.a, rimColor.a)), edge * rimColor.a);
                c.a *= inside;
                px[y * n + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        /// <summary>A centred framed panel with an optional small-caps title and a fading ember line under it. Content starts at y = -96.</summary>
        public static RectTransform Panel(string name, Transform parent, Vector2 size, string title)
        {
            var pr = Image(name, parent, Color.white, PanelFrame).rectTransform;
            pr.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            if (title != null) Title(pr, title, size.x * 0.6f);
            if (Festive) ChristmasLights.Add(pr);
            return pr;
        }

        /// <summary>Small-caps heading at the top of a panel with a fading ember line under it.</summary>
        public static TextMeshProUGUI Title(RectTransform panel, string text, float lineWidth)
        {
            var t = Text("Title", panel, text, 36f, Ink, TextAlignmentOptions.Top);
            t.fontStyle = FontStyles.SmallCaps;
            t.characterSpacing = 6f;
            t.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(0f, 48f));
            var line = Image("Divider", panel, Festive ? new Color(0.95f, 0.25f, 0.2f, 0.85f) : new Color(1f, 0.6f, 0.28f, 0.8f), Divider);
            line.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(lineWidth, 3f));
            return t;
        }

        public static Sprite White
        {
            get
            {
                if (whiteSprite == null)
                {
                    var t = Texture2D.whiteTexture;
                    whiteSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
                }
                return whiteSprite;
            }
        }

        /// <summary>Radial gradient: transparent centre, opaque edge (for damage / cold).</summary>
        public static Sprite Vignette
        {
            get
            {
                if (vignetteSprite != null) return vignetteSprite;
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                vignetteSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
                return vignetteSprite;
            }
        }

        private static Sprite ringSprite, discSprite, sideShadeSprite;
        private static Sprite glowSprite;

        /// <summary>Soft round glow: opaque centre fading to nothing (Christmas lights).</summary>
        public static Sprite Glow => glowSprite != null ? glowSprite : glowSprite = RadialSprite(64, (r, n) =>
        {
            float a = Mathf.Clamp01(1f - r / (n * 0.5f)); // r is in pixels from the centre
            return new Color(1f, 1f, 1f, a * a);
        });

        /// <summary>A thin smooth ring (for radial gauges: Image.Type.Filled, Radial360).</summary>
        public static Sprite Ring => ringSprite != null ? ringSprite : ringSprite = RadialSprite(128, (r, n) =>
        {
            float outer = n / 2f - 1f, inner = outer - n * 0.085f;
            float a = Mathf.Clamp01(outer - r) * Mathf.Clamp01(r - inner);
            return new Color(1f, 1f, 1f, a);
        });

        /// <summary>Dark round backing for a gauge: deeper at the edge, a faint warm rim.</summary>
        public static Sprite Disc => discSprite != null ? discSprite : discSprite = RadialSprite(128, (r, n) =>
        {
            float R = n / 2f - 1f, t = r / R;
            float a = Mathf.Clamp01(R - r) * Mathf.Lerp(0.55f, 0.75f, t * t);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(r - (R - 2f)) / 1.5f) * 0.35f;
            var c = Color.Lerp(new Color(0.09f, 0.075f, 0.06f), new Color(0.9f, 0.78f, 0.6f), rim);
            return new Color(c.r, c.g, c.b, Mathf.Max(a, rim));
        });

        /// <summary>Black from the left edge fading out to the right: menus sit on it, the world stays visible.</summary>
        public static Sprite SideShade
        {
            get
            {
                if (sideShadeSprite != null) return sideShadeSprite;
                const int w = 256, h = 4;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[w * h];
                for (int x = 0; x < w; x++)
                {
                    float t = x / (w - 1f);
                    byte a = (byte)(255 * 0.9f * (1f - Mathf.SmoothStep(0f, 1f, t)));
                    for (int y = 0; y < h; y++) px[y * w + x] = new Color32(6, 5, 4, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return sideShadeSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            }
        }

        private static Sprite RadialSprite(int n, System.Func<float, int, Color> f)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                px[y * n + x] = f(Mathf.Sqrt(dx * dx + dy * dy), n);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        public static Sprite Circle
        {
            get
            {
                if (circleSprite != null) return circleSprite;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                    float a = Mathf.Clamp01(n / 2f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
                return circleSprite;
            }
        }

        public static Canvas CreateCanvas(string name, int sortOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            // A long phone screen would be lower than the tallest panels.
            if (Core.Loc.UsingTouch) scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            UnityEngine.Object.DontDestroyOnLoad(es);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Anchor(this RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Image(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : White;
            if (img.sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Action onClick, float width = 320f, float height = 56f, float fontSize = 28f)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(width, height);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = ButtonFrame;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = Color.white;
            var btn = rt.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = new Color(0.78f, 0.75f, 0.72f, 1f);
            colors.highlightedColor = Festive ? new Color(1f, 0.9f, 0.6f, 1f) : new Color(1f, 0.72f, 0.45f, 1f);   // warms toward ember (gold at Christmas) on hover
            colors.pressedColor = Festive ? new Color(1f, 0.8f, 0.4f, 1f) : new Color(1f, 0.55f, 0.25f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.5f, 0.48f, 0.46f, 0.45f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var label01 = Text("Label", rt, label, fontSize, Ink);
            label01.fontStyle = FontStyles.SmallCaps;
            label01.characterSpacing = 3f;
            label01.rectTransform.Stretch(6f);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = height;
            return btn;
        }

        public static void SetLabel(this Button b, string text)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            if (t != null) t.text = text;
        }

        public static Slider Slider(string name, Transform parent, float min, float max, float value, Action<float> onChange, float width = 360f)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(width, 28f);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = 28f;

            var bg = Image("Background", rt, new Color(1f, 1f, 1f, 0.1f));
            bg.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 6f));
            var fillArea = Rect("Fill Area", rt);
            fillArea.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 6f));
            var fill = Image("Fill", fillArea, Ember);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Rect("Handle Area", rt);
            handleArea.Stretch();
            handleArea.offsetMin = new Vector2(8f, 0f); handleArea.offsetMax = new Vector2(-8f, 0f);
            var handle = Image("Handle", handleArea, Ink, Circle);
            handle.rectTransform.sizeDelta = new Vector2(20f, 0f);
            handle.raycastTarget = true;

            var s = rt.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max;
            s.SetValueWithoutNotify(value);
            bg.raycastTarget = true;
            if (onChange != null) s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        /// <summary>A text box the player can type in. The placeholder shows while it is empty.</summary>
        public static TMP_InputField InputField(string name, Transform parent, string placeholder, float width, float height = 48f, float fontSize = 26f)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(width, height);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = height;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = ButtonFrame;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(0f, 0f, 0f, 0.55f);
            var field = rt.gameObject.AddComponent<TMP_InputField>();

            var area = Rect("Text Area", rt).Stretch(12f);
            area.gameObject.AddComponent<RectMask2D>();
            var typed = Text("Text", area, "", fontSize, Ink, TextAlignmentOptions.MidlineLeft);
            typed.rectTransform.Stretch();
            var hint = Text("Placeholder", area, placeholder, fontSize, InkDim, TextAlignmentOptions.MidlineLeft);
            hint.fontStyle = FontStyles.Italic;
            hint.rectTransform.Stretch();

            field.textViewport = area;
            field.textComponent = typed;
            field.placeholder = hint;
            field.characterLimit = 16;
            field.contentType = TMP_InputField.ContentType.Standard;
            return field;
        }

        public static VerticalLayoutGroup VerticalList(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = align;
            v.childControlWidth = false; v.childControlHeight = false;
            v.childForceExpandWidth = false; v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HorizontalList(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.childControlWidth = false; h.childControlHeight = false;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return h;
        }

        /// <summary>A "label ...... control" row for the settings screen.</summary>
        public static RectTransform Row(Transform parent, string label, float width = 760f, float height = 44f)
        {
            var row = Rect("Row_" + label, parent);
            row.sizeDelta = new Vector2(width, height);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = height;
            var t = Text("Label", row, label, 24f, Ink, TextAlignmentOptions.MidlineLeft);
            t.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            var slot = Rect("Control", row);
            slot.Anchor(new Vector2(0.45f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            HorizontalList(slot, 8f, TextAnchor.MiddleLeft);
            return slot;
        }
    }
}

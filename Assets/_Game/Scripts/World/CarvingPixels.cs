using System;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Turns a carved drawing (a square grid of on/off squares, row 0 at the bottom) into save text and back.</summary>
    public static class CarvingPixels
    {
        public static string Pack(bool[] pixels)
        {
            var bytes = new byte[(pixels.Length + 7) / 8];
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i]) bytes[i >> 3] |= (byte)(1 << (i & 7));
            return Convert.ToBase64String(bytes);
        }

        /// <summary>The drawing, or null when the text is broken or the wrong size.</summary>
        public static bool[] Unpack(string text, int size)
        {
            if (size <= 0 || string.IsNullOrEmpty(text)) return null;
            byte[] bytes;
            try { bytes = Convert.FromBase64String(text); }
            catch (FormatException) { return null; }
            var pixels = new bool[size * size];
            if (bytes.Length != (pixels.Length + 7) / 8) return null;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = (bytes[i >> 3] & (1 << (i & 7))) != 0;
            return pixels;
        }

        public static bool Any(bool[] pixels) => pixels != null && Array.IndexOf(pixels, true) >= 0;

        /// <summary>Marks every square within radius of the line a-b (grid units), so a fast stroke has no gaps.</summary>
        public static void Stroke(bool[] pixels, int size, Vector2 a, Vector2 b, float radius)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius)), x1 = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius)), y1 = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius));
            var ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    if ((a + ab * t - p).sqrMagnitude <= radius * radius) pixels[y * size + x] = true;
                }
        }

        /// <summary>A texture of the drawing: carved squares in wood colour, the rest in the given background.</summary>
        public static Texture2D ToTexture(bool[] pixels, int size, Color carved, Color background, Texture2D reuse = null)
        {
            var tex = reuse != null ? reuse : new Texture2D(size, size, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var colors = new Color32[pixels.Length];
            Color32 on = carved, off = background;
            for (int i = 0; i < pixels.Length; i++) colors[i] = pixels[i] ? on : off;
            tex.SetPixels32(colors);
            tex.Apply(false);
            return tex;
        }
    }
}

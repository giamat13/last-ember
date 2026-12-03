using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// How far the bark is from a tree's origin, by height and direction in the tree's own space. Baked from the
    /// model by the prototype builder (models are not readable at runtime), so carvings can lie on the real bark.
    /// </summary>
    public class BarkProfile : MonoBehaviour
    {
        public float step = 0.1f;
        public int angles = 32;
        [Tooltip("Row-major, row 0 at the ground: radius[row * angles + angle]. Angle 0 = +Z, growing toward +X.")]
        public float[] radius;

        public int Rows => radius == null || angles <= 0 ? 0 : radius.Length / angles;

        public float RadiusAt(float angle, float height)
        {
            int rows = Rows;
            float a = Mathf.Repeat(angle / (2f * Mathf.PI) * angles, angles);
            int a0 = (int)a % angles, a1 = (a0 + 1) % angles;
            float ta = a - Mathf.Floor(a);
            float h = Mathf.Clamp(height / step, 0f, rows - 1);
            int h0 = (int)h, h1 = Mathf.Min(h0 + 1, rows - 1);
            float R(int r, int c) => radius[r * angles + c];
            return Mathf.Lerp(Mathf.Lerp(R(h0, a0), R(h0, a1), ta), Mathf.Lerp(R(h1, a0), R(h1, a1), ta), h - h0);
        }

        /// <summary>
        /// The world corners of a carving grid lying on this tree's bark, centred where the point looks out from the trunk.
        /// Index = column * (rows + 1) + row; columns run to the right of someone facing the tree.
        /// </summary>
        public Vector3[] Wrap(Vector3 treeBase, float rotation, float widthScale, float heightScale, Vector3 point,
            float width, float outset, int columns, int rows)
        {
            var d = point - treeBase;
            float centre = Mathf.Atan2(d.x, d.z), y = d.y;
            float rCentre = Mathf.Max(0.02f, RadiusAt(centre - rotation, y / heightScale) * widthScale);
            float arc = width / rCentre;
            var verts = new Vector3[(columns + 1) * (rows + 1)];
            for (int i = 0; i <= columns; i++)
            {
                float a = centre - ((float)i / columns - 0.5f) * arc;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int j = 0; j <= rows; j++)
                {
                    float h = y + ((float)j / rows - 0.5f) * width;
                    float r = RadiusAt(a - rotation, h / heightScale) * widthScale + outset;
                    verts[i * (rows + 1) + j] = treeBase + dir * r + Vector3.up * h;
                }
            }
            return verts;
        }

        /// <summary>
        /// Median bark radius per (height row, direction) from bark triangles, sampled densely so sparse rings still
        /// fill every row. Points farther than maxRadius (branches) are skipped; empty cells take their neighbours'.
        /// </summary>
        public static float[] Bake(Vector3[] verts, IList<int> barkTriangles, int angles, float step, float maxHeight, float maxRadius)
        {
            int rows = Mathf.CeilToInt(maxHeight / step) + 1;
            var cells = new List<float>[rows * angles];
            void Add(Vector3 p)
            {
                float r = new Vector2(p.x, p.z).magnitude;
                if (r > maxRadius || p.y < -step * 0.5f || p.y > maxHeight + step * 0.5f) return;
                int row = Mathf.Clamp(Mathf.RoundToInt(p.y / step), 0, rows - 1);
                int col = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(p.x, p.z) / (2f * Mathf.PI) * angles, angles)) % angles;
                (cells[row * angles + col] ??= new List<float>()).Add(r);
            }
            const int n = 6;
            for (int t = 0; t + 2 < barkTriangles.Count; t += 3)
            {
                Vector3 a = verts[barkTriangles[t]], b = verts[barkTriangles[t + 1]], c = verts[barkTriangles[t + 2]];
                for (int i = 0; i <= n; i++)
                    for (int j = 0; i + j <= n; j++)
                        Add(a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n));
            }
            var radius = new float[rows * angles];
            for (int k = 0; k < radius.Length; k++)
            {
                var list = cells[k];
                if (list == null) { radius[k] = -1f; continue; }
                list.Sort();
                radius[k] = list[list.Count / 2];
            }
            // fill gaps: first around each row, then from the rows below/above
            for (int pass = 0; pass < angles + rows; pass++)
            {
                bool missing = false;
                for (int row = 0; row < rows; row++)
                    for (int col = 0; col < angles; col++)
                    {
                        int k = row * angles + col;
                        if (radius[k] >= 0f) continue;
                        float l = radius[row * angles + (col + angles - 1) % angles], rr = radius[row * angles + (col + 1) % angles];
                        float down = row > 0 ? radius[k - angles] : -1f, up = row < rows - 1 ? radius[k + angles] : -1f;
                        float sum = 0f; int cnt = 0;
                        foreach (var v in new[] { l, rr, pass > angles / 2 ? down : -1f, pass > angles / 2 ? up : -1f })
                            if (v >= 0f) { sum += v; cnt++; }
                        if (cnt > 0) radius[k] = sum / cnt; else missing = true;
                    }
                if (!missing) break;
            }
            return radius;
        }
    }
}

using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>Soft snowflakes drifting down over a menu screen at Christmas (a few dozen images, cheap on Low).</summary>
    public class UISnow : MonoBehaviour
    {
        private static int Flakes => UIFactory.FestiveEve ? 170 : 60; // Christmas Eve: a real snowfall
        private const float MinSize = 3f, MaxSize = 9f, MinFall = 25f, MaxFall = 70f, Sway = 18f;

        private RectTransform[] flakes;
        private float[] speed, phase;
        private int count;

        public static void Add(Transform parent)
        {
            var rt = UIFactory.Rect("ChristmasSnow", parent);
            rt.Stretch();
            rt.SetAsLastSibling();
            rt.gameObject.AddComponent<UISnow>();
        }

        private void Start()
        {
            transform.SetAsLastSibling(); // over every menu screen built after it
            count = Flakes;
            flakes = new RectTransform[count];
            speed = new float[count];
            phase = new float[count];
            var area = ((RectTransform)transform).rect;
            for (int i = 0; i < count; i++)
            {
                float size = Random.Range(MinSize, MaxSize);
                var img = UIFactory.Image("Flake", transform, new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.85f, size / MaxSize)), UIFactory.Circle);
                img.raycastTarget = false;
                flakes[i] = img.rectTransform;
                flakes[i].anchorMin = flakes[i].anchorMax = new Vector2(0.5f, 0.5f);
                flakes[i].sizeDelta = Vector2.one * size;
                flakes[i].anchoredPosition = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
                speed[i] = Mathf.Lerp(MinFall, MaxFall, size / MaxSize);
                phase[i] = Random.value * 10f;
            }
        }

        private void Update()
        {
            var area = ((RectTransform)transform).rect;
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            for (int i = 0; i < count; i++)
            {
                var p = flakes[i].anchoredPosition;
                p.y -= speed[i] * dt;
                p.x += Mathf.Sin(t * 0.8f + phase[i]) * Sway * dt;
                if (p.y < area.yMin - 10f) p = new Vector2(Random.Range(area.xMin, area.xMax), area.yMax + 10f);
                flakes[i].anchoredPosition = p;
            }
        }
    }
}

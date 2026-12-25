using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastEmber.Core
{
    /// <summary>Menus without a mouse: the arrow keys and the d-pad make the pointer jump from one button to the next, so
    /// every screen works as it does with a mouse. Only what can really be clicked now counts (not what a window covers).</summary>
    public static class MenuNavigation
    {
        /// <summary>The left and right keys turn pictures on this screen.</summary>
        public static bool KeepSideKeys;

        private const float SliderSteps = 20f, SidePenalty = 3f, SameList = 0.6f, Far = 1e6f;
        private static readonly List<RaycastResult> hits = new List<RaycastResult>();
        private static readonly Vector3[] corners = new Vector3[4];

        public static bool Typing => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
            && EventSystem.current.currentSelectedGameObject.TryGetComponent<TMP_InputField>(out _);

        /// <summary>Where the pointer goes from here. False: nothing that way (or a slider under it moved instead).</summary>
        public static bool Step(Vector2 pointer, Vector2 dir, out Vector2 at)
        {
            at = pointer;
            if (EventSystem.current == null) return false;
            var now = Top(pointer) is GameObject top ? top.GetComponentInParent<Selectable>() : null;
            if (now is Slider slider && dir.y == 0f)
            {
                slider.value += Mathf.Sign(dir.x) * (slider.wholeNumbers ? 1f : (slider.maxValue - slider.minValue) / SliderSteps);
                return false;
            }
            Rect from = now != null ? ScreenRect((RectTransform)now.transform) : new Rect(pointer, Vector2.zero);
            var list = now != null ? now.GetComponentInParent<ScrollRect>() : null;

            var options = new List<(float score, Selectable to)>();
            foreach (var s in Selectable.allSelectablesArray)
            {
                if (s == now || s is Scrollbar || !s.IsInteractable()) continue;
                Rect to = ScreenRect((RectTransform)s.transform);
                float score = Score(from, to, dir);
                // the pointer rests in a corner with nothing that way: any key starts at the nearest button
                if (score == float.MaxValue && now == null) score = Far + Vector2.Distance(from.center, to.center);
                if (score < float.MaxValue) options.Add((list != null && s.transform.IsChildOf(list.transform) ? score * SameList : score, s));
            }
            foreach (var (_, next) in options.OrderBy(o => o.score))
            {
                var rect = (RectTransform)next.transform;
                Vector2 centre = ScreenRect(rect).center;
                var scroll = next.GetComponentInParent<ScrollRect>();
                var window = scroll != null ? scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform : null;
                if (window != null && !ScreenRect(window).Contains(centre))
                {
                    // further along in a list: bring it into view, when the list itself is not covered
                    if (!scroll.vertical) continue;
                    if (scroll != list && (!(Top(ScreenRect(window).center) is GameObject shown) || !shown.transform.IsChildOf(scroll.transform))) continue;
                    scroll.content.position += Vector3.up * (window.TransformPoint(window.rect.center).y - rect.TransformPoint(rect.rect.center).y);
                    scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition);
                    at = ScreenRect(rect).center;
                    return true;
                }
                if (!(Top(centre) is GameObject hit) || !hit.transform.IsChildOf(next.transform)) continue;
                at = centre;
                return true;
            }
            return false;
        }

        /// <summary>How good a next stop is: near, and as straight ahead as possible. MaxValue: not in that direction.</summary>
        public static float Score(Rect from, Rect to, Vector2 dir)
        {
            Vector2 way = to.center - from.center;
            float ahead = Vector2.Dot(way, dir);
            if (ahead <= 1f) return float.MaxValue;
            bool flat = dir.y == 0f;
            float side = Mathf.Abs(flat ? way.y : way.x);
            float gap = Mathf.Max(0f, side - (flat ? from.height + to.height : from.width + to.width) * 0.5f);
            // going sideways means along the row
            if (flat && gap > 0f) return float.MaxValue;
            return ahead + gap * SidePenalty + side * 0.1f;
        }

        private static GameObject Top(Vector2 at)
        {
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static Rect ScreenRect(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas : null;
            var camera = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            rect.GetWorldCorners(corners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]), high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }
    }
}

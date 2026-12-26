using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.UI
{
    /// <summary>
    /// A patch of bark the player draws on with the mouse before it is carved into a tree.
    /// Also lays out a stone pile: each square drawn is one stone, nothing drawn is a plain pile.
    /// </summary>
    public class CarvingPanel : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private RawImage board;
        private Texture2D texture;
        private bool[] pixels;
        private int size;
        private Vector2 last;
        private Action<bool[]> done;
        private TextMeshProUGUI title, hint, count, confirmLabel;
        private Button confirm;
        private int stonesHave = -1; // -1 = carving, else laying out stones

        public static CarvingPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("CarvingPanel", parent);
            root.Stretch();
            var panel = root.gameObject.AddComponent<CarvingPanel>();
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            var black = UIFactory.Image("Black", root, new Color(0.035f, 0.025f, 0.018f, 1f));
            black.rectTransform.Stretch();
            black.raycastTarget = true;
            var page = UIStyle.Stage(root);
            title = UIStyle.Heading(page, "", 44f).At(64f, 40f, 1200f, 58f);
            hint = UIStyle.Words(page, "", 19f, UIStyle.Dim).At(64f, 100f, 1300f, 30f);
            UIStyle.Plain(page, "Cancel", Loc.Get("carving.cancel"), () => Close(false), 140f).At(1396f, 44f, 140f, 44f);

            var slab = UIFactory.Image("Bark", page, UIStyle.Bark, UIStyle.BarkSprite);
            slab.At(480f, 140f, 640f, 590f);
            board = new GameObject("Board", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            board.transform.SetParent(page, false);
            board.At(530f, 165f, 540f, 540f);

            var buttons = UIStyle.Box("Buttons", page, 500f, 745f, 600f, 70f);
            UIFactory.HorizontalList(buttons, 20f * UIStyle.K, TextAnchor.MiddleCenter);
            UIStyle.Plain(buttons, "Clear", Loc.Get("carving.clear"), Clear, 180f, 56f, 22f);
            confirm = UIStyle.Go(buttons, "Carve", Loc.Get("carving.carve"), () => Close(true), 220f);
            confirmLabel = confirm.GetComponentInChildren<TextMeshProUGUI>();

            count = UIStyle.Words(page, "", 20f, UIStyle.Ink, TextAlignmentOptions.Center).At(500f, 830f, 600f, 32f);
        }

        public bool Showing => gameObject.activeSelf;

        /// <summary>stones &gt;= 0 lays out a stone pile with that many stones in the bag; otherwise it is a carving.</summary>
        public void Open(int gridSize, Action<bool[]> onCarved, int stones = -1)
        {
            stonesHave = stones;
            bool laying = stones >= 0;
            title.text = Loc.Get(laying ? "stones.title" : "carving.title");
            hint.text = Loc.Get(laying ? "stones.hint" : "carving.hint");
            confirmLabel.text = Loc.Get(laying ? "stones.build" : "carving.carve");
            count.gameObject.SetActive(laying);
            size = gridSize;
            done = onCarved;
            pixels = new bool[size * size];
            if (texture != null && texture.width != size) { Destroy(texture); texture = null; }
            Redraw();
            gameObject.SetActive(true);
        }

        /// <summary>Carve = hand the drawing over; otherwise it is dropped.</summary>
        public void Close(bool carve)
        {
            var callback = done;
            done = null;
            gameObject.SetActive(false);
            if (carve) callback?.Invoke(pixels);
        }

        private void Clear()
        {
            Array.Clear(pixels, 0, pixels.Length);
            Redraw();
        }

        private void Redraw()
        {
            var s = PlayerContext.Local.Bag.Database.Progress;
            bool laying = stonesHave >= 0;
            texture = CarvingPixels.ToTexture(pixels, size, laying ? s.shapeStoneColor : s.carvingColor,
                laying ? s.shapeGroundColor : s.carvingBarkColor, texture);
            texture.filterMode = laying ? FilterMode.Point : FilterMode.Bilinear; // stones are separate squares
            board.texture = texture;
            if (!laying) { confirm.interactable = true; return; }
            int n = StoneCount(pixels);
            count.text = n == 0 ? Loc.Get("stones.pile") : Loc.Format("stones.count", n, stonesHave);
            confirm.interactable = n <= stonesHave;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (ToGrid(e, out last)) Paint(last);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!ToGrid(e, out var p)) return;
            Paint(p);
            last = p;
        }

        private void Paint(Vector2 to)
        {
            var s = PlayerContext.Local.Bag.Database.Progress;
            CarvingPixels.Stroke(pixels, size, last, to, stonesHave >= 0 ? s.shapeBrush : s.carvingBrush);
            Redraw();
        }

        private bool ToGrid(PointerEventData e, out Vector2 grid)
        {
            grid = default;
            var rt = board.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return false;
            var r = rt.rect;
            grid = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height) * size;
            return grid.x >= 0f && grid.y >= 0f && grid.x <= size && grid.y <= size;
        }

        public static int StoneCount(bool[] cells)
        {
            int n = 0;
            foreach (bool c in cells) if (c) n++;
            return n;
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }
    }
}

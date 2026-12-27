using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>The tribe's store (#74): your bag on one side, the store on the other, in picture tiles; a click moves a stack across.</summary>
    public class StorePanel : MonoBehaviour
    {
        private const float Tile = 108f, Space = 10f;
        private RectTransform bagList, storeList;
        private TextMeshProUGUI bagCount, storeCount;
        private Inventory store;
        private bool stale;

        public bool Showing => gameObject.activeSelf;

        public static StorePanel Create(Transform parent)
        {
            var root = UIFactory.Rect("StorePanel", parent);
            root.Stretch();
            var panel = root.gameObject.AddComponent<StorePanel>();
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            UIStyle.ShadeFull(root);
            var page = UIStyle.Stage(root);
            UIStyle.Head(page, Loc.Get("store.title"), Loc.Get("store.hint"));
            bagList = Side(page, Loc.Get("store.bag"), 90f, 5, out bagCount);
            storeList = Side(page, Loc.Get("store.kept"), 770f, 6, out storeCount);
            UIStyle.Plain(page, "Move", Loc.Get("store.move"), MoveStore, 240f, 56f, 22f).At(520f, 806f, 240f, 56f);
            UIStyle.Go(page, "Close", Loc.Get("store.close"), Close, 240f).At(820f, 800f, 240f, 68f);
        }

        /// <summary>A heading, how full it is, and a dark board of tiles under them.</summary>
        private static RectTransform Side(RectTransform page, string title, float x, int columns, out TextMeshProUGUI count)
        {
            float width = columns * Tile + (columns - 1) * Space;
            UIStyle.Heading(page, title, 30f).At(x + 16f, 150f, width, 40f);
            count = UIStyle.Words(page, "", 20f, UIStyle.Dim, TextAlignmentOptions.TopRight);
            count.At(x + 16f, 158f, width, 30f);
            UIFactory.Image("Board", page, new Color(0f, 0f, 0f, 0.45f), UIFactory.White).At(x, 198f, width + 32f, 590f);
            var list = UIStyle.Scroll(page, x + 16f, 214f, width, 558f, 0f);
            DestroyImmediate(list.GetComponent<VerticalLayoutGroup>()); // only one layout group may sit on it
            var grid = list.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(Tile, Tile) * UIStyle.K;
            grid.spacing = new Vector2(Space, Space) * UIStyle.K;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            return list;
        }

        private void MoveStore()
        {
            var ghost = PlayerContext.Local.GetComponent<BuildMode>();
            Close();
            ghost.BeginMove(TribeStore.Opened);
        }

        public void Open(Inventory contents)
        {
            store = contents;
            store.Changed += Stale;
            PlayerContext.Local.Bag.Inventory.Changed += Stale;
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close() => gameObject.SetActive(false);

        private void OnDisable()
        {
            if (store == null) return;
            store.Changed -= Stale;
            if (PlayerContext.Local != null) PlayerContext.Local.Bag.Inventory.Changed -= Stale;
            store = null;
        }

        private void Stale() => stale = true;

        private void LateUpdate()
        {
            if (stale) Refresh();
        }

        private void Refresh()
        {
            stale = false;
            var bag = PlayerContext.Local.Bag.Inventory;
            Fill(bagList, bagCount, bag, store);
            Fill(storeList, storeCount, store, bag);
        }

        private void Fill(RectTransform list, TextMeshProUGUI count, Inventory from, Inventory to)
        {
            foreach (Transform t in list) Destroy(t.gameObject);
            int used = 0;
            for (int i = 0; i < from.SlotCount; i++)
            {
                var s = from[i];
                if (s != null && s.item != null) used++;
                var frame = UIFactory.Image("Slot" + i, list, new Color(0.85f, 0.85f, 0.85f, s == null || s.item == null ? 0.4f : 0.95f), UIFactory.SlotFrame);
                // a basket brings slots of its own with what is in them: it stays in the bag
                if (s == null || s.item == null || s.item.extraSlots > 0) continue;
                int slot = i;
                frame.raycastTarget = true;
                var button = frame.gameObject.AddComponent<Button>();
                button.targetGraphic = frame;
                var colors = button.colors;
                colors.highlightedColor = new Color(1f, 0.85f, 0.65f);
                colors.pressedColor = new Color(1f, 0.6f, 0.3f);
                button.colors = colors;
                button.interactable = to.SpaceFor(s.item) > 0;
                button.onClick.AddListener(() => Move(from, to, slot));
                var icon = UIFactory.Image("Icon", frame.rectTransform, s.item.icon != null ? Color.white : s.item.iconColor, s.item.icon);
                icon.preserveAspect = true;
                icon.rectTransform.Stretch(16f);
                var name = UIFactory.Text("Name", frame.rectTransform, ItemKnowledge.Name(s.item), 14f, UIFactory.Ink, TextAlignmentOptions.Bottom);
                name.rectTransform.Stretch(5f);
                name.enableAutoSizing = true;
                name.fontSizeMin = 9f;
                name.fontSizeMax = 15f * UIStyle.K;
                name.textWrappingMode = TextWrappingModes.NoWrap;
                if (s.count <= 1) continue;
                var n = UIFactory.Text("Count", frame.rectTransform, s.count.ToString(), 20f, UIFactory.Ink, TextAlignmentOptions.TopRight);
                n.fontStyle = FontStyles.Bold;
                n.rectTransform.Stretch(8f);
            }
            count.text = $"{used} / {from.SlotCount}";
        }

        private void Move(Inventory from, Inventory to, int slot)
        {
            var s = from[slot];
            if (s == null) return;
            int n = Mathf.Min(s.count, to.SpaceFor(s.item));
            if (n > 0) to.AddStack(from.TakeSlot(slot, n));
            stale = true;
        }
    }
}

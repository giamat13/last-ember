using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>The tribe's store (#74): your bag on one side, the store on the other; a click moves a stack across.</summary>
    public class StorePanel : MonoBehaviour
    {
        private RectTransform bagList, storeList;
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
            UIStyle.Heading(page, Loc.Get("store.bag"), 30f).At(120f, 160f, 600f, 40f);
            UIStyle.Heading(page, Loc.Get("store.kept"), 30f).At(880f, 160f, 600f, 40f);
            bagList = UIStyle.Scroll(page, 120f, 215f, 600f, 560f, 6f);
            storeList = UIStyle.Scroll(page, 880f, 215f, 600f, 560f, 6f);
            UIStyle.Go(page, "Close", Loc.Get("store.close"), Close, 240f).At(680f, 800f, 240f, 68f);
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
            Fill(bagList, bag, store);
            Fill(storeList, store, bag);
        }

        private void Fill(RectTransform list, Inventory from, Inventory to)
        {
            foreach (Transform t in list) Destroy(t.gameObject);
            for (int i = 0; i < from.SlotCount; i++)
            {
                var s = from[i];
                // a basket brings slots of its own with what is in them: it stays in the bag
                if (s == null || s.item == null || s.item.extraSlots > 0) continue;
                int slot = i;
                var b = UIStyle.Plain(list, "Stack" + i, $"{ItemKnowledge.Name(s.item)}  ×{s.count}", () => Move(from, to, slot), 590f, 48f, 20f);
                b.interactable = to.SpaceFor(s.item) > 0;
            }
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

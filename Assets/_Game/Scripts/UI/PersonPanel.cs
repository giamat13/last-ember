using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// Talking to a person: your bag on the left, theirs on the right. Pick things on both sides and swap;
    /// below, what to ask of them and telling each other what you know.
    /// </summary>
    public class PersonPanel : MonoBehaviour
    {
        private const float Cell = 66f, Gap = 8f, Width = 6 * Cell + 5 * Gap, MaxDistance = 6f;

        private class Side
        {
            public RectTransform Grid;
            public TextMeshProUGUI Label;
            public readonly Dictionary<int, int> Picked = new Dictionary<int, int>(); // slot -> how many
        }

        private PersonBrain who;
        private Side mine, theirs;
        private TextMeshProUGUI title, state;
        private Button swap, amount;
        private GameObject orders, jobs;
        private readonly Button[] jobButtons = new Button[8];
        private readonly Button[] orderButtons = new Button[3];
        private bool whole, dirty;
        private int shownVersion;
        private float nextState;

        public bool Showing => gameObject.activeSelf;

        public static PersonPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("Person", parent).Stretch();
            var shade = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.55f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            var p = root.gameObject.AddComponent<PersonPanel>();
            p.Build(root);
            root.gameObject.SetActive(false);
            return p;
        }

        private void Build(RectTransform root)
        {
            var panel = UIFactory.Panel("Panel", root, new Vector2(1060f, 824f), " ");
            title = panel.Find("Title").GetComponent<TextMeshProUGUI>();
            state = UIFactory.Text("State", panel, "", 18f, UIFactory.InkDim);
            state.rectTransform.Anchor(new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(-80f, 28f));
            mine = MakeSide(panel, 0f, 40f);
            theirs = MakeSide(panel, 1f, -40f);

            var row = MakeRow(panel, 220f);
            swap = UIFactory.Button("Swap", row, "", Swap, 300f, 52f, 22f);
            amount = UIFactory.Button("Amount", row, "", () => { whole = !whole; dirty = true; }, 300f, 52f, 19f);
            UIFactory.Button("Clear", row, Loc.Get("person.ui.clear"), Clear, 200f, 52f, 19f);

            row = MakeRow(panel, 156f);
            orders = row.gameObject;
            for (int i = 0; i < orderButtons.Length; i++)
            {
                var order = (PersonOrder)i;
                orderButtons[i] = UIFactory.Button("Order" + i, row, Loc.Get("person.ui.order." + i), () => { who.Order(order); nextState = 0f; }, 267f, 52f, 19f);
            }

            row = MakeRow(panel, 92f);
            jobs = row.gameObject;
            for (int i = 0; i < jobButtons.Length; i++)
            {
                var job = (PersonJob)i;
                jobButtons[i] = UIFactory.Button("Job" + i, row, Loc.Get("person.job." + i), () => { who.Employ(job); nextState = 0f; }, i == 0 ? 158f : 105f, 52f, 16f);
            }

            row = MakeRow(panel, 28f);
            UIFactory.Button("Tell", row, Loc.Get("person.ui.tell"), () => who.TellThem(), 300f, 52f, 19f);
            UIFactory.Button("Ask", row, Loc.Get("person.ui.ask"), () => who.AskThem(), 300f, 52f, 19f);
            UIFactory.Button("Close", row, Loc.Get("ui.close"), Close, 200f, 52f, 19f);
        }

        private static RectTransform MakeRow(RectTransform panel, float y)
        {
            var row = UIFactory.Rect("Row", panel).Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(980f, 52f));
            UIFactory.HorizontalList(row, 12f, TextAnchor.MiddleCenter);
            return row;
        }

        private static Side MakeSide(RectTransform panel, float edge, float x)
        {
            var side = new Side { Label = UIFactory.Text("Label", panel, "", 19f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft) };
            var corner = new Vector2(edge, 1f);
            side.Label.rectTransform.Anchor(corner, corner, corner, new Vector2(x, -112f), new Vector2(Width, 28f));
            var image = UIFactory.Image("Viewport", panel, new Color(0f, 0f, 0f, 0.2f));
            image.raycastTarget = true; // catches the wheel between slots
            var viewport = image.rectTransform.Anchor(corner, corner, corner, new Vector2(x, -146f), new Vector2(Width, 5 * Cell + 5 * Gap));
            viewport.gameObject.AddComponent<RectMask2D>();
            side.Grid = UIFactory.Rect("Grid", viewport).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(Width, 0f));
            var cells = side.Grid.gameObject.AddComponent<GridLayoutGroup>();
            cells.cellSize = new Vector2(Cell, Cell);
            cells.spacing = new Vector2(Gap, Gap);
            side.Grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = side.Grid;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;
            return side;
        }

        public void Open(PersonBrain person)
        {
            who = person;
            title.text = person.Data.joined ? person.Data.name : person.GetDisplayName(PlayerContext.Local);
            gameObject.SetActive(true);
            GameEvents.OnInventoryChanged += Clear;
            Clear();
        }

        public void Close()
        {
            if (!Showing) return;
            GameEvents.OnInventoryChanged -= Clear;
            gameObject.SetActive(false);
        }

        private void OnDestroy() => GameEvents.OnInventoryChanged -= Clear;

        /// <summary>The slots may have moved under what was picked, so any change of a bag starts over.</summary>
        private void Clear()
        {
            mine.Picked.Clear();
            theirs.Picked.Clear();
            dirty = true;
        }

        private void Update()
        {
            var me = PlayerContext.Local;
            if (me == null || who == null || who.IsDead || (who.transform.position - me.transform.position).sqrMagnitude > MaxDistance * MaxDistance) { Close(); return; }
            if (who.Version != shownVersion) { shownVersion = who.Version; Clear(); }
            if (Time.unscaledTime >= nextState)
            {
                nextState = Time.unscaledTime + 0.5f;
                var d = who.Data;
                state.text = d.joined
                    ? Loc.Format("person.ui.state", Loc.Get("person.talent." + (int)d.talent), Loc.Get(d.brave ? "person.brave" : "person.careful"),
                        Mathf.RoundToInt(d.health / TribeSettings.Instance.maxHealth * 100f), Mathf.RoundToInt(d.fed), Loc.Get("person.order." + (int)d.order))
                    : Loc.Get(d.hurt ? "person.ui.needherb" : "person.ui.needfood");
                orders.SetActive(d.joined);
                jobs.SetActive(d.joined);
                for (int i = 0; i < jobButtons.Length; i++) jobButtons[i].interactable = (int)d.job != i;
                for (int i = 0; i < orderButtons.Length; i++) orderButtons[i].interactable = (int)d.order != i;
            }
            if (!dirty) return;
            dirty = false;
            Draw(mine, me.Bag.Inventory, Loc.Get("person.ui.mine"));
            Draw(theirs, who.Bag, title.text);
            amount.SetLabel(Loc.Get(whole ? "person.ui.all" : "person.ui.one"));
            swap.SetLabel(Loc.Get(who.Data.joined ? "person.ui.share" : "person.ui.swap"));
            swap.interactable = mine.Picked.Count + theirs.Picked.Count > 0 && who.Fair(Picked(mine, me.Bag.Inventory), Picked(theirs, who.Bag), Creativity);
        }

        private static float Creativity => PlayerContext.Local.Skills.Model.Level01(Skill.Creativity);

        private void Draw(Side side, Inventory bag, string name)
        {
            side.Label.text = Loc.Format("person.ui.weight", name, bag.TotalWeight, bag.MaxWeightKg);
            for (int i = side.Grid.childCount - 1; i >= 0; i--) Destroy(side.Grid.GetChild(i).gameObject);
            for (int i = 0; i < bag.SlotCount; i++)
            {
                var s = bag[i];
                side.Picked.TryGetValue(i, out int picked);
                var frame = UIFactory.Image("Slot", side.Grid, picked > 0 ? UIFactory.Ember : new Color(0.62f, 0.58f, 0.52f, 0.9f), UIFactory.SlotFrame);
                if (s == null || s.item == null) continue;
                frame.raycastTarget = true;
                int slot = i;
                frame.gameObject.AddComponent<Button>().onClick.AddListener(() => Pick(side, bag, slot));
                var icon = UIFactory.Image("Icon", frame.rectTransform, s.item.icon != null ? Color.white : s.item.iconColor, s.item.icon);
                icon.preserveAspect = true;
                icon.rectTransform.Stretch(7f);
                var count = UIFactory.Text("Count", frame.rectTransform, picked > 0 ? $"{picked}/{s.count}" : s.count > 1 ? s.count.ToString() : "", 16f, UIFactory.Ink, TextAlignmentOptions.BottomRight);
                count.rectTransform.Stretch(5f);
            }
        }

        /// <summary>One more of it (or the whole stack); past the last one it is taken back.</summary>
        private void Pick(Side side, Inventory bag, int slot)
        {
            if (slot >= bag.SlotCount || bag[slot] == null) return;
            side.Picked.TryGetValue(slot, out int n);
            int next = n >= bag[slot].count ? 0 : whole ? bag[slot].count : n + 1;
            if (next == 0) side.Picked.Remove(slot);
            else side.Picked[slot] = next;
            dirty = true;
        }

        private static List<StackSave> Picked(Side side, Inventory bag)
        {
            var list = new List<StackSave>();
            foreach (var p in side.Picked)
            {
                if (p.Key >= bag.SlotCount || bag[p.Key] == null) continue;
                var s = bag[p.Key].ToSave();
                s.count = Mathf.Min(p.Value, s.count);
                list.Add(s);
            }
            return list;
        }

        private void Swap()
        {
            var bag = PlayerContext.Local.Bag.Inventory;
            var deal = new PersonBrain.Deal { take = Picked(theirs, who.Bag) };
            // the last slots first: taking a basket out moves the slots after it
            var slots = new List<KeyValuePair<int, int>>(mine.Picked);
            slots.Sort((a, b) => b.Key.CompareTo(a.Key));
            float creativity = Creativity;
            foreach (var p in slots)
            {
                var taken = p.Key < bag.SlotCount && bag[p.Key] != null ? bag.TakeSlot(p.Key, p.Value) : null;
                if (taken != null) deal.give.Add(taken.ToSave());
            }
            who.Offer(deal, creativity);
            Clear();
        }
    }
}

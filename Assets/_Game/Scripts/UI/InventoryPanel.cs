using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>
    /// The bag (Tab): click a slot to inspect it, then click another slot to swap.
    /// The layout keeps storage on the left and gives the selected item a clear, data-driven detail card.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        private class SlotView
        {
            public Image Frame, Icon;
            public GameObject New;
            public TextMeshProUGUI Letters, Count;
        }

        private class StatView
        {
            public Image Frame;
            public TextMeshProUGUI Label, Value;
        }

        private PlayerContext ctx;
        private List<SlotView> views;
        private readonly StatView[] stats = new StatView[6];
        private int picked = -1;

        private TextMeshProUGUI title, weight, bodyTitle, body, hint;
        private TextMeshProUGUI itemCategory, itemName, itemSubtitle, details;
        private TextMeshProUGUI weightValue, typeValue, statusText;
        private Image bigIcon, weightFill, statusFrame;
        private Button eatButton, dropButton, coverButton;

        private float spoilRefreshTimer;
        private static readonly Color RottenTint = new Color(0.58f, 0.72f, 0.43f, 1f);
        private static readonly Color EmberSoft = new Color(1f, 0.68f, 0.39f, 0.9f);

        public static InventoryPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("Inventory", parent).Stretch();
            var bg = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.55f));
            bg.rectTransform.Stretch();
            bg.raycastTarget = true;
            var p = root.gameObject.AddComponent<InventoryPanel>();
            p.Build(root);
            root.gameObject.SetActive(false);
            return p;
        }

        private const float Cell = 66f, Gap = 8f, LabelGap = 28f, GridHeight = 436f;
        private static readonly Color[] BasketTints = { new Color(0.86f, 0.7f, 0.42f, 1f), new Color(0.72f, 0.82f, 0.5f, 1f) };
        private RectTransform grid;
        private readonly List<TextMeshProUGUI> basketLabels = new List<TextMeshProUGUI>();
        private readonly List<int> basketOf = new List<int>(); // per slot: which basket's slots (-1 = bag)

        private void Build(RectTransform root)
        {
            var pr = UIFactory.Panel("Panel", root, new Vector2(1060f, 660f), Loc.Get("hud.inventory"));
            title = pr.Find("Title").GetComponent<TextMeshProUGUI>();
            title.text = Loc.Get("inv.title");
            title.characterSpacing = 4f;
            title.alignment = TextAlignmentOptions.TopLeft; // centred it ran under the Close button
            title.margin = new Vector4(40f, 0f, 0f, 0f);

            UIFactory.Button("Close", pr, Loc.Get("ui.close"),
                () => gameObject.SetActive(false), 116f, 36f, 16f)
                .GetComponent<RectTransform>().Anchor(
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-330f, -30f), new Vector2(116f, 36f));

            weight = UIFactory.Text("Weight", pr, "", 15f, UIFactory.Ink, TextAlignmentOptions.Right);
            weight.fontStyle = FontStyles.SmallCaps;
            weight.characterSpacing = 1.2f;
            weight.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-40f, -29f), new Vector2(270f, 22f));

            var weightTrack = UIFactory.Image("WeightTrack", pr, new Color(1f, 1f, 1f, 0.12f), UIFactory.SlotFrame);
            weightTrack.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-40f, -58f), new Vector2(260f, 5f));
            weightFill = UIFactory.Image("WeightFill", weightTrack.rectTransform, UIFactory.Ember);
            weightFill.type = Image.Type.Filled;
            weightFill.fillMethod = Image.FillMethod.Horizontal;
            weightFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            weightFill.rectTransform.Stretch();

            // Hands (slots 1-6) on top, the bag below, with a clear label between the two groups.
            const float cell = Cell, gap = Gap;
            // Scrolls when baskets add more slots than fit (mouse wheel / drag).
            var viewport = UIFactory.Rect("Viewport", pr);
            viewport.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -104f), new Vector2(6 * cell + 5 * gap, GridHeight));
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear; // catches the wheel between slots
            grid = UIFactory.Rect("Grid", viewport);
            grid.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(6 * cell + 5 * gap, GridHeight));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = grid; scroll.viewport = viewport;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;

            var hands = UIFactory.Text("HandsLabel", pr, Loc.Get("inv.inhand"), 17f, UIFactory.InkDim,
                TextAlignmentOptions.BottomLeft);
            hands.fontStyle = FontStyles.SmallCaps;
            hands.characterSpacing = 1.6f;
            hands.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(42f, -102f), new Vector2(260f, 24f));

            views = new List<SlotView>();
            for (int i = 0; i < 26; i++) views.Add(MakeSlot(i));

            var bagLabel = UIFactory.Text("BagLabel", grid, Loc.Get("inv.bag"), 17f, UIFactory.InkDim,
                TextAlignmentOptions.BottomLeft);
            bagLabel.fontStyle = FontStyles.SmallCaps;
            bagLabel.characterSpacing = 1.8f;
            bagLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(2f, -(cell + gap) - LabelGap + 2f), new Vector2(200f, 24f));


            // Selected item card.
            var sideImage = UIFactory.Image("Side", pr, Color.white, UIFactory.SlotFrame);
            sideImage.color = new Color(0.76f, 0.72f, 0.66f, 0.96f);
            var side = sideImage.rectTransform;
            side.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-40f, -104f), new Vector2(390f, 440f));

            var artFrame = UIFactory.Image("ItemArtFrame", side, new Color(0.92f, 0.88f, 0.8f, 1f),
                UIFactory.SlotFrame);
            artFrame.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(18f, -16f), new Vector2(88f, 88f));
            bigIcon = UIFactory.Image("BigIcon", artFrame.rectTransform, Color.clear);
            bigIcon.preserveAspect = true;
            bigIcon.rectTransform.Stretch(9f);

            itemCategory = UIFactory.Text("ItemCategory", side, Loc.Get("inv.none"), 13f,
                EmberSoft, TextAlignmentOptions.Left);
            itemCategory.fontStyle = FontStyles.SmallCaps;
            itemCategory.characterSpacing = 2f;
            itemCategory.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(118f, -16f), new Vector2(-136f, 18f));

            itemName = UIFactory.Text("ItemName", side, Loc.Get("inv.none.name"), 25f,
                UIFactory.Ink, TextAlignmentOptions.Left);
            itemName.fontStyle = FontStyles.SmallCaps;
            itemName.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(118f, -37f), new Vector2(-136f, 32f));

            itemSubtitle = UIFactory.Text("ItemSubtitle", side, Loc.Get("inv.none.hint"), 14f,
                UIFactory.InkDim, TextAlignmentOptions.Left);
            itemSubtitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(118f, -70f), new Vector2(-136f, 24f));

            var headerLine = UIFactory.Image("HeaderDivider", side,
                new Color(1f, 0.6f, 0.28f, 0.55f), UIFactory.Divider);
            headerLine.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(350f, 2f));

            details = UIFactory.Text("Details", side, "", 16f, UIFactory.InkDim,
                TextAlignmentOptions.TopLeft);
            details.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(-36f, 48f));
            details.enableAutoSizing = true; // a long description shrinks instead of running over the facts below
            details.fontSizeMin = 11f;
            details.fontSizeMax = 16f;

            MakeFactRow(side, Loc.Get("inv.weight"), -180f, out weightValue);
            MakeFactRow(side, Loc.Get("inv.type"), -204f, out typeValue);

            for (int i = 0; i < stats.Length; i++)
                stats[i] = MakeStat(side, i);

            statusFrame = UIFactory.Image("StatusFrame", side,
                new Color(0.62f, 0.48f, 0.32f, 0.95f), UIFactory.SlotFrame);
            statusFrame.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -358f), new Vector2(-36f, 28f));
            statusText = UIFactory.Text("StatusText", statusFrame.rectTransform, "", 13f,
                UIFactory.Ink, TextAlignmentOptions.Left);
            statusText.rectTransform.Stretch(9f);
            statusFrame.gameObject.SetActive(false);

            var buttons = UIFactory.Rect("Buttons", side);
            buttons.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-32f, 40f));
            UIFactory.HorizontalList(buttons, 8f, TextAnchor.MiddleCenter);
            eatButton = UIFactory.Button("Eat", buttons, Loc.Get("inv.eat"), Eat, 90f, 40f, 16f);
            coverButton = UIFactory.Button("Cover", buttons, Loc.Get("inv.coverup"), ToggleHideCover, 120f, 40f, 15f);
            dropButton = UIFactory.Button("Drop", buttons, Loc.Get("inv.drop"), Drop, 90f, 40f, 16f);

            // A separate footer keeps body condition and controls away from item details.
            var footerLine = UIFactory.Image("FooterDivider", pr,
                new Color(1f, 0.6f, 0.28f, 0.42f), UIFactory.Divider);
            footerLine.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(970f, 2f));

            bodyTitle = UIFactory.Text("BodyTitle", pr, Loc.Get("inv.body"), 15f,
                EmberSoft, TextAlignmentOptions.Left);
            bodyTitle.fontStyle = FontStyles.SmallCaps;
            bodyTitle.characterSpacing = 1.8f;
            bodyTitle.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(42f, 78f), new Vector2(560f, 20f));

            body = UIFactory.Text("Body", pr, "", 17f, UIFactory.InkDim,
                TextAlignmentOptions.TopLeft);
            body.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(42f, 26f), new Vector2(560f, 48f));

            hint = UIFactory.Text("Hint", pr, "", 16f, UIFactory.InkDim,
                TextAlignmentOptions.BottomRight);
            hint.rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-40f, 22f), new Vector2(390f, 62f));
        }

        private static void MakeFactRow(RectTransform parent, string label, float y,
            out TextMeshProUGUI value)
        {
            var key = UIFactory.Text(label + "Label", parent, label, 14f, UIFactory.InkDim,
                TextAlignmentOptions.Left);
            key.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(18f, y), new Vector2(140f, 20f));

            value = UIFactory.Text(label + "Value", parent, "", 15f, UIFactory.Ink,
                TextAlignmentOptions.Right);
            value.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-18f, y), new Vector2(150f, 20f));
        }

        private static StatView MakeStat(RectTransform parent, int index)
        {
            int column = index % 2;
            int row = index / 2;
            var frame = UIFactory.Image("Stat" + index, parent,
                new Color(0.08f, 0.07f, 0.06f, 0.78f), UIFactory.SlotFrame);
            frame.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(18f + column * 176f, -232f - row * 41f),
                new Vector2(170f, 38f));

            var label = UIFactory.Text("StatLabel" + index, frame.rectTransform, "", 10f,
                UIFactory.InkDim, TextAlignmentOptions.Left);
            label.fontStyle = FontStyles.SmallCaps;
            label.characterSpacing = 1.1f;
            label.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(10f, -4f), new Vector2(-20f, 12f));

            var value = UIFactory.Text("StatValue" + index, frame.rectTransform, "", 14f,
                UIFactory.Ink, TextAlignmentOptions.Left);
            value.fontStyle = FontStyles.Bold;
            value.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(10f, -17f), new Vector2(-20f, 16f));

            frame.gameObject.SetActive(false);
            return new StatView { Frame = frame, Label = label, Value = value };
        }

        private void OnEnable()
        {
            ctx = PlayerContext.Local;
            picked = -1;
            GameEvents.OnInventoryChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => GameEvents.OnInventoryChanged -= Refresh;

        private void Update()
        {
            spoilRefreshTimer -= Time.unscaledDeltaTime;
            if (spoilRefreshTimer <= 0f)
            {
                spoilRefreshTimer = 1f;
                Refresh();
            }
        }

        private void Click(int index)
        {
            if (ctx == null) return;
            var inv = ctx.Bag.Inventory;
            if (index >= inv.SlotCount) return;

            if (picked < 0 || picked == index)
            {
                picked = picked == index ? -1 : (inv[index] != null ? index : -1);
            }
            else
            {
                inv.Swap(picked, index);
                picked = -1;
                GameEvents.InventoryChanged();
            }
            Refresh();
        }

        private void Eat()
        {
            if (picked < 0 || ctx == null) return;
            ctx.Bag.UseFromSlot(picked);
            if (ctx.Bag.Inventory[picked] == null) picked = -1;
            Refresh();
        }

        private void Drop()
        {
            if (picked < 0 || ctx == null) return;
            ctx.Bag.DropSlot(picked);
            picked = -1;
            Refresh();
        }

        private void ToggleHideCover()
        {
            if (ctx == null) return;
            var inv = ctx.Bag.Inventory;
            var sel = picked >= 0 && picked < inv.SlotCount ? inv[picked] : null;
            if (sel != null && sel.item != null && sel.item.clothingSlot != ClothingSlot.None) ctx.Vitals.ToggleWear(sel.item); // the same button: wear / take off
            else ctx.Vitals.ToggleHideCover();
            Refresh();
        }

        internal static string Feel(float c) =>
            c < -10f ? Loc.Get("air.bitter") : c < 0f ? Loc.Get("air.freezing") : c < 8f ? Loc.Get("air.cold") :
            c < 14f ? Loc.Get("air.cool") : c < 22f ? Loc.Get("air.mild") : c < 30f ? Loc.Get("air.warm") : Loc.Get("air.hot");

        private int AddStat(int index, string label, string value)
        {
            if (index >= stats.Length) return index;
            var stat = stats[index];
            stat.Frame.gameObject.SetActive(true);
            stat.Label.text = label;
            stat.Value.text = value;
            return index + 1;
        }

        private static string CategoryName(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Food: return Loc.Get("item.category.Food");
                case ItemCategory.Tool: return Loc.Get("item.category.Tool");
                case ItemCategory.Weapon: return Loc.Get("item.category.Weapon");
                case ItemCategory.Clothing: return Loc.Get("item.category.Clothing");
                default: return Loc.Get("item.category.Material");
            }
        }

        private SlotView MakeSlot(int i)
        {
            int index = i;
            var frame = UIFactory.Image("Slot" + i, grid, Color.white, UIFactory.SlotFrame);
            frame.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), Vector2.zero, new Vector2(Cell, Cell));
            frame.raycastTarget = true;

            var btn = frame.gameObject.AddComponent<Button>();
            btn.targetGraphic = frame;
            var bc = btn.colors;
            bc.highlightedColor = new Color(1f, 0.85f, 0.65f);
            bc.pressedColor = new Color(1f, 0.6f, 0.3f);
            btn.colors = bc;
            btn.onClick.AddListener(() => Click(index));

            var v = new SlotView { Frame = frame };
            v.Icon = UIFactory.Image("Icon", frame.rectTransform, Color.clear);
            v.Icon.rectTransform.Stretch(9f);
            v.Icon.preserveAspect = true;

            v.Letters = UIFactory.Text("Letters", frame.rectTransform, "", 18f,
                new Color(0f, 0f, 0f, 0.75f));
            v.Letters.rectTransform.Stretch(4f);

            v.Count = UIFactory.Text("Count", frame.rectTransform, "", 18f,
                UIFactory.Ink, TextAlignmentOptions.BottomRight);
            v.Count.fontStyle = FontStyles.Bold;
            v.Count.rectTransform.Stretch(6f);

            v.New = NewMark.Add(frame.rectTransform, Vector2.one);

            if (i < Inventory.HotbarSize)
            {
                var key = UIFactory.Text("Key", frame.rectTransform, (i + 1).ToString(),
                    14f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
                key.rectTransform.Stretch(7f);
            }
            return v;
        }

        /// <summary>Hands, the bag, then each basket's slots under a label of their own, all in the scrolling grid.</summary>
        private void Layout(Inventory inv)
        {
            while (views.Count < inv.SlotCount) views.Add(MakeSlot(views.Count));
            basketOf.Clear();
            for (int i = 0; i < views.Count; i++) basketOf.Add(-1);
            const int w = Inventory.HotbarSize;
            float row = Cell + Gap;
            void Put(int i, int k, float top) => views[i].Frame.rectTransform.anchoredPosition = new Vector2(k % w * row, top - k / w * row);
            for (int i = 0; i < w; i++) Put(i, i, 0f);
            float y = -row - LabelGap;
            for (int i = w; i < inv.BaseSlots; i++) Put(i, i - w, y);
            y -= Mathf.CeilToInt((inv.BaseSlots - w) / (float)w) * row;
            int g = 0;
            for (int b = 0; b < inv.BaseSlots; b++)
            {
                if (!inv.TryGetGroup(b, out int start, out int count)) continue;
                y -= LabelGap;
                if (g == basketLabels.Count)
                {
                    var l = UIFactory.Text("BasketLabel", grid, "", 17f, Color.white, TextAlignmentOptions.BottomLeft);
                    l.fontStyle = FontStyles.SmallCaps;
                    l.characterSpacing = 1.8f;
                    l.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), Vector2.zero, new Vector2(300f, 24f));
                    basketLabels.Add(l);
                }
                var label = basketLabels[g];
                label.gameObject.SetActive(true);
                label.text = Loc.Format("inv.basket", b + 1);
                label.color = BasketTints[g % BasketTints.Length];
                label.rectTransform.anchoredPosition = new Vector2(2f, y + 2f);
                for (int k = 0; k < count; k++) { Put(start + k, k, y); basketOf[start + k] = g; }
                y -= Mathf.CeilToInt(count / (float)w) * row;
                g++;
            }
            for (int i = g; i < basketLabels.Count; i++) basketLabels[i].gameObject.SetActive(false);
            grid.sizeDelta = new Vector2(grid.sizeDelta.x, Mathf.Max(GridHeight, -y));
        }

        private void Refresh()
        {
            if (ctx == null) ctx = PlayerContext.Local;
            if (ctx == null || ctx.Bag == null || views == null) return;

            var inv = ctx.Bag.Inventory;
            Layout(inv);
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                var s = i < inv.SlotCount ? inv[i] : null;
                bool has = s != null && s.item != null;
                bool pic = has && s.item.icon != null;
                bool spoiled = has && s.item.IsFood && ctx.Bag.IsSpoiled(s);
                Color baseIcon = pic ? Color.white : has ? s.item.iconColor : Color.clear;

                if (has && i == picked && NewThings.IsNew(s.item)) NewThings.Seen(s.item);
                v.New.SetActive(has && NewThings.IsNew(s.item));
                v.Icon.sprite = pic ? s.item.icon : null;
                v.Icon.preserveAspect = true;
                v.Icon.color = spoiled ? Color.Lerp(baseIcon, RottenTint, 0.72f) : baseIcon;
                v.Letters.text = has && !pic ? HUD.ShortName(ItemKnowledge.Name(s.item)) : "";
                v.Count.text = has && s.count > 1 ? s.count.ToString() : "";
                v.Frame.color = i == picked ? new Color(1f, 0.62f, 0.3f, 1f)
                    : spoiled ? new Color(0.62f, 0.48f, 0.32f, 0.95f)
                    : i < Inventory.HotbarSize ? new Color(1f, 0.93f, 0.82f, 1f)
                    : basketOf[i] >= 0 ? BasketTints[basketOf[i] % BasketTints.Length]
                    : new Color(0.85f, 0.85f, 0.85f, 0.9f);
                v.Frame.gameObject.SetActive(i < inv.SlotCount);
            }

            weight.text = Loc.Format("inv.carry", inv.TotalWeight, inv.MaxWeightKg);
            weightFill.fillAmount = inv.Load01;
            weightFill.color = inv.Load01 >= 0.9f ? UIFactory.Bad : UIFactory.Ember;

            var ps = picked >= 0 && picked < inv.SlotCount ? inv[picked] : null;
            if (ps == null || ps.item == null)
            {
                itemCategory.text = Loc.Get("inv.none");
                itemName.text = Loc.Get("inv.none.name");
                itemSubtitle.text = Loc.Get("inv.none.hint");
                details.text = Loc.Get("inv.none.details");
                bigIcon.sprite = null;
                bigIcon.color = Color.clear;
                weightValue.text = "—";
                typeValue.text = "—";
                for (int i = 0; i < stats.Length; i++) stats[i].Frame.gameObject.SetActive(false);
                statusFrame.gameObject.SetActive(false);
                eatButton.gameObject.SetActive(false);
                coverButton.gameObject.SetActive(false);
                dropButton.gameObject.SetActive(false);
            }
            else
            {
                var it = ps.item;
                bool spoiled = it.IsFood && ctx.Bag.IsSpoiled(ps);
                bool covered = ctx.Vitals.IsCoveredWithHide;
                bool selectedHide = it.id == "hide";
                bool coverUnlocked = ctx.Vitals.CanUseHideCover;

                itemCategory.text = CategoryName(it.category);
                bool known = ItemKnowledge.IsKnown(it);
                itemName.text = TeaModel.Name(ps);
                itemSubtitle.text = Loc.Format("inv.slot", picked + 1) + "    " + RarityText.Line(it.rarity);
                details.text = (string.IsNullOrWhiteSpace(it.description)
                    ? Loc.Get("inv.nodescription")
                    : it.Details);
                string cupState = TeaModel.State(ps);
                if (cupState != null) details.text += "\n\n" + cupState;

                bigIcon.sprite = it.icon;
                bigIcon.color = spoiled
                    ? Color.Lerp(it.icon != null ? Color.white : it.iconColor, RottenTint, 0.72f)
                    : it.icon != null ? Color.white : it.iconColor;

                weightValue.text = Loc.Format("unit.kg", ps.Weight);
                typeValue.text = CategoryName(it.category);

                for (int i = 0; i < stats.Length; i++) stats[i].Frame.gameObject.SetActive(false);
                int statCount = 0;

                if (it.IsFood)
                {
                    // an uneaten mushroom: you cannot know what it does
                    statCount = AddStat(statCount, Loc.Get("stat.poisonous"), !known ? "?" : it.PoisonKind);
                    statCount = AddStat(statCount, Loc.Get("stat.hunger"), known ? it.hungerRestore.ToString("+0.##;-0.##;0") : "?");
                    // only when it quenches thirst: the six stat boxes are full with POISONOUS added
                    if (Mathf.Abs(it.thirstRestore) > 0.01f)
                        statCount = AddStat(statCount, Loc.Get("stat.thirst"), it.thirstRestore.ToString("+0.##;-0.##;0"));
                    if (known && Mathf.Abs(it.healthChange) > 0.01f)
                        statCount = AddStat(statCount, Loc.Get("stat.health"), it.healthChange.ToString("+0.##;-0.##;0"));
                    statCount = AddStat(statCount, Loc.Get("stat.spoils"), it.spoilDays > 0f
                        ? Loc.Format("unit.days", it.spoilDays) : Loc.Get("stat.never"));
                    if (it.cookedResult != null)
                        statCount = AddStat(statCount, Loc.Get("stat.cooked"), it.cookedResult.Title);
                }
                else
                {
                    if (it.ShownDamage > 0f)
                        statCount = AddStat(statCount, Loc.Get("stat.damage"), it.ShownDamage.ToString("0.#"));
                    if (it.damage > 0f && it.reach > 0f && !it.IsArrow)
                        statCount = AddStat(statCount, Loc.Get("stat.reach"), Loc.Format("unit.m", it.reach));
                    if (it.durability > 0)
                        statCount = AddStat(statCount, Loc.Get("stat.durability"),
                            ps.durabilityLeft + " / " + it.durability);
                    if (it.fuelMinutes > 0f)
                        statCount = AddStat(statCount, Loc.Get("stat.fuel"), Loc.Format("unit.min", it.fuelMinutes));
                    if (it.insulationC > 0f)
                        statCount = AddStat(statCount, Loc.Get("stat.warmth"), "+" + it.insulationC.ToString("0.#") + " °C");
                    if (it.protectsHands)
                        statCount = AddStat(statCount, Loc.Get("stat.handprotection"), Loc.Get("stat.yes"));
                    if (it.cookedResult != null)
                        statCount = AddStat(statCount, Loc.Get("stat.cooked"), it.cookedResult.Title);
                }

                AddStat(statCount, Loc.Get("stat.stack"), ps.count.ToString());

                string status = "";
                bool warning = false;
                if (spoiled)
                {
                    status = Loc.Get("msg.spoiled") + " " + Loc.Get("inv.spoiled");
                    warning = true;
                }
                else if (selectedHide && !coverUnlocked)
                {
                    status = Loc.Get("inv.cover.hint");
                }
                statusFrame.gameObject.SetActive(!string.IsNullOrEmpty(status));
                statusFrame.color = warning
                    ? new Color(0.62f, 0.25f, 0.2f, 0.95f)
                    : new Color(0.62f, 0.48f, 0.32f, 0.95f);
                statusText.text = status;

                eatButton.gameObject.SetActive(it.IsFood || it.splint);
                SetButtonLabel(eatButton, it.splint ? Loc.Get("inv.tieon") : Loc.Get("inv.eat"));
                bool clothing = it.clothingSlot != ClothingSlot.None;
                coverButton.gameObject.SetActive(selectedHide || clothing); // covered means a hide is in the bag, so it can be taken off there
                coverButton.interactable = clothing || covered || coverUnlocked;
                SetButtonLabel(coverButton, clothing ? (ctx.Vitals.IsWearing(it) ? Loc.Get("inv.takeoff") : Loc.Get("inv.wear"))
                    : covered ? Loc.Get("inv.uncover") : coverUnlocked ? Loc.Get("inv.coverup") : Loc.Get("inv.locked"));
                dropButton.gameObject.SetActive(true);
            }

            string state = ctx.Vitals.Model.IsPoisoned ? "\n" + Loc.Get("state.sick") : "";
            if (ctx.Vitals.BrokenLeg) state += "\n" + Loc.Get(ctx.Vitals.Splinted ? "state.splinted" : "state.broken");
            if (ctx.Vitals.Model.IsWounded) state += "\n" + Loc.Get("state.wounded");
            if (ctx.Vitals.Model.IsInfected) state += "\n" + Loc.Get("state.infected");
            if (ctx.Vitals.Model.Wetness > 30f) state += "\n" + Loc.Get("state.wet");
            if (ctx.Vitals.IsCoveredWithHide) state += "\n" + Loc.Get("state.covered");
            if (ctx.Vitals.ClothingInsulationC > 0f) state += "\n" + Loc.Format("state.clothes", ctx.Vitals.ClothingInsulationC.ToString("0.#"));
            body.text = Loc.Format("state.air", Feel(ctx.Vitals.AmbientTemperature)) +
                (ctx.Vitals.NearFire ? "\n" + Loc.Get("state.fire") : "") + state;
            hint.text = Loc.Get("inv.swaphint") + "\n" + Loc.Get("inv.close");
        }

        private static void SetButtonLabel(Button button, string label)
        {
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null) text.text = label;
        }
    }
}

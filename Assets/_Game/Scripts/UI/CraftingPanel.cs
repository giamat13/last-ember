using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Ideas (C): one compact row per recipe that has come to mind, with category tabs, a search box and a
    /// "can make now" filter. Click a row to open it: ingredients as pictures with have/need (red when short),
    /// the amount stepper and the Make button.</summary>
    public class CraftingPanel : MonoBehaviour
    {
        private const float CardWidth = 900f, RowHeight = 64f, OpenHeight = 150f, ChipSize = 60f, TabHeight = 38f;
        private const int TabCount = 7;   // All, Tools, Weapons, Clothing, Food, Building, Other
        private static readonly string[] TabKeys = { "craft.all", "craft.tools", "craft.weapons", "craft.clothing", "craft.food", "craft.building", "craft.other" };
        private static readonly Color Short = new Color(0.95f, 0.38f, 0.3f, 1f);
        private static readonly Color Picked = new Color(1f, 0.72f, 0.45f, 1f);

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private RectTransform list, panel;
        private TextMeshProUGUI empty;
        private TMP_InputField search;
        private Button canOnlyButton;
        private readonly Button[] tabs = new Button[TabCount];
        private readonly List<GameObject> rows = new List<GameObject>();
        private System.Action closePanel;
        private readonly Dictionary<string, int> amounts = new Dictionary<string, int>(); // chosen per recipe
        private int tab;                 // 0 = All; kept while the window is open, reset on the next open
        private bool canOnly;
        private string openId;           // the row that is expanded

        public static CraftingPanel Create(Transform parent, System.Action close)
        {
            var root = UIFactory.Rect("Crafting", parent).Stretch();
            var bg = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.55f));
            bg.rectTransform.Stretch();
            bg.raycastTarget = true;
            var p = root.gameObject.AddComponent<CraftingPanel>();
            p.closePanel = close;
            p.Build(root);
            root.gameObject.SetActive(false);
            return p;
        }

        private void Build(RectTransform root)
        {
            var pr = panel = UIFactory.Panel("Panel", root, new Vector2(980f, 700f), Loc.Get("hud.crafting"));
            UIFactory.Button("Close", pr, Loc.Get("ui.close"),
                () => closePanel?.Invoke(), 116f, 36f, 16f)
                .GetComponent<RectTransform>().Anchor(
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-24f, -22f), new Vector2(116f, 36f));

            // Category tabs.
            var topLeft = new Vector2(0f, 1f);
            for (int i = 0; i < TabCount; i++)
            {
                int index = i;
                tabs[i] = UIFactory.Button("Tab" + i, pr, Loc.Get(TabKeys[i]), () => { tab = index; Refresh(); }, 124f, TabHeight, 15f);
                ((RectTransform)tabs[i].transform).Anchor(topLeft, topLeft, topLeft, new Vector2(24f + i * 130f, -66f), new Vector2(124f, TabHeight));
            }
            // Search by name + "can make now".
            search = UIFactory.InputField("Search", pr, Loc.Get("craft.search"), 560f, 40f, 20f);
            search.characterLimit = 24;
            search.onValueChanged.AddListener(_ => Refresh());
            ((RectTransform)search.transform).Anchor(topLeft, topLeft, topLeft, new Vector2(24f, -112f), new Vector2(560f, 40f));
            canOnlyButton = UIFactory.Button("CanOnly", pr, Loc.Get("craft.canonly"), () => { canOnly = !canOnly; Refresh(); }, 300f, 40f, 15f);
            ((RectTransform)canOnlyButton.transform).Anchor(topLeft, topLeft, topLeft, new Vector2(600f, -112f), new Vector2(300f, 40f));

            // Scroll view: more recipes than fit in the panel (mouse wheel / drag).
            var viewport = UIFactory.Rect("Viewport", pr);
            // Stretches with the panel: the list uses all of the window, which grows to fill the screen.
            viewport.anchorMin = new Vector2(0.5f, 0f); viewport.anchorMax = new Vector2(0.5f, 1f); viewport.pivot = new Vector2(0.5f, 1f);
            viewport.anchoredPosition = new Vector2(0f, -164f); viewport.sizeDelta = new Vector2(CardWidth + 24f, -194f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear; // catches the wheel between cards
            list = UIFactory.Rect("List", viewport);
            list.anchorMin = new Vector2(0.5f, 1f); list.anchorMax = new Vector2(0.5f, 1f); list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero; list.sizeDelta = new Vector2(CardWidth, 0f);
            UIFactory.VerticalList(list, 8f, TextAnchor.UpperCenter);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = list; scroll.viewport = viewport;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;

            empty = UIFactory.Text("Empty", pr, Loc.Get("hud.nothingcraftable"), 24f, UIFactory.InkDim);
            empty.rectTransform.Stretch(80f);
        }

        private void OnEnable()
        {
            ctx = PlayerContext.Local;
            crafting = ctx != null ? ctx.GetComponent<CraftingSystem>() : null;
            GameEvents.OnInventoryChanged += Refresh;
            GameEvents.OnRecipeLearned += OnRecipeLearned;
            // A fresh open: back to All, no search, and "can make now" on when there is something to make.
            tab = 0; openId = null;
            if (search != null) search.SetTextWithoutNotify("");
            canOnly = crafting != null && crafting.Book.Known.Exists(r => !r.IsInsight && crafting.CanCraft(r));
            Refresh();
        }

        private void OnDisable()
        {
            GameEvents.OnInventoryChanged -= Refresh;
            GameEvents.OnRecipeLearned -= OnRecipeLearned;
            if (search != null && UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        private void OnRecipeLearned(string id) => Refresh();

        /// <summary>True while the player is typing in the search box (hotkeys must not fire).</summary>
        public bool Typing => search != null && search.isFocused;

        private static int CategoryOf(RecipeDefinition r)
        {
            if (r.IsStructure) return 5;
            if (r.output == null) return 6;
            switch (r.output.category)
            {
                case ItemCategory.Tool: return 1;
                case ItemCategory.Weapon: return 2;
                case ItemCategory.Clothing: return 3;
                case ItemCategory.Food: return 4;
                default: return 6;
            }
        }

        private static Image Slot(string name, Transform parent, float size, Color tint)
        {
            var s = UIFactory.Image(name, parent, tint, UIFactory.SlotFrame);
            s.rectTransform.sizeDelta = new Vector2(size, size);
            return s;
        }

        private static void Icon(Image slot, Sprite sprite, ItemDefinition item, float inset)
        {
            var icon = UIFactory.Image("Icon", slot.rectTransform, Color.white, sprite);
            icon.rectTransform.Stretch(inset);
            icon.preserveAspect = true;
            if (sprite != null) return;
            // No picture yet: the old colour swatch with letters.
            icon.color = item != null ? item.iconColor : UIFactory.InkDim;
            var l = UIFactory.Text("Letters", slot.rectTransform, item != null ? HUD.ShortName(ItemKnowledge.Name(item)) : "?", 16f, new Color(0f, 0f, 0f, 0.75f));
            l.rectTransform.Stretch(4f);
        }

        private void Refresh()
        {
            foreach (var r in rows) Destroy(r);
            rows.Clear();
            // OnEnable runs once inside AddComponent, before Build() has made the list.
            if (crafting == null || list == null) return;
            for (int i = 0; i < TabCount; i++) tabs[i].image.color = i == tab ? Picked : Color.white;
            canOnlyButton.image.color = canOnly ? Picked : Color.white;

            var known = crafting.Book.Known.FindAll(r => r != null && !r.IsInsight);
            string query = search != null ? search.text.Trim() : "";
            var shownList = new List<RecipeDefinition>();
            var can = new Dictionary<RecipeDefinition, bool>();
            foreach (var r in known)
            {
                can[r] = crafting.CanCraft(r);
                if (tab != 0 && CategoryOf(r) != tab) continue;
                if (canOnly && !can[r]) continue;
                if (query.Length > 0 && r.Title.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                shownList.Add(r);
            }
            // What you can make now first, then by tier, then by name.
            shownList.Sort((a, b) =>
            {
                int c = can[b].CompareTo(can[a]);
                if (c == 0) c = a.tier.CompareTo(b.tier);
                return c != 0 ? c : string.Compare(a.Title, b.Title, System.StringComparison.OrdinalIgnoreCase);
            });
            empty.enabled = shownList.Count == 0;
            empty.text = Loc.Get(known.Count == 0 ? "hud.nothingcraftable" : "craft.nomatch");
            empty.rectTransform.Stretch(80f);
            empty.rectTransform.offsetMax = new Vector2(-80f, -200f);

            float height = 0f;
            foreach (var r in shownList) height += (r.id == openId ? OpenHeight : RowHeight) + 8f;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, Mathf.Clamp(210f + height, 460f, 940f));
            var inv = ctx.Bag.Inventory;
            foreach (var r in shownList)
            {
                bool ok0 = can[r];
                bool open = r.id == openId;
                var card = UIFactory.Image("Recipe_" + r.id, list, ok0 ? Color.white : new Color(0.8f, 0.8f, 0.8f, 0.8f), UIFactory.SlotFrame);
                card.rectTransform.sizeDelta = new Vector2(CardWidth, open ? OpenHeight : RowHeight);
                card.raycastTarget = true;
                var cr = card.rectTransform;
                var recipe = r;
                var toggle = card.gameObject.AddComponent<Button>();
                toggle.targetGraphic = card;
                toggle.onClick.AddListener(() => { openId = openId == recipe.id ? null : recipe.id; crafting.Book.Unseen.Remove(recipe.id); NewThings.Seen(recipe); Refresh(); });

                var topLeft = new Vector2(0f, 1f);
                var result = Slot("Result", cr, 48f, ok0 ? new Color(1f, 0.75f, 0.5f, 1f) : Color.white);
                result.rectTransform.Anchor(topLeft, topLeft, topLeft, new Vector2(10f, -8f), new Vector2(48f, 48f));
                var outSprite = r.Picture != null ? r.Picture : r.IsStructure ? HudIcons.Flame(false) : null;
                Icon(result, outSprite, r.output, r.IsStructure && r.icon == null ? 10f : 4f);
                if (r.outputCount > 1)
                {
                    var oc = UIFactory.Text("Count", result.rectTransform, "x" + r.outputCount, 13f, UIFactory.Ink, TextAlignmentOptions.BottomRight);
                    oc.rectTransform.Stretch(3f);
                }

                if (crafting.Book.Unseen.Contains(r.id))
                {
                    // a new idea: a small ember dot on the corner of its picture
                    var dot = UIFactory.Image("New", cr, new Color(1f, 0.55f, 0.2f, 1f), UIFactory.Circle);
                    dot.raycastTarget = false;
                    dot.rectTransform.Anchor(topLeft, topLeft, topLeft, new Vector2(4f, -4f), new Vector2(14f, 14f));
                }
                if (NewThings.IsNew(r)) NewMark.Add(result.transform, new Vector2(1f, 0f));
                var name = UIFactory.Text("Name", cr, r.Title, 24f, ok0 ? UIFactory.Ink : UIFactory.InkDim, TextAlignmentOptions.MidlineLeft);
                name.fontStyle = FontStyles.SmallCaps;
                name.characterSpacing = 2f;
                name.overflowMode = TextOverflowModes.Ellipsis;
                name.rectTransform.Anchor(topLeft, topLeft, topLeft, new Vector2(70f, -8f), new Vector2(300f, 48f));

                // One line: each need as "name have/need" (red when short).
                var sb = new System.Text.StringBuilder();
                foreach (var ing in r.ingredients)
                {
                    if (ing.item == null) continue;
                    int have = ing.Held(inv);
                    if (sb.Length > 0) sb.Append("   ");
                    string text = (ing.anySkin ? Loc.Get("craft.anyhide") : ItemKnowledge.Name(ing.item)) + " " + Mathf.Min(have, 99) + "/" + ing.count;
                    sb.Append(have >= ing.count ? text : "<color=#F2614D>" + text + "</color>");
                }
                foreach (var t in r.tools)
                {
                    if (t == null) continue;
                    if (sb.Length > 0) sb.Append("   ");
                    string text = ItemKnowledge.Name(t);
                    sb.Append(inv.Has(t) ? "<color=#BFE6FF>" + text + "</color>" : "<color=#F2614D>" + text + "</color>");
                }
                var needsLine = UIFactory.Text("NeedsLine", cr, sb.ToString(), 18f, UIFactory.InkDim, TextAlignmentOptions.MidlineLeft);
                needsLine.overflowMode = TextOverflowModes.Ellipsis;
                needsLine.textWrappingMode = TextWrappingModes.NoWrap;
                needsLine.rectTransform.Anchor(topLeft, topLeft, topLeft, new Vector2(380f, -8f), new Vector2(480f, 48f));
                var arrow = UIFactory.Text("Arrow", cr, open ? "v" : ">", 20f, UIFactory.InkDim, TextAlignmentOptions.Center);
                arrow.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(28f, 48f));
                rows.Add(card.gameObject);
                if (!open) continue;

                // Opened: the ingredients as pictures, the amount and the Make button.
                var needs = UIFactory.Rect("Needs", cr);
                needs.Anchor(topLeft, topLeft, topLeft, new Vector2(70f, -76f), new Vector2(560f, ChipSize));
                UIFactory.HorizontalList(needs, 10f, TextAnchor.MiddleLeft);
                foreach (var ing in r.ingredients)
                {
                    if (ing.item == null) continue;
                    int have = ing.Held(inv);
                    bool ok = have >= ing.count;
                    var chip = Slot("Need_" + ing.item.id, needs, ChipSize, ok ? Color.white : Short);
                    Icon(chip, ing.item.icon, ing.item, 6f);
                    var c = UIFactory.Text("Count", chip.rectTransform, $"{Mathf.Min(have, 99)}/{ing.count}", 16f, ok ? UIFactory.Ink : Short, TextAlignmentOptions.BottomRight);
                    c.fontStyle = FontStyles.Bold;
                    c.rectTransform.Stretch(4f);
                }
                foreach (var t in r.tools)
                {
                    if (t == null) continue;
                    bool ok = inv.Has(t);
                    var chip = Slot("Tool_" + t.id, needs, ChipSize, ok ? new Color(0.75f, 0.9f, 1f, 1f) : Short);
                    // A tool is used, not used up: blue-ish frame and no count.
                    Icon(chip, t.icon, t, 6f);
                }

                var b = UIFactory.Button("Make", cr, Loc.Get("hud.craft"), () => Make(recipe), 140f, 56f, 24f);
                ((RectTransform)b.transform).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -76f), new Vector2(140f, 56f));
                if (!r.IsStructure)
                {
                    var stepper = AmountStepper.Create(cr, n => amounts[recipe.id] = n);
                    ((RectTransform)stepper.transform).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-170f, -82f), new Vector2(AmountStepper.Width, 44f));
                    amounts.TryGetValue(r.id, out int chosen);
                    stepper.Show(chosen, crafting.MaxCraftable(r), r.outputCount);
                }
                b.interactable = ok0 && !crafting.IsCrafting;
            }
        }

        private void Make(RecipeDefinition r)
        {
            amounts.TryGetValue(r.id, out int chosen);
            crafting.Begin(r, chosen);
            // Structures go straight to placing; items craft while you keep moving.
            closePanel?.Invoke();
        }
    }
}

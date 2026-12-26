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
        private const int TabCount = 7;   // All, Tools, Weapons, Clothing, Food, Building, Other
        private static readonly string[] TabKeys = { "craft.all", "craft.tools", "craft.weapons", "craft.clothing", "craft.food", "craft.building", "craft.other" };

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private RectTransform list, detail;
        private TextMeshProUGUI empty;
        private TMP_InputField search;
        private Button canOnlyButton;
        private readonly Button[] tabs = new Button[TabCount];
        private readonly List<GameObject> rows = new List<GameObject>();
        private System.Action closePanel;
        private readonly Dictionary<string, int> amounts = new Dictionary<string, int>(); // chosen per recipe
        private int tab;                 // 0 = All; kept while the window is open, reset on the next open
        private bool canOnly;
        private string openId;           // the idea on the skin

        public static CraftingPanel Create(Transform parent, System.Action close)
        {
            var root = UIFactory.Rect("Crafting", parent).Stretch();
            UIStyle.ShadeFull(root);
            var p = root.gameObject.AddComponent<CraftingPanel>();
            p.closePanel = close;
            p.Build(root);
            root.gameObject.SetActive(false);
            return p;
        }

        private void Build(RectTransform root)
        {
            var stage = UIStyle.Stage(root);
            UIStyle.Head(stage, Loc.Get("craft.title"), Loc.Get("craft.sub"));
            UIStyle.Plain(stage, "Close", Loc.Get("ui.close"), () => closePanel?.Invoke(), 140f).At(1396f, 48f, 140f, 44f);

            // Category tabs.
            for (int i = 0; i < TabCount; i++)
            {
                int index = i;
                tabs[i] = UIStyle.Plain(stage, "Tab" + i, Loc.Get(TabKeys[i]), () => { tab = index; Refresh(); }, 100f, 40f, 16f);
                tabs[i].At(64f + (i % 4) * 160f, 150f + (i / 4) * 46f, 154f, 40f);
            }
            // Search by name + "can make now".
            search = UIStyle.Input(stage, "Search", Loc.Get("craft.search"), 400f, 46f);
            search.characterLimit = 24;
            search.onValueChanged.AddListener(_ => Refresh());
            search.At(64f, 250f, 420f, 46f);
            canOnlyButton = UIStyle.Plain(stage, "CanOnly", Loc.Get("craft.canonly"), () => { canOnly = !canOnly; Refresh(); }, 210f, 46f, 16f);
            canOnlyButton.At(494f, 250f, 204f, 46f);

            list = UIStyle.Scroll(stage, 64f, 310f, 634f, 540f, 6f);
            empty = UIStyle.Words(stage, "", 20f, UIStyle.Dim, TextAlignmentOptions.Top);
            empty.At(64f, 340f, 634f, 120f);
            detail = UIStyle.Hide(stage, 740f, 150f, 800f, 700f, 14f);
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
            icon.raycastTarget = false;
            if (sprite != null) return;
            // No picture yet: the old colour swatch with letters.
            icon.color = item != null ? item.iconColor : UIFactory.InkDim;
            var l = UIFactory.Text("Letters", slot.rectTransform, item != null ? HUD.ShortName(ItemKnowledge.Name(item)) : "?", 16f, new Color(0f, 0f, 0f, 0.75f));
            l.rectTransform.Stretch(4f);
        }

        private void Lit(Button button, bool on)
        {
            button.targetGraphic.color = on ? UIStyle.Chosen : new Color(1f, 1f, 1f, 0.2f);
            var tint = button.colors;
            tint.normalColor = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            button.colors = tint;
            button.GetComponentInChildren<TextMeshProUGUI>().color = on ? UIStyle.BarkInk : UIStyle.Ink;
        }

        private static Sprite PictureOf(RecipeDefinition r) => r.Picture != null ? r.Picture : r.IsStructure ? HudIcons.Flame(false) : null;

        private void Refresh()
        {
            foreach (var r in rows) Destroy(r);
            rows.Clear();
            // OnEnable runs once inside AddComponent, before Build() has made the list.
            if (crafting == null || list == null) return;
            for (int i = 0; i < TabCount; i++) Lit(tabs[i], i == tab);
            Lit(canOnlyButton, canOnly);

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

            var shown = shownList.Find(r => r.id == openId) ?? (shownList.Count > 0 ? shownList[0] : null);
            openId = shown != null ? shown.id : null;
            foreach (var r in shownList)
            {
                var recipe = r;
                var card = UIStyle.Plain(list, "Recipe_" + r.id, "", () => { openId = recipe.id; crafting.Book.Unseen.Remove(recipe.id); NewThings.Seen(recipe); Refresh(); }, 626f, 74f);
                card.targetGraphic.color = r == shown ? new Color(UIStyle.Chosen.r, UIStyle.Chosen.g, UIStyle.Chosen.b, 0.45f) : new Color(1f, 1f, 1f, 0.12f);
                var picture = Slot("Result", card.transform, 1f, Color.clear);
                picture.At(12f, 7f, 60f, 60f);
                Icon(picture, PictureOf(r), r.output, 0f);
                if (crafting.Book.Unseen.Contains(r.id))
                {
                    // a new idea: a small ember dot on the corner of its picture
                    var dot = UIFactory.Image("New", card.transform, new Color(1f, 0.55f, 0.2f, 1f), UIFactory.Circle);
                    dot.raycastTarget = false;
                    dot.At(4f, 4f, 12f, 12f);
                }
                if (NewThings.IsNew(r)) NewMark.Add(picture.transform, new Vector2(1f, 0f));
                var name = UIStyle.Heading(card.transform, r.Title, 24f, TextAlignmentOptions.MidlineLeft);
                name.color = can[r] ? UIStyle.Ink : UIStyle.Dim;
                name.overflowMode = TextOverflowModes.Ellipsis;
                name.At(92f, 7f, 510f, 60f);
                rows.Add(card.gameObject);
            }

            detail.parent.gameObject.SetActive(shown != null);
            if (shown != null) ShowDetail(shown, can[shown]);
        }

        // The skin on the right: what the chosen idea takes, and making it.
        private void ShowDetail(RecipeDefinition r, bool ready)
        {
            var inv = ctx.Bag.Inventory;
            var title = UIStyle.Heading(detail, r.Title, 30f, TextAlignmentOptions.Center);
            title.Size(624f, 44f);
            rows.Add(title.gameObject);

            var big = Slot("Big", detail, 1f, Color.clear);
            big.Size(624f, 130f);
            Icon(big, PictureOf(r), r.output, 0f);
            if (r.outputCount > 1) UIStyle.Words(big.transform, "x" + r.outputCount, 20f, UIStyle.Ink, TextAlignmentOptions.BottomRight).rectTransform.Stretch(3f);
            rows.Add(big.gameObject);

            var needs = UIStyle.Row(detail, 624f, 150f, 14f, TextAnchor.MiddleCenter);
            rows.Add(needs.gameObject);
            int count = r.ingredients.Count + r.tools.Count;
            float wide = Mathf.Min(140f, (624f - 14f * (count - 1)) / Mathf.Max(1, count));
            foreach (var ing in r.ingredients)
            {
                if (ing.item == null) continue;
                int have = ing.Held(inv);
                Need(needs, ing.item, ing.anySkin ? Loc.Get("craft.anyhide") : ItemKnowledge.Name(ing.item),
                    Loc.Format("craft.have", Mathf.Min(have, 99), ing.count), have >= ing.count ? UIStyle.Moss : UIStyle.Blood, wide);
            }
            // A tool is used, not used up.
            foreach (var t in r.tools)
                if (t != null) Need(needs, t, ItemKnowledge.Name(t), Loc.Get("craft.tool"), inv.Has(t) ? UIStyle.Moss : UIStyle.Blood, wide);

            var act = UIStyle.Row(detail, 624f, 70f, 20f, TextAnchor.MiddleCenter);
            rows.Add(act.gameObject);
            var recipe = r;
            if (!r.IsStructure)
            {
                var stepper = AmountStepper.Create(act, n => amounts[recipe.id] = n);
                stepper.Size(AmountStepper.Width / UIStyle.K, 44f);
                amounts.TryGetValue(r.id, out int chosen);
                stepper.Show(chosen, crafting.MaxCraftable(r), r.outputCount);
            }
            var make = UIStyle.Go(act, "Make", Loc.Get("craft.hold"), null, 280f);
            make.interactable = ready && !crafting.IsCrafting;
            var track = UIFactory.Rect("Track", make.transform);
            track.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-70f, 6f));
            var fill = UIFactory.Image("Fill", track, UIStyle.Chosen);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            make.gameObject.AddComponent<UIHold>().Init(make, fill.rectTransform, () => Make(recipe));
            if (!ready)
            {
                var missing = UIStyle.Words(detail, Loc.Get("craft.missing"), 18f, UIStyle.Dim, TextAlignmentOptions.Center);
                missing.Size(624f, 30f);
                rows.Add(missing.gameObject);
            }
        }

        private void Need(Transform row, ItemDefinition item, string name, string have, Color color, float wide)
        {
            var box = UIStyle.Stack(UIFactory.Rect("Need_" + item.id, row).Size(wide, 150f), 2f, TextAnchor.UpperCenter);
            var picture = Slot("Picture", box, 1f, Color.clear);
            picture.Size(wide, 86f);
            Icon(picture, item.icon, item, 0f);
            var label = UIStyle.Words(box, name, 16f, UIStyle.Ink, TextAlignmentOptions.Center);
            label.Size(wide, 40f);
            label.enableAutoSizing = true;
            label.fontSizeMax = 16f * UIStyle.K;
            label.fontSizeMin = 11f;
            UIStyle.Words(box, have, 16f, color, TextAlignmentOptions.Center).Size(wide, 22f);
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

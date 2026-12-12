using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Ideas (C): one card per recipe that has come to mind. The card shows what it makes, each thing it
    /// needs as a picture with have/need (red when short), and a Make button.</summary>
    public class CraftingPanel : MonoBehaviour
    {
        private const float CardWidth = 900f, CardHeight = 116f, ChipSize = 60f;
        private static readonly Color Short = new Color(0.95f, 0.38f, 0.3f, 1f);

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private RectTransform list, panel;
        private TextMeshProUGUI empty;
        private readonly List<GameObject> rows = new List<GameObject>();
        private System.Action closePanel;
        private readonly Dictionary<string, int> amounts = new Dictionary<string, int>(); // chosen per recipe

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

            // Scroll view: more recipes than fit in the panel (mouse wheel / drag).
            var viewport = UIFactory.Rect("Viewport", pr);
            // Stretches with the panel: the list uses all of the window, which grows to fill the screen.
            viewport.anchorMin = new Vector2(0.5f, 0f); viewport.anchorMax = new Vector2(0.5f, 1f); viewport.pivot = new Vector2(0.5f, 1f);
            viewport.anchoredPosition = new Vector2(0f, -100f); viewport.sizeDelta = new Vector2(CardWidth + 24f, -130f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear; // catches the wheel between cards
            list = UIFactory.Rect("List", viewport);
            list.anchorMin = new Vector2(0.5f, 1f); list.anchorMax = new Vector2(0.5f, 1f); list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero; list.sizeDelta = new Vector2(CardWidth, 0f);
            UIFactory.VerticalList(list, 12f, TextAnchor.UpperCenter);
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
            Refresh();
        }

        private void OnDisable()
        {
            GameEvents.OnInventoryChanged -= Refresh;
            GameEvents.OnRecipeLearned -= OnRecipeLearned;
        }

        private void OnRecipeLearned(string id) => Refresh();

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
            var known = crafting.Book.Known.FindAll(r => !r.IsInsight);
            empty.enabled = known.Count == 0;
            // The window grows with the number of ideas instead of leaving an empty floor.
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, Mathf.Clamp(130f + known.Count * (CardHeight + 12f), 320f, 940f));
            var inv = ctx.Bag.Inventory;
            foreach (var r in known)
            {
                if (r == null) continue;
                bool can = crafting.CanCraft(r);
                var card = UIFactory.Image("Recipe_" + r.id, list, can ? Color.white : new Color(0.8f, 0.8f, 0.8f, 0.8f), UIFactory.SlotFrame);
                card.rectTransform.sizeDelta = new Vector2(CardWidth, CardHeight);
                var cr = card.rectTransform;

                // What it makes.
                var result = Slot("Result", cr, 88f, can ? new Color(1f, 0.75f, 0.5f, 1f) : Color.white);
                result.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(88f, 88f));
                // An insight makes nothing: it shows the thing it is about.
                var shown = r.IsInsight && r.ingredients.Count > 0 ? r.ingredients[0].item : r.output;
                var outSprite = r.Picture != null ? r.Picture : r.IsStructure ? HudIcons.Flame(false) : null;
                Icon(result, outSprite, shown, r.IsStructure && r.icon == null ? 18f : 8f);
                if (r.outputCount > 1)
                {
                    var oc = UIFactory.Text("Count", result.rectTransform, "×" + r.outputCount, 18f, UIFactory.Ink, TextAlignmentOptions.BottomRight);
                    oc.rectTransform.Stretch(6f);
                }

                var name = UIFactory.Text("Name", cr, r.displayName, 28f, can ? UIFactory.Ink : UIFactory.InkDim, TextAlignmentOptions.TopLeft);
                name.fontStyle = FontStyles.SmallCaps;
                name.characterSpacing = 2f;
                name.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120f, -10f), new Vector2(520f, 34f));

                if (r.IsInsight)
                {
                    var thought = UIFactory.Text("Thought", cr, r.idea, 20f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
                    thought.fontStyle = FontStyles.Italic;
                    thought.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(120f, 10f), new Vector2(750f, ChipSize));
                    rows.Add(card.gameObject);
                    continue;
                }

                // What it needs: one picture each, have/need under it.
                var needs = UIFactory.Rect("Needs", cr);
                needs.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(120f, 10f), new Vector2(560f, ChipSize));
                UIFactory.HorizontalList(needs, 10f, TextAnchor.MiddleLeft);
                foreach (var ing in r.ingredients)
                {
                    if (ing.item == null) continue;
                    int have = inv.Count(ing.item);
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

                var recipe = r;
                var b = UIFactory.Button("Make", cr, Loc.Get("hud.craft"), () => Make(recipe), 140f, 56f, 24f);
                ((RectTransform)b.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(140f, 56f));
                if (!r.IsStructure)
                {
                    var stepper = AmountStepper.Create(cr, n => amounts[recipe.id] = n);
                    ((RectTransform)stepper.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-170f, 0f), new Vector2(AmountStepper.Width, 44f));
                    amounts.TryGetValue(r.id, out int chosen);
                    stepper.Show(chosen, crafting.MaxCraftable(r), r.outputCount);
                }
                b.interactable = can && !crafting.IsCrafting;
                rows.Add(card.gameObject);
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

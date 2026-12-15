using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>
    /// The brewing screen (#28): what from the bag goes into the cup, up to three, in order. The same herb twice makes
    /// it stronger; what each does shows once you have drunk it in a tea, "?" until then.
    /// </summary>
    public class BrewPanel : MonoBehaviour
    {
        private const float Cell = 104f;

        private RectTransform grid, cupRow;
        private TextMeshProUGUI effects, cupTitle;
        private Button brew;
        private Action<List<string>> done;
        private readonly List<string> chosen = new List<string>();
        private List<string> available = new List<string>();
        private int max = 3;

        public bool Showing => gameObject.activeSelf;

        public static BrewPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("BrewPanel", parent);
            root.Stretch();
            var panel = root.gameObject.AddComponent<BrewPanel>();
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            var frame = UIFactory.Panel("BrewFrame", root, new Vector2(720f, 760f), Loc.Get("brew.title"));
            var hint = UIFactory.Text("Hint", frame, Loc.Get("brew.hint"), 16f, UIFactory.InkDim);
            hint.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(-60f, 44f));

            cupTitle = UIFactory.Text("CupTitle", frame, "", 20f, UIFactory.Ember);
            cupTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(0f, 28f));
            cupRow = UIFactory.Rect("Cup", frame);
            cupRow.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -162f), new Vector2(3 * (Cell + 16f), Cell));
            UIFactory.HorizontalList(cupRow, 16f);

            effects = UIFactory.Text("Effects", frame, "", 17f, UIFactory.Ink, TextAlignmentOptions.Top);
            effects.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(-60f, 70f));

            var label = UIFactory.Text("BagLabel", frame, Loc.Get("brew.bag"), 16f, UIFactory.InkDim);
            label.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -356f), new Vector2(0f, 24f));
            grid = UIFactory.Rect("Bag", frame);
            grid.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -386f), new Vector2(640f, 270f));
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(Cell, Cell);
            g.spacing = new Vector2(8f, 8f);
            g.childAlignment = TextAnchor.UpperCenter;

            var buttons = UIFactory.Rect("Buttons", frame);
            buttons.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(0f, 56f));
            UIFactory.HorizontalList(buttons, 20f);
            brew = UIFactory.Button("Brew", buttons, Loc.Get("brew.brew"), () => Close(true), 220f, 52f, 24f);
            UIFactory.Button("Cancel", buttons, Loc.Get("brew.cancel"), () => Close(false), 170f, 52f, 24f);
        }

        public void Open(List<string> ids, int maxIngredients, Action<List<string>> onBrew)
        {
            available = ids ?? new List<string>();
            max = Mathf.Max(1, maxIngredients);
            done = onBrew;
            chosen.Clear();
            Refresh();
            gameObject.SetActive(true);
        }

        public void Close(bool go)
        {
            var callback = done;
            done = null;
            gameObject.SetActive(false);
            if (go) callback?.Invoke(new List<string>(chosen));
        }

        private static ItemDefinition Item(string id) => PlayerContext.Local != null ? PlayerContext.Local.Bag.Database.Get(id) : null;

        private int Left(string id)
        {
            var item = Item(id);
            int have = item != null ? PlayerContext.Local.Bag.Inventory.Count(item) : 0;
            foreach (var c in chosen) if (c == id) have--;
            return have;
        }

        private void Refresh()
        {
            foreach (Transform t in cupRow) Destroy(t.gameObject);
            foreach (Transform t in grid) Destroy(t.gameObject);
            for (int i = 0; i < max; i++)
            {
                int index = i;
                string id = i < chosen.Count ? chosen[i] : null;
                Slot(cupRow, id, id != null ? "" : (i + 1).ToString(), () => { if (index < chosen.Count) { chosen.RemoveAt(index); Refresh(); } });
            }
            foreach (var id in available)
            {
                string key = id;
                int left = Left(id);
                var b = Slot(grid, id, "×" + left, () => { if (chosen.Count < max && Left(key) > 0) { chosen.Add(key); Refresh(); } });
                b.interactable = left > 0 && chosen.Count < max;
            }
            if (available.Count == 0)
            {
                var none = UIFactory.Text("None", grid, Loc.Get("brew.none"), 17f, UIFactory.InkDim);
                none.rectTransform.sizeDelta = new Vector2(Cell * 5f, Cell);
            }
            cupTitle.text = chosen.Count == 0 ? Loc.Get("brew.water") : Name();
            effects.text = Describe();
            brew.SetLabel(Loc.Get(chosen.Count == 0 ? "brew.heat" : "brew.brew"));
        }

        private string Name()
        {
            var probe = new ItemStack(null, 1, 0) { cup = new CupState { filled = true, contents = TeaModel.Join(chosen) } };
            var cupItem = ScriptableObject.CreateInstance<ItemDefinition>();
            cupItem.isCup = true;
            probe.item = cupItem;
            string n = TeaModel.Name(probe);
            Destroy(cupItem);
            return n;
        }

        /// <summary>One line per herb in the cup: what it does, or "?" if never drunk in a tea.</summary>
        private string Describe()
        {
            var s = TeaSettings.Current;
            if (s == null || chosen.Count == 0) return Loc.Get("brew.fx.water");
            var lines = new List<string>();
            var seen = new HashSet<string>();
            foreach (var id in chosen)
            {
                if (!seen.Add(id)) continue;
                var ing = s.Find(id);
                if (ing == null) continue;
                string name = ItemKnowledge.Name(ing.item);
                lines.Add(ItemKnowledge.IsKnown(ing.item) && ItemKnowledge.Known.Contains(PlayerCups.TeaKnowledgeId(id))
                    ? $"{name}: {Effects(ing)}" : $"{name}: ?");
            }
            return string.Join("\n", lines);
        }

        private static string Effects(TeaIngredient i)
        {
            var parts = new List<string>();
            if (i.keepsPoison && i.item.Poisonous) parts.Add(Loc.Get(i.item.vision ? "brew.fx.vision" : "brew.fx.poison"));
            if (i.treatsWounds) parts.Add(Loc.Get("brew.fx.wounds"));
            if (i.curesInfection) parts.Add(Loc.Get("brew.fx.fever"));
            if (i.stomachHours > 0f) parts.Add(Loc.Get("brew.fx.stomach"));
            if (i.health > 0f) parts.Add(Loc.Get("brew.fx.health"));
            if (i.hunger > 0f) parts.Add(Loc.Get("brew.fx.hunger"));
            if (i.thirst > 0f) parts.Add(Loc.Get("brew.fx.thirst"));
            if (i.rest > 0f) parts.Add(Loc.Get("brew.fx.rest"));
            if (i.stamina > 0f) parts.Add(Loc.Get("brew.fx.stamina"));
            if (i.warmth > 0f) parts.Add(Loc.Get("brew.fx.warmth"));
            if (i.bitterAfterMinutes > 0f) parts.Add(Loc.Get("brew.fx.bitter"));
            return parts.Count > 0 ? string.Join(", ", parts) : Loc.Get("brew.fx.taste");
        }

        private Button Slot(Transform parent, string id, string corner, Action onClick)
        {
            var b = UIFactory.Button("Slot", parent, "", onClick, Cell, Cell, 14f);
            var item = id != null ? Item(id) : null;
            if (item != null)
            {
                var icon = UIFactory.Image("Icon", b.transform, item.icon != null ? Color.white : item.iconColor, item.icon);
                icon.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), Vector2.one * 60f);
                icon.preserveAspect = true;
                var n = UIFactory.Text("Name", b.transform, HUD.ShortName(ItemKnowledge.Name(item)), 13f, UIFactory.Ink);
                n.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(-6f, 20f));
            }
            var c = UIFactory.Text("Corner", b.transform, corner, 14f, UIFactory.InkDim, TextAlignmentOptions.TopRight);
            c.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-8f, -4f), new Vector2(0f, 20f));
            return b;
        }
    }
}

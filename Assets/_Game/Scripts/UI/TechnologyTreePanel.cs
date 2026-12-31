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
    /// What you have found out: a search box, subject tabs, every technology in an A-Z list and the chosen one on the right.
    /// It only shows the player's knowledge; it does not change discovery rules.
    /// </summary>
    public class TechnologyTreePanel : MonoBehaviour
    {
        // shortcut: the subjects are listed here; a recipe not named shows only under "All". Move to RecipeDefinition if they grow.
        private static readonly (string key, string ids)[] Subjects =
        {
            ("tree.lane.fire", "campfire cooking smoking_rack ember_carrier torch fire_drill bark_cup mud_cup_wet"),
            ("tree.lane.stone", "sharp_stone flint_blade stone_knife stone_axe string rope digging_stick antler_pick basket"),
            ("tree.lane.hunt", "spear stone_spear bow arrow snare pit_trap bone_hook fishing_rod"),
            ("tree.lane.body", "bone_awl bone_needle fur_coat double_fur_coat hide_tunic hide_hat splint"),
            ("tree.lane.camp", "lean_to hide_tent hide_cover fur_bed stone_seat cairn tribe_store tribe_fire"),
        };
        private static readonly Color Ready = new Color(1f, 0.76f, 0.4f), Unknown = new Color(1f, 1f, 1f, 0.19f);

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private System.Action closePanel;
        private RectTransform list, detail;
        private TextMeshProUGUI count;
        private TMP_InputField search;
        private System.Action paintTabs;
        private int subject; // 0 = all
        private RecipeDefinition selected;
        private Button makeButton;
        private AmountStepper amount;
        private readonly Dictionary<string, Button> tiles = new Dictionary<string, Button>();

        public bool Typing => search != null && search.isFocused && gameObject.activeSelf;

        public static TechnologyTreePanel Create(Transform parent, System.Action close)
        {
            var root = UIFactory.Rect("TechnologyTree", parent).Stretch();
            UIStyle.ShadeFull(root);
            var panel = root.gameObject.AddComponent<TechnologyTreePanel>();
            panel.closePanel = close;
            panel.Build(UIStyle.Stage(root));
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform stage)
        {
            UIStyle.Head(stage, Loc.Get("tree.title"));
            count = UIStyle.Words(stage, "", 19f, UIStyle.Dim).At(820f, 62f, 440f, 30f);
            UIStyle.Plain(stage, "Close", Loc.Get("ui.close"), () => closePanel?.Invoke(), 140f).At(1396f, 48f, 140f, 44f);
            search = UIStyle.Input(stage, "Search", Loc.Get("tree.search"), 1032f, 56f);
            search.At(48f, 120f, 1032f, 56f);
            search.characterLimit = 24;
            search.onValueChanged.AddListener(_ => Fill());
            var tabs = UIStyle.Box("Tabs", stage, 48f, 196f, 1032f, 44f);
            UIFactory.HorizontalList(tabs, 8f * UIStyle.K, TextAnchor.MiddleLeft);
            var names = Subjects.Select(s => Loc.Get(s.key)).Prepend(Loc.Get("tree.all")).ToArray();
            paintTabs = UIStyle.Choice(tabs, "Tab", names, () => subject, i => { subject = i; search.SetTextWithoutNotify(""); Fill(); }, 165f);
            list = UIStyle.Scroll(stage, 48f, 260f, 1044f, 610f, 6f);
            detail = UIStyle.Stack(UIStyle.Box("Detail", stage, 1130f, 120f, 420f, 760f), 8f, TextAnchor.UpperCenter);
        }

        private void OnEnable()
        {
            ctx = PlayerContext.Local;
            crafting = ctx != null ? ctx.GetComponent<CraftingSystem>() : null;
            GameEvents.OnRecipeLearned += OnRecipeLearned;
            GameEvents.OnInventoryChanged += ShowDetail;
            if (search == null) return;
            search.SetTextWithoutNotify("");
            subject = 0;
            paintTabs();
            Fill();
        }

        private void OnDisable()
        {
            GameEvents.OnRecipeLearned -= OnRecipeLearned;
            GameEvents.OnInventoryChanged -= ShowDetail;
        }

        private void OnRecipeLearned(string id) => Fill();

        private IEnumerable<RecipeDefinition> All =>
            ctx.Bag.Database.recipes.Where(r => r != null && !string.IsNullOrWhiteSpace(r.id));

        private static Sprite PictureOf(RecipeDefinition r) => r.Picture != null ? r.Picture : r.IsStructure ? HudIcons.Flame(false) : null;

        private Color Dot(RecipeDefinition r) =>
            crafting.Book.IsKnown(r) ? UIStyle.Moss : crafting.Book.CanDiscover(r) ? Ready : Unknown;

        /// <summary>The list: what the tab and the search leave, A to Z, three in a row.</summary>
        private void Fill()
        {
            if (crafting == null || ctx.Bag.Database == null) return;
            foreach (Transform child in list) Destroy(child.gameObject);
            tiles.Clear();
            count.text = Loc.Format("tree.progress", All.Count(crafting.Book.IsKnown), All.Count());

            var wanted = subject == 0 ? null : new HashSet<string>(Subjects[subject - 1].ids.Split(' '));
            string find = search.text.Trim();
            var shown = All.Where(r => (wanted == null || wanted.Contains(r.id))
                    && r.Title.IndexOf(find, System.StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderBy(r => r.Title, System.StringComparer.CurrentCulture).ToList();

            RectTransform row = null;
            for (int i = 0; i < shown.Count; i++)
            {
                if (i % 3 == 0) row = UIStyle.Row(list, 1044f, 42f);
                Tile(row, shown[i]);
            }
            if (selected == null || !shown.Contains(selected) && shown.Count > 0)
                selected = shown.FirstOrDefault(crafting.Book.IsKnown) ?? shown.FirstOrDefault();
            ShowDetail();
        }

        private void Tile(Transform row, RecipeDefinition r)
        {
            var b = UIStyle.Plain(row, "Node_" + r.id, r.Title, () => { selected = r; ShowDetail(); }, 336f, 42f, 19f);
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.offsetMin = new Vector2(52f * UIStyle.K, 0f);
            label.rectTransform.offsetMax = new Vector2(-32f * UIStyle.K, 0f);
            if (!crafting.Book.IsKnown(r) && !crafting.Book.CanDiscover(r)) label.color = UIStyle.Dim;
            var sprite = PictureOf(r);
            if (sprite != null) UIFactory.Image("Icon", b.transform, Color.white, sprite).At(10f, 5f, 32f, 32f).preserveAspect = true;
            UIFactory.Image("Dot", b.transform, Dot(r), UIFactory.Circle).At(312f, 15f, 12f, 12f);
            tiles[r.id] = b;
        }

        private void ShowDetail()
        {
            if (detail == null || crafting == null) return;
            int chosenAmount = amount != null ? amount.Value : 1;
            foreach (Transform child in detail) Destroy(child.gameObject);
            makeButton = null;
            amount = null;
            foreach (var pair in tiles) pair.Value.targetGraphic.color = selected != null && pair.Key == selected.id
                ? new Color(UIFactory.Ember.r, UIFactory.Ember.g, UIFactory.Ember.b, 0.8f) : new Color(1f, 1f, 1f, 0.2f);
            var r = selected;
            if (r == null) return;
            bool known = crafting.Book.IsKnown(r), ready = !known && crafting.Book.CanDiscover(r);

            var sprite = PictureOf(r);
            if (sprite != null) UIFactory.Image("Picture", detail, Color.white, sprite).Size(420f, 140f).preserveAspect = true;
            UIStyle.Heading(detail, r.Title, 36f, TextAlignmentOptions.Center).Size(420f, 48f);
            UIStyle.Words(detail, Loc.Get(known ? "tree.known" : ready ? "tree.ready" : "tree.locked"), 20f,
                known ? UIStyle.Moss : ready ? Ready : UIStyle.Dim, TextAlignmentOptions.Center).Size(420f, 28f);
            string idea = !string.IsNullOrWhiteSpace(r.idea) ? r.IdeaText
                : Loc.Get(r.IsStructure ? "tree.description.structure" : r.IsInsight ? "tree.description.insight" : "tree.description.recipe");
            Line(idea, UIStyle.Ink);

            var needs = r.ingredients.Where(i => i.item != null)
                .Select(i => (sprite: i.item.icon, text: i.count + " × " + (i.anySkin ? Loc.Get("craft.anyhide") : ItemKnowledge.Name(i.item)))).ToList();
            if (needs.Count > 0)
            {
                var row = UIStyle.Row(detail, 420f, 106f, 8f, TextAnchor.UpperCenter);
                float wide = Mathf.Min(120f, (420f - 8f * (needs.Count - 1)) / needs.Count);
                foreach (var need in needs)
                {
                    var box = UIStyle.Stack(UIFactory.Rect("Need", row).Size(wide, 106f), 2f, TextAnchor.UpperCenter);
                    if (need.sprite != null) UIFactory.Image("Icon", box, Color.white, need.sprite).Size(wide, 60f).preserveAspect = true;
                    UIStyle.Words(box, need.text, 16f, UIStyle.Ink, TextAlignmentOptions.Center).Size(wide, 44f);
                }
            }

            string Name(string id) => All.FirstOrDefault(x => x.id == id)?.Title ?? id;
            if (r.prerequisites != null && r.prerequisites.Count > 0)
                Line(Loc.Format("tree.first", string.Join(", ", r.prerequisites.Select(Name))), UIStyle.Dim);
            var opens = All.Where(x => x.prerequisites != null && x.prerequisites.Contains(r.id)).Select(x => x.Title).ToList();
            if (opens.Count > 0) Line(Loc.Format("tree.opens", string.Join(", ", opens)), UIStyle.Dim);
            if (ready && r.cues != null && r.cues.Count > 0)
                Line(Loc.Format("tree.clues", string.Join(", ", r.cues.Select(c => Readable(c.type)).Distinct())), UIStyle.Dim);

            if (!known || r.IsInsight) return;
            var act = UIStyle.Row(detail, 420f, 70f, 16f, TextAnchor.MiddleCenter);
            if (!r.IsStructure)
            {
                amount = AmountStepper.Create(act, null);
                amount.Size(AmountStepper.Width / UIStyle.K, 44f);
                amount.Show(chosenAmount, crafting.MaxCraftable(r), r.outputCount);
            }
            makeButton = UIStyle.Go(act, "Make", Loc.Get("hud.craft"), MakeSelected, 200f);
            makeButton.interactable = !crafting.IsCrafting && crafting.CanCraft(r);
        }

        private void Line(string text, Color color)
        {
            var t = UIStyle.Words(detail, text, 18f, color, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.Normal;
            // the column does not size its children, so a wrapped text needs its own height
            float wide = 420f * UIStyle.K;
            t.rectTransform.sizeDelta = new Vector2(wide, t.GetPreferredValues(text, wide, 0f).y);
        }

        /// <summary>"StoneInHand" as "stone in hand".</summary>
        private static string Readable(CueType cue) =>
            string.Concat(cue.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString())).ToLowerInvariant();

        private void MakeSelected()
        {
            var r = selected;
            if (r == null || crafting.IsCrafting || !crafting.CanCraft(r) || r.IsInsight) return;
            crafting.Begin(r, amount != null ? amount.Value : 1);
            closePanel?.Invoke();
        }
    }
}

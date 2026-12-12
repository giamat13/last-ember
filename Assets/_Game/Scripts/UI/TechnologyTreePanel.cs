using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>
    /// A connected, pannable technology tree. Recipe prerequisites define both progression and layout.
    /// This view only presents the player's knowledge; it does not change discovery rules.
    /// </summary>
    public class TechnologyTreePanel : MonoBehaviour
    {
        private const float NodeWidth = 270f;
        private const float NodeHeight = 94f;
        private const float ColumnSpacing = 350f;
        private const float RowSpacing = 122f;
        private const float LeftMargin = 64f;
        private const float TopMargin = 76f;

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private System.Action closePanel;
        private Button makeButton;
        private AmountStepper amount;
        private RecipeDefinition amountFor;
        private RecipeDefinition selectedRecipe;
        private RectTransform panel, viewport, content, details;
        private TechnologyTreePanZoom panZoom;
        private TMPro.TextMeshProUGUI hint;
        private TextMeshProUGUI progressLabel;
        private RectTransform progressFill;
        private Image detailIcon;
        private TextMeshProUGUI detailTitle, detailStatus, detailDescription;
        private TextMeshProUGUI detailRequirements, detailClues;
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly Dictionary<string, RecipeDefinition> byId = new Dictionary<string, RecipeDefinition>();
        private readonly Dictionary<string, Vector2> nodeTops = new Dictionary<string, Vector2>();
        private readonly Dictionary<string, Image> nodeFrames = new Dictionary<string, Image>();
        private readonly Dictionary<string, Image> nodeAccents = new Dictionary<string, Image>();
        private readonly Dictionary<string, Color> nodeBaseColors = new Dictionary<string, Color>();
        private string selectedId;

        public static TechnologyTreePanel Create(Transform parent, System.Action close)
        {
            var root = UIFactory.Rect("TechnologyTree", parent).Stretch();
            var shade = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.72f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;

            var tree = root.gameObject.AddComponent<TechnologyTreePanel>();
            tree.closePanel = close;
            tree.Build(root);
            root.gameObject.SetActive(false);
            return tree;
        }

        private void Build(RectTransform root)
        {
            panel = UIFactory.Panel("Frame", root, new Vector2(1680f, 960f), Loc.Get("tree.title"));
            UIFactory.Button("Close", panel, Loc.Get("ui.close"),
                () => closePanel?.Invoke(), 116f, 36f, 16f)
                .GetComponent<RectTransform>().Anchor(
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-24f, -22f), new Vector2(116f, 36f));

            var subtitle = UIFactory.Text("Subtitle", panel, Loc.Get("tree.subtitle"), 17f,
                UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            subtitle.rectTransform.Anchor(new Vector2(0.035f, 1f), new Vector2(0.70f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, -78f), new Vector2(0f, 28f));

            progressLabel = UIFactory.Text("ProgressLabel", panel, "", 15f,
                UIFactory.Ink, TextAlignmentOptions.TopRight);
            progressLabel.characterSpacing = 1.2f;
            progressLabel.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-176f, -25f), new Vector2(220f, 24f));

            var progressTrack = UIFactory.Image("ProgressTrack", panel,
                new Color(1f, 1f, 1f, 0.1f), UIFactory.SlotFrame);
            progressTrack.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-176f, -53f), new Vector2(220f, 7f));
            var fill = UIFactory.Image("ProgressFill", progressTrack.rectTransform, UIFactory.Ember);
            progressFill = fill.rectTransform;
            progressFill.anchorMin = new Vector2(0f, 0f);
            progressFill.anchorMax = new Vector2(0f, 1f);
            progressFill.offsetMin = Vector2.zero;
            progressFill.offsetMax = Vector2.zero;

            BuildLegend();

            var viewportImage = UIFactory.Image("Viewport", panel,
                new Color(0.035f, 0.03f, 0.025f, 0.76f), UIFactory.PanelFrame);
            viewport = viewportImage.rectTransform;
            viewport.Anchor(new Vector2(0.035f, 0.16f), new Vector2(0.735f, 0.84f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            viewportImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            content = UIFactory.Rect("TreeContent", viewport);
            content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = new Vector2(32f, -28f);
            content.sizeDelta = new Vector2(1200f, 800f);
            panZoom = viewport.gameObject.AddComponent<TechnologyTreePanZoom>();
            panZoom.Initialize(content);

            var centerButton = UIFactory.Button("CenterView", panel,
                Loc.Get("tree.center"), () => panZoom?.ResetView(), 132f, 38f, 15f);
            ((RectTransform)centerButton.transform).Anchor(
                new Vector2(0.735f, 0.84f), new Vector2(0.735f, 0.84f),
                new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(132f, 38f));

            details = UIFactory.Image("Details", panel, Color.white, UIFactory.SlotFrame).rectTransform;
            details.Anchor(new Vector2(0.755f, 0.16f), new Vector2(0.965f, 0.84f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            detailIcon = UIFactory.Image("DetailIcon", details, Color.clear);
            detailIcon.preserveAspect = true;
            detailIcon.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(22f, -24f), new Vector2(76f, 76f));

            detailTitle = UIFactory.Text("DetailTitle", details, "", 23f,
                UIFactory.Ink, TextAlignmentOptions.TopLeft);
            detailTitle.fontStyle = FontStyles.SmallCaps;
            detailTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(112f, -27f), new Vector2(-132f, 42f));

            detailStatus = UIFactory.Text("DetailStatus", details, "", 13f,
                UIFactory.Ember, TextAlignmentOptions.TopLeft);
            detailStatus.characterSpacing = 1.1f;
            detailStatus.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(112f, -66f), new Vector2(-132f, 24f));

            var separator = UIFactory.Image("DetailDivider", details,
                new Color(1f, 0.57f, 0.25f, 0.55f), UIFactory.Divider);
            separator.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(-40f, 2f));

            var descriptionLabel = UIFactory.Text("DescriptionLabel", details,
                Loc.Get("tree.detail.about"), 13f, UIFactory.Ember, TextAlignmentOptions.TopLeft);
            descriptionLabel.characterSpacing = 1.5f;
            descriptionLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(22f, -136f), new Vector2(-44f, 20f));

            detailDescription = UIFactory.Text("Description", details, "", 16f,
                UIFactory.Ink, TextAlignmentOptions.TopLeft);
            detailDescription.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(22f, -160f), new Vector2(-44f, 92f));

            var requirementsLabel = UIFactory.Text("RequirementsLabel", details,
                Loc.Get("tree.detail.requirements"), 13f, UIFactory.Ember, TextAlignmentOptions.TopLeft);
            requirementsLabel.characterSpacing = 1.5f;
            requirementsLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(22f, -270f), new Vector2(-44f, 20f));

            detailRequirements = UIFactory.Text("Requirements", details, "", 15f,
                UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            detailRequirements.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(22f, -294f), new Vector2(-44f, 82f));

            var cluesLabel = UIFactory.Text("CluesLabel", details,
                Loc.Get("tree.detail.discovery"), 13f, UIFactory.Ember, TextAlignmentOptions.TopLeft);
            cluesLabel.characterSpacing = 1.5f;
            cluesLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(22f, -396f), new Vector2(-44f, 20f));

            detailClues = UIFactory.Text("Clues", details, "", 15f,
                UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            detailClues.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(22f, -420f), new Vector2(-44f, 74f));

            makeButton = UIFactory.Button("Make", details, Loc.Get("hud.craft"),
                MakeSelected, 190f, 54f, 22f);
            ((RectTransform)makeButton.transform).Anchor(
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(-44f, 54f));
            makeButton.gameObject.SetActive(false);
            // the amount sits to the left of the button, in the room it gives up
            const float room = AmountStepper.Width + 12f;
            var make = (RectTransform)makeButton.transform;
            make.anchoredPosition = new Vector2(room * 0.5f, 22f); make.sizeDelta = new Vector2(-44f - room, 54f);
            amount = AmountStepper.Create(details, null);
            ((RectTransform)amount.transform).Anchor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(22f, 27f), new Vector2(AmountStepper.Width, 44f));
            amount.gameObject.SetActive(false);

            hint = UIFactory.Text("Hint", panel, Loc.Get("tree.hint"), 14f,
                UIFactory.InkDim, TextAlignmentOptions.Bottom);
            hint.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(-80f, 18f));

            Select(null);
        }

        private void BuildLegend()
        {
            AddLegendItem("Discovered", Loc.Get("tree.known"),
                new Color(0.9f, 0.55f, 0.25f, 1f), 56f);
            AddLegendItem("Available", Loc.Get("tree.ready"),
                new Color(0.73f, 0.61f, 0.39f, 1f), 225f);
            AddLegendItem("Locked", Loc.Get("tree.locked"),
                new Color(0.35f, 0.34f, 0.31f, 1f), 400f);
        }

        private void AddLegendItem(string name, string label, Color color, float x)
        {
            var dot = UIFactory.Image(name + "Dot", panel, color, UIFactory.Circle);
            dot.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(x, -112f), new Vector2(12f, 12f));

            var text = UIFactory.Text(name + "Legend", panel, label, 13f,
                UIFactory.InkDim, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(x + 19f, -108f), new Vector2(138f, 20f));
        }

        private void OnEnable()
        {
            if (hint != null) hint.text = Loc.Get("tree.hint"); // follows the device in use
            ctx = PlayerContext.Local;
            crafting = ctx != null ? ctx.GetComponent<CraftingSystem>() : null;
            GameEvents.OnRecipeLearned += OnRecipeLearned;
            GameEvents.OnInventoryChanged += OnInventoryChanged;
            Refresh();
            panZoom?.ResetView();
        }

        private void OnDisable()
        {
            GameEvents.OnRecipeLearned -= OnRecipeLearned;
            GameEvents.OnInventoryChanged -= OnInventoryChanged;
        }

        private void OnRecipeLearned(string id) => Refresh();

        private void OnInventoryChanged()
        {
            if (selectedRecipe != null) UpdateMakeButton(selectedRecipe);
        }

        private void Refresh()
        {
            if (crafting == null)
            {
                ctx = PlayerContext.Local;
                crafting = ctx != null ? ctx.GetComponent<CraftingSystem>() : null;
            }
            if (crafting == null || content == null || ctx == null || ctx.Bag.Database == null) return;

            byId.Clear();
            foreach (var recipe in ctx.Bag.Database.recipes)
                if (recipe != null && !string.IsNullOrWhiteSpace(recipe.id))
                    byId[recipe.id] = recipe;

            BuildTree();
            if (!string.IsNullOrEmpty(selectedId) && byId.TryGetValue(selectedId, out var selected))
                Select(selected);
            else
            {
                RecipeDefinition first = null;
                foreach (var recipe in ctx.Bag.Database.recipes)
                {
                    if (recipe == null) continue;
                    if (first == null || crafting.Book.IsKnown(recipe) || crafting.Book.CanDiscover(recipe))
                    {
                        first = recipe;
                        if (crafting.Book.IsKnown(recipe)) break;
                    }
                }
                Select(first);
            }
        }

        private int Depth(RecipeDefinition recipe, Dictionary<string, int> cache, HashSet<string> visiting)
        {
            if (cache.TryGetValue(recipe.id, out int cached)) return cached;
            if (!visiting.Add(recipe.id)) return 0;

            int depth = 0;
            if (recipe.prerequisites != null)
            {
                foreach (var prerequisite in recipe.prerequisites)
                {
                    if (byId.TryGetValue(prerequisite, out var parent))
                        depth = Mathf.Max(depth, Depth(parent, cache, visiting) + 1);
                    else
                        depth = Mathf.Max(depth, 1);
                }
            }

            visiting.Remove(recipe.id);
            cache[recipe.id] = depth;
            return depth;
        }

        private void BuildTree()
        {
            foreach (var go in spawned) Destroy(go);
            spawned.Clear();
            nodeTops.Clear();
            nodeFrames.Clear();
            nodeAccents.Clear();
            nodeBaseColors.Clear();

            var recipes = byId.Values
                .OrderBy(r => r.tier)
                .ThenBy(r => r.displayName, System.StringComparer.Ordinal)
                .ToList();

            var depths = new Dictionary<string, int>();
            foreach (var recipe in recipes)
                Depth(recipe, depths, new HashSet<string>());

            var children = new Dictionary<string, List<RecipeDefinition>>();
            var roots = new List<RecipeDefinition>();
            foreach (var recipe in recipes)
                children[recipe.id] = new List<RecipeDefinition>();

            foreach (var recipe in recipes)
            {
                RecipeDefinition primaryParent = null;
                if (recipe.prerequisites != null)
                {
                    foreach (var prerequisite in recipe.prerequisites)
                    {
                        if (!byId.TryGetValue(prerequisite, out var candidate)) continue;
                        if (primaryParent == null || depths[candidate.id] > depths[primaryParent.id] ||
                            (depths[candidate.id] == depths[primaryParent.id] &&
                             string.CompareOrdinal(candidate.id, primaryParent.id) < 0))
                            primaryParent = candidate;
                    }
                }

                if (primaryParent == null) roots.Add(recipe);
                else children[primaryParent.id].Add(recipe);
            }

            System.Comparison<RecipeDefinition> byName = (a, b) =>
            {
                int tier = a.tier.CompareTo(b.tier);
                return tier != 0 ? tier :
                    string.Compare(a.displayName, b.displayName, System.StringComparison.Ordinal);
            };
            roots.Sort(byName);
            foreach (var list in children.Values) list.Sort(byName);

            float nextLeafRow = 0f;
            foreach (var root in roots)
                LayoutBranch(root, children, depths, new HashSet<string>(), ref nextLeafRow);

            // Keep malformed cycles visible rather than dropping their technologies from the tree.
            foreach (var recipe in recipes)
                if (!nodeTops.ContainsKey(recipe.id))
                    LayoutBranch(recipe, children, depths, new HashSet<string>(), ref nextLeafRow);

            int maxDepth = 0;
            foreach (var depth in depths.Values) maxDepth = Mathf.Max(maxDepth, depth);
            content.sizeDelta = new Vector2(
                LeftMargin * 2f + (maxDepth + 1) * ColumnSpacing,
                TopMargin * 2f + Mathf.Max(1f, nextLeafRow) * RowSpacing);

            // Draw all prerequisite edges, including secondary edges for technologies with multiple parents.
            foreach (var recipe in recipes)
            {
                if (recipe.prerequisites == null) continue;
                foreach (var prerequisite in recipe.prerequisites)
                {
                    if (!nodeTops.TryGetValue(prerequisite, out var parentTop) ||
                        !nodeTops.TryGetValue(recipe.id, out var childTop) ||
                        !byId.TryGetValue(prerequisite, out var parent)) continue;

                    bool complete = crafting.Book.IsKnown(parent) && crafting.Book.IsKnown(recipe);
                    CreateConnection(parentTop, childTop, complete);
                }
            }

            foreach (var recipe in recipes)
                CreateNode(recipe, nodeTops[recipe.id]);

            UpdateProgress(recipes.Count);
        }

        private float LayoutBranch(RecipeDefinition recipe,
            Dictionary<string, List<RecipeDefinition>> children,
            Dictionary<string, int> depths,
            HashSet<string> visiting,
            ref float nextLeafRow)
        {
            if (nodeTops.TryGetValue(recipe.id, out var existing))
                return (-existing.y - TopMargin) / RowSpacing;

            if (!visiting.Add(recipe.id))
                return nextLeafRow++;

            float row;
            var descendants = children[recipe.id];
            if (descendants.Count == 0)
                row = nextLeafRow++;
            else
            {
                float total = 0f;
                int count = 0;
                foreach (var child in descendants)
                {
                    total += LayoutBranch(child, children, depths, visiting, ref nextLeafRow);
                    count++;
                }
                row = count > 0 ? total / count : nextLeafRow++;
            }

            visiting.Remove(recipe.id);
            nodeTops[recipe.id] = new Vector2(
                LeftMargin + depths[recipe.id] * ColumnSpacing,
                -TopMargin - row * RowSpacing);
            return row;
        }

        private void CreateConnection(Vector2 parentTop, Vector2 childTop, bool complete)
        {
            Vector2 start = new Vector2(parentTop.x + NodeWidth, parentTop.y - NodeHeight * 0.5f);
            Vector2 end = new Vector2(childTop.x, childTop.y - NodeHeight * 0.5f);
            Vector2 middle = new Vector2((start.x + end.x) * 0.5f, start.y);
            Color color = complete
                ? new Color(1f, 0.58f, 0.25f, 0.9f)
                : new Color(0.72f, 0.65f, 0.53f, 0.34f);

            CreateSegment(start, middle, color, complete ? 4f : 3f);
            CreateSegment(middle, new Vector2(middle.x, end.y), color, complete ? 4f : 3f);
            CreateSegment(new Vector2(middle.x, end.y), end, color, complete ? 4f : 3f);
        }

        private void CreateSegment(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.sqrMagnitude < 0.01f) return;

            var line = UIFactory.Image("Connection", content, color);
            var rt = line.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (start + end) * 0.5f;
            rt.sizeDelta = new Vector2(delta.magnitude, thickness);
            rt.localRotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            line.raycastTarget = false;
            spawned.Add(line.gameObject);
        }

        private void CreateNode(RecipeDefinition recipe, Vector2 top)
        {
            bool known = crafting.Book.IsKnown(recipe);
            bool available = !known && crafting.Book.CanDiscover(recipe);

            Color background = known
                ? new Color(0.34f, 0.24f, 0.15f, 1f)
                : available ? new Color(0.24f, 0.21f, 0.16f, 0.98f)
                : new Color(0.15f, 0.15f, 0.14f, 0.94f);
            Color accent = known
                ? UIFactory.Ember
                : available ? new Color(0.78f, 0.64f, 0.42f, 1f)
                : new Color(0.38f, 0.37f, 0.34f, 1f);

            var image = UIFactory.Image("Node_" + recipe.id, content, background, UIFactory.SlotFrame);
            image.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), top, new Vector2(NodeWidth, NodeHeight));
            image.raycastTarget = true;

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Select(recipe));

            var stripe = UIFactory.Image("StateAccent", image.rectTransform, accent);
            stripe.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(4f, -20f));

            Sprite sprite = recipe.Picture != null ? recipe.Picture : recipe.IsStructure ? HudIcons.Flame(false) : null;

            var icon = UIFactory.Image("Icon", image.rectTransform,
                sprite != null ? Color.white : UIFactory.InkDim, sprite);
            icon.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(56f, 56f));
            icon.preserveAspect = true;
            if (!known) icon.color = new Color(0.7f, 0.68f, 0.63f, available ? 0.9f : 0.52f);

            var name = UIFactory.Text("Name", image.rectTransform, recipe.displayName, 19f,
                known ? UIFactory.Ink : available ? new Color(0.91f, 0.84f, 0.71f) : UIFactory.InkDim,
                TextAlignmentOptions.MidlineLeft);
            name.fontStyle = FontStyles.SmallCaps;
            name.characterSpacing = 0.6f;
            name.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(82f, 12f), new Vector2(-98f, 32f));

            string status = known ? Loc.Get("tree.known")
                : available ? Loc.Get("tree.ready") : Loc.Get("tree.locked");
            var state = UIFactory.Text("Status", image.rectTransform, status, 12f,
                known ? UIFactory.Ember : available ? new Color(0.9f, 0.73f, 0.48f) : UIFactory.InkDim,
                TextAlignmentOptions.MidlineLeft);
            state.characterSpacing = 0.9f;
            state.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(82f, -20f), new Vector2(-98f, 22f));

            var tier = UIFactory.Text("Tier", image.rectTransform,
                string.Format(Loc.Get("tree.tier"), recipe.tier), 10f,
                new Color(0.9f, 0.84f, 0.73f, 0.58f), TextAlignmentOptions.TopRight);
            tier.characterSpacing = 0.8f;
            tier.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-10f, -8f), new Vector2(76f, 16f));

            spawned.Add(image.gameObject);
            nodeFrames[recipe.id] = image;
            nodeAccents[recipe.id] = stripe;
            nodeBaseColors[recipe.id] = background;
        }

        private void UpdateProgress(int total)
        {
            if (progressLabel == null || crafting == null) return;
            int known = crafting.Book.Known.Count;
            progressLabel.text = Loc.Format("tree.progress", known, total);
            float ratio = total > 0 ? Mathf.Clamp01((float)known / total) : 0f;
            progressFill.anchorMax = new Vector2(ratio, 1f);
        }

        private void Select(RecipeDefinition recipe)
        {
            selectedRecipe = recipe;
            if (recipe == null)
            {
                selectedId = null;
                detailIcon.sprite = null;
                detailIcon.color = Color.clear;
                detailTitle.text = Loc.Get("tree.detail.none");
                detailStatus.text = "";
                detailDescription.text = Loc.Get("tree.detail.select");
                detailRequirements.text = "";
                detailClues.text = "";
                UpdateMakeButton(null);
                ApplyNodeSelection();
                return;
            }

            selectedId = recipe.id;
            bool known = crafting.Book.IsKnown(recipe);
            bool available = !known && crafting.Book.CanDiscover(recipe);

            Sprite sprite = recipe.Picture != null ? recipe.Picture : recipe.IsStructure ? HudIcons.Flame(false) : null;
            detailIcon.sprite = sprite;
            detailIcon.color = sprite != null ? Color.white : Color.clear;

            detailTitle.text = recipe.displayName;
            detailStatus.text = known ? Loc.Get("tree.known")
                : available ? Loc.Get("tree.ready") : Loc.Get("tree.locked");
            detailStatus.color = known ? UIFactory.Ember
                : available ? new Color(0.92f, 0.72f, 0.43f) : UIFactory.InkDim;
            detailDescription.text = !string.IsNullOrWhiteSpace(recipe.idea) ? recipe.idea
                : recipe.IsStructure ? Loc.Get("tree.description.structure")
                : recipe.IsInsight ? Loc.Get("tree.description.insight")
                : Loc.Get("tree.description.recipe");

            var requirements = new StringBuilder();
            if (recipe.prerequisites == null || recipe.prerequisites.Count == 0)
                requirements.Append(Loc.Get("tree.noRequirements"));
            else
            {
                for (int i = 0; i < recipe.prerequisites.Count; i++)
                {
                    if (i > 0) requirements.Append("\n");
                    string id = recipe.prerequisites[i];
                    bool met = crafting.Book.KnownIds.Contains(id);
                    requirements.Append(met ? "✓  " : "×  ");
                    requirements.Append(byId.TryGetValue(id, out var prerequisite)
                        ? prerequisite.displayName : id);
                    if (!met) requirements.Append("  —  ").Append(Loc.Get("tree.locked"));
                }
            }
            detailRequirements.text = requirements.ToString();

            var clues = new StringBuilder();
            if (recipe.cues == null || recipe.cues.Count == 0)
                clues.Append(Loc.Get("tree.noClues"));
            else
            {
                for (int i = 0; i < recipe.cues.Count; i++)
                {
                    if (i > 0) clues.Append("\n");
                    clues.Append("•  ").Append(ReadableCue(recipe.cues[i].type));
                    if (recipe.cues[i].needsMaterials)
                        clues.Append("  —  ").Append(Loc.Get("tree.clue.materials"));
                }
            }
            detailClues.text = clues.ToString();

            UpdateMakeButton(recipe);
            ApplyNodeSelection();
        }

        private static string ReadableCue(CueType cue)
        {
            string value = cue.ToString();
            var result = new StringBuilder(value.Length + 8);
            for (int i = 0; i < value.Length; i++)
            {
                if (i > 0 && char.IsUpper(value[i])) result.Append(' ');
                result.Append(value[i]);
            }
            return result.ToString();
        }

        private void ApplyNodeSelection()
        {
            foreach (var pair in nodeFrames)
            {
                bool selected = pair.Key == selectedId;
                pair.Value.color = selected
                    ? Color.Lerp(nodeBaseColors[pair.Key], new Color(1f, 0.74f, 0.42f, 1f), 0.26f)
                    : nodeBaseColors[pair.Key];
                if (nodeAccents.TryGetValue(pair.Key, out var accent))
                {
                    if (selected) accent.color = Color.white;
                    else if (byId.TryGetValue(pair.Key, out var recipe))
                    {
                        bool known = crafting.Book.IsKnown(recipe);
                        accent.color = known ? UIFactory.Ember
                            : crafting.Book.CanDiscover(recipe)
                                ? new Color(0.78f, 0.64f, 0.42f, 1f)
                                : new Color(0.38f, 0.37f, 0.34f, 1f);
                    }
                }
            }
        }

        /// <summary>Only discovered, non-insight recipes get a Make button.</summary>
        private void UpdateMakeButton(RecipeDefinition recipe)
        {
            if (makeButton == null) return;
            bool canShow = recipe != null && crafting != null &&
                           crafting.Book.IsKnown(recipe) && !recipe.IsInsight;
            makeButton.gameObject.SetActive(canShow);
            bool many = canShow && !recipe.IsStructure;
            amount.gameObject.SetActive(many);
            if (many) amount.Show(recipe == amountFor ? amount.Value : 1, crafting.MaxCraftable(recipe), recipe.outputCount);
            amountFor = recipe;
            if (canShow)
                makeButton.interactable = !crafting.IsCrafting && crafting.CanCraft(recipe);
        }

        private void MakeSelected()
        {
            var recipe = selectedRecipe;
            if (recipe == null || crafting == null || recipe.IsInsight ||
                !crafting.Book.IsKnown(recipe) || crafting.IsCrafting ||
                !crafting.CanCraft(recipe)) return;

            crafting.Begin(recipe, recipe.IsStructure ? 1 : amount.Value);
            closePanel?.Invoke();
        }
    }
}
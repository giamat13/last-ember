using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>
    /// A connected, pannable technology tree. Recipe prerequisite IDs define its layout and its progression gates;
    /// no recipe-specific branching logic lives in this view.
    /// </summary>
    public class TechnologyTreePanel : MonoBehaviour
    {
        private const float NodeWidth = 280f;
        private const float NodeHeight = 100f;
        private const float ColumnSpacing = 420f;
        private const float RowSpacing = 142f;
        private const float LeftMargin = 74f;
        private const float TopMargin = 74f;

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private System.Action closePanel;
        private Button makeButton;
        private RecipeDefinition selectedRecipe;
        private RectTransform panel, viewport, content, details;
        private TextMeshProUGUI detailTitle, detailStatus, detailDescription, detailRequirements, detailClues;
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly Dictionary<string, RecipeDefinition> byId = new Dictionary<string, RecipeDefinition>();
        private readonly Dictionary<string, Vector2> nodeTops = new Dictionary<string, Vector2>();
        private string selectedId;

        public static TechnologyTreePanel Create(Transform parent, System.Action close)
        {
            var root = UIFactory.Rect("TechnologyTree", parent).Stretch();
            var shade = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.62f));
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

            var subtitle = UIFactory.Text("Subtitle", panel, Loc.Get("tree.subtitle"), 18f, UIFactory.InkDim, TextAlignmentOptions.Top);
            subtitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -78f), new Vector2(-100f, 30f));

            var viewportImage = UIFactory.Image("Viewport", panel, new Color(0.56f, 0.47f, 0.34f, 0.18f), UIFactory.PanelFrame);
            viewport = viewportImage.rectTransform;
            viewport.Anchor(new Vector2(0f, 0.19f), new Vector2(1f, 0.90f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-76f, -8f));
            viewportImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            content = UIFactory.Rect("TreeContent", viewport);
            content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(1200f, 800f);
            viewport.gameObject.AddComponent<TechnologyTreePanZoom>().Initialize(content);

            details = UIFactory.Image("Details", panel, Color.white, UIFactory.SlotFrame).rectTransform;
            details.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(-76f, 126f));

            detailTitle = UIFactory.Text("DetailTitle", details, "", 25f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            detailTitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0.55f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -12f), new Vector2(-20f, 34f));
            detailStatus = UIFactory.Text("DetailStatus", details, "", 17f, UIFactory.Ember, TextAlignmentOptions.TopRight);
            detailStatus.rectTransform.Anchor(new Vector2(0.55f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -16f), new Vector2(-20f, 28f));
            detailDescription = UIFactory.Text("Description", details, "", 17f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            detailDescription.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0.55f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -48f), new Vector2(-20f, 30f));
            detailRequirements = UIFactory.Text("Requirements", details, "", 16f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            detailRequirements.rectTransform.Anchor(new Vector2(0.55f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -48f), new Vector2(-36f, 30f));
            detailClues = UIFactory.Text("Clues", details, "", 15f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            detailClues.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 10f), new Vector2(-250f, 24f));

            makeButton = UIFactory.Button("Make", details, Loc.Get("hud.craft"), MakeSelected, 170f, 56f, 22f);
            ((RectTransform)makeButton.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(170f, 56f));
            makeButton.gameObject.SetActive(false);

            var hint = UIFactory.Text("Hint", panel, Loc.Get("tree.hint"), 15f, UIFactory.InkDim, TextAlignmentOptions.Bottom);
            hint.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 2f), new Vector2(-80f, 18f));
        }

        private void OnEnable()
        {
            ctx = PlayerContext.Local;
            crafting = ctx != null ? ctx.GetComponent<CraftingSystem>() : null;
            GameEvents.OnRecipeLearned += OnRecipeLearned;
            GameEvents.OnInventoryChanged += OnInventoryChanged;
            Refresh();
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
                    if (recipe != null && (first == null || crafting.Book.IsKnown(recipe) || crafting.Book.CanDiscover(recipe)))
                    {
                        first = recipe;
                        if (crafting.Book.IsKnown(recipe)) break;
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

            // The left-to-right column is the longest prerequisite chain. For vertical placement,
            // each technology belongs to the branch of its deepest prerequisite. Extra prerequisites
            // still draw their own connection lines, but do not duplicate a node in the layout.
            var depths = new Dictionary<string, int>();
            foreach (var recipe in byId.Values)
                Depth(recipe, depths, new HashSet<string>());

            var children = new Dictionary<string, List<RecipeDefinition>>();
            var roots = new List<RecipeDefinition>();
            foreach (var recipe in byId.Values)
                children[recipe.id] = new List<RecipeDefinition>();

            foreach (var recipe in byId.Values)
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
                return tier != 0 ? tier : string.Compare(a.displayName, b.displayName, System.StringComparison.Ordinal);
            };
            roots.Sort(byName);
            foreach (var list in children.Values) list.Sort(byName);

            float nextLeafRow = 0f;
            foreach (var root in roots)
                LayoutBranch(root, children, depths, new HashSet<string>(), ref nextLeafRow);

            // A malformed cycle has no root. Keep its nodes visible rather than dropping them;
            // progression remains locked because its prerequisites can never all be discovered.
            foreach (var recipe in byId.Values)
                if (!nodeTops.ContainsKey(recipe.id))
                    LayoutBranch(recipe, children, depths, new HashSet<string>(), ref nextLeafRow);

            int maxDepth = 0;
            foreach (var depth in depths.Values) maxDepth = Mathf.Max(maxDepth, depth);
            content.sizeDelta = new Vector2(LeftMargin * 2f + (maxDepth + 1) * ColumnSpacing,
                TopMargin * 2f + Mathf.Max(1f, nextLeafRow) * RowSpacing);

            // Draw every prerequisite edge, including secondary edges on technologies with multiple parents.
            foreach (var recipe in byId.Values)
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

            foreach (var recipe in byId.Values)
                CreateNode(recipe, nodeTops[recipe.id]);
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
            {
                row = nextLeafRow++;
            }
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
            Vector2 delta = end - start;
            var line = UIFactory.Image("Connection", content,
                complete ? new Color(1f, 0.62f, 0.28f, 0.82f) : new Color(0.72f, 0.62f, 0.46f, 0.38f));
            var rt = line.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (start + end) * 0.5f;
            rt.sizeDelta = new Vector2(delta.magnitude, complete ? 4f : 3f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            line.raycastTarget = false;
            spawned.Add(line.gameObject);
        }

        private void CreateNode(RecipeDefinition recipe, Vector2 top)
        {
            bool known = crafting.Book.IsKnown(recipe);
            bool available = !known && crafting.Book.CanDiscover(recipe);
            Color tint = known ? new Color(0.83f, 0.66f, 0.42f, 1f)
                : available ? new Color(0.68f, 0.56f, 0.39f, 0.96f)
                : new Color(0.40f, 0.39f, 0.36f, 0.76f);

            var image = UIFactory.Image("Node_" + recipe.id, content, tint, UIFactory.SlotFrame);
            image.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                top, new Vector2(NodeWidth, NodeHeight));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => Select(recipe));

            Sprite sprite = recipe.output != null ? recipe.output.icon
                : recipe.ingredients.Count > 0 && recipe.ingredients[0].item != null ? recipe.ingredients[0].item.icon
                : recipe.IsStructure ? HudIcons.Flame(false) : null;
            var icon = UIFactory.Image("Icon", image.rectTransform, sprite != null ? Color.white : UIFactory.InkDim, sprite);
            icon.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(12f, 0f), new Vector2(58f, 58f));
            icon.preserveAspect = true;
            if (!known) icon.color = new Color(0.62f, 0.60f, 0.56f, available ? 0.82f : 0.42f);

            var name = UIFactory.Text("Name", image.rectTransform, recipe.displayName, 21f,
                known ? UIFactory.Ink : available ? new Color(0.95f, 0.85f, 0.68f) : UIFactory.InkDim,
                TextAlignmentOptions.MidlineLeft);
            name.fontStyle = FontStyles.SmallCaps;
            name.characterSpacing = 1.5f;
            name.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(82f, 8f), new Vector2(-96f, 35f));

            string status = known ? Loc.Get("tree.known") : available ? Loc.Get("tree.ready") : Loc.Get("tree.locked");
            var state = UIFactory.Text("Status", image.rectTransform, status, 13f,
                known ? UIFactory.Ember : available ? new Color(0.98f, 0.77f, 0.45f) : UIFactory.InkDim,
                TextAlignmentOptions.MidlineLeft);
            state.characterSpacing = 1f;
            state.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(82f, -24f), new Vector2(-96f, 24f));

            spawned.Add(image.gameObject);
        }

        private void Select(RecipeDefinition recipe)
        {
            if (recipe == null)
            {
                detailTitle.text = Loc.Get("tree.detail.none");
                detailStatus.text = "";
                detailDescription.text = "";
                detailRequirements.text = "";
                detailClues.text = "";
                selectedRecipe = null;
                UpdateMakeButton(null);
                return;
            }

            selectedId = recipe.id;
            selectedRecipe = recipe;
            bool known = crafting.Book.IsKnown(recipe);
            bool available = !known && crafting.Book.CanDiscover(recipe);
            detailTitle.text = recipe.displayName;
            detailStatus.text = known ? Loc.Get("tree.known") : available ? Loc.Get("tree.ready") : Loc.Get("tree.locked");
            detailDescription.text = !string.IsNullOrWhiteSpace(recipe.idea) ? recipe.idea
                : recipe.IsStructure ? "A structure you can build." : "A practical survival technique.";

            var requirements = new StringBuilder();
            requirements.Append(Loc.Get("tree.requirements")).Append(": ");
            if (recipe.prerequisites == null || recipe.prerequisites.Count == 0)
                requirements.Append(Loc.Get("tree.noRequirements"));
            else
            {
                for (int i = 0; i < recipe.prerequisites.Count; i++)
                {
                    if (i > 0) requirements.Append(" · ");
                    string id = recipe.prerequisites[i];
                    requirements.Append(byId.TryGetValue(id, out var prerequisite) ? prerequisite.displayName : id);
                    if (!crafting.Book.KnownIds.Contains(id)) requirements.Append(" (locked)");
                }
            }
            detailRequirements.text = requirements.ToString();

            var clues = new StringBuilder();
            clues.Append(Loc.Get("tree.discovery")).Append(": ");
            if (recipe.cues == null || recipe.cues.Count == 0) clues.Append(Loc.Get("tree.noClues"));
            else
            {
                for (int i = 0; i < recipe.cues.Count; i++)
                {
                    if (i > 0) clues.Append(" · ");
                    clues.Append(recipe.cues[i].type.ToString());
                }
            }
            detailClues.text = clues.ToString();
            UpdateMakeButton(recipe);
        }

        /// <summary>
        /// Match CraftingPanel: only known, non-insight recipes get a Make button; materials and tools
        /// determine whether the button is currently usable.
        /// </summary>
        private void UpdateMakeButton(RecipeDefinition recipe)
        {
            if (makeButton == null) return;
            bool canShow = recipe != null && crafting != null && crafting.Book.IsKnown(recipe) && !recipe.IsInsight;
            makeButton.gameObject.SetActive(canShow);
            if (canShow) makeButton.interactable = !crafting.IsCrafting && crafting.CanCraft(recipe);
        }

        private void MakeSelected()
        {
            var recipe = selectedRecipe;
            if (recipe == null || crafting == null || recipe.IsInsight ||
                !crafting.Book.IsKnown(recipe) || crafting.IsCrafting || !crafting.CanCraft(recipe)) return;

            crafting.Begin(recipe);
            closePanel?.Invoke();
        }
    }
}

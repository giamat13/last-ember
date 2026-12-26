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
        private RectTransform row, list, stageRect;
        private RawImage picture;
        private BrewStage stage;
        private TextMeshProUGUI effects, cupTitle;
        private Button brew;
        private Action<List<string>> done;
        private readonly List<string> chosen = new List<string>();
        private List<string> available = new List<string>();
        private readonly Dictionary<string, Button> picks = new Dictionary<string, Button>();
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
            var black = UIFactory.Image("Black", root, new Color(0.035f, 0.025f, 0.018f, 1f));
            black.rectTransform.Stretch();
            black.raycastTarget = true;
            stageRect = UIStyle.Stage(root);

            picture = UIFactory.Rect("Scene", stageRect).gameObject.AddComponent<RawImage>();
            picture.At(0f, 100f, 1100f, 620f);
            var view = picture.gameObject.AddComponent<BrewView>();
            view.Turned = d => stage?.Turn(d);
            view.Clicked = point =>
            {
                if (stage == null) return;
                var id = stage.Pick(point);
                if (id != null) Add(id);
                else if (stage.PickCup(point)) Remove(chosen.Count - 1);
            };

            UIStyle.Head(stageRect, Loc.Get("brew.title"), Loc.Get("brew.hint"));
            // the same things as buttons, for the keyboard and the gamepad
            list = UIStyle.Box("Bag", stageRect, 48f, 736f, 1040f, 140f);
            var grid = list.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(200f, 40f) * UIStyle.K;
            grid.spacing = new Vector2(8f, 6f) * UIStyle.K;

            var side = UIStyle.Hide(stageRect, 1110f, 130f, 460f, 640f, 14f);
            cupTitle = UIStyle.Heading(side, "", 30f, TextAlignmentOptions.Center);
            cupTitle.Size(358f, 76f);
            row = UIStyle.Row(side, 358f, 90f, 8f, TextAnchor.MiddleCenter);
            effects = UIStyle.Words(side, "", 17f, UIStyle.Ink, TextAlignmentOptions.Top);
            effects.Size(358f, 140f);
            effects.textWrappingMode = TextWrappingModes.Normal;
            brew = UIStyle.Go(side, "Brew", Loc.Get("brew.brew"), () => Close(true), 250f);
            UIStyle.Plain(side, "Cancel", Loc.Get("brew.cancel"), () => Close(false), 160f);
        }

        public void Open(List<string> ids, int maxIngredients, Action<List<string>> onBrew)
        {
            available = ids ?? new List<string>();
            max = Mathf.Max(1, maxIngredients);
            done = onBrew;
            chosen.Clear();
            gameObject.SetActive(true);
            MakeStage();
            Refresh();
        }

        private void MakeStage()
        {
            if (stage != null) Destroy(stage.gameObject);
            var ctx = PlayerContext.Local;
            var cup = ctx.HeldItem != null && ctx.HeldItem.isCup ? ctx.HeldItem
                : ctx.Bag.Database.items.Find(i => i != null && i.isCup && i.worldPrefab != null);
            stage = BrewStage.Create(cup, available, 1650, 930);
            picture.texture = stage.View;

            foreach (Transform t in list) Destroy(t.gameObject);
            picks.Clear();
            foreach (var id in available)
            {
                string key = id;
                picks[key] = UIStyle.Plain(list, "Pick_" + key, "", () => Add(key), 200f, 40f, 17f);
            }
        }

        private void OnDisable()
        {
            if (stage != null) Destroy(stage.gameObject);
            stage = null;
        }

        private void Add(string id)
        {
            if (chosen.Count >= max || Left(id) <= 0) return;
            chosen.Add(id);
            stage?.Fly(id, true, chosen);
            Refresh();
        }

        private void Remove(int index)
        {
            if (index < 0 || index >= chosen.Count) return;
            var id = chosen[index];
            chosen.RemoveAt(index);
            stage?.Fly(id, false, chosen);
            Refresh();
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
            foreach (Transform t in row) Destroy(t.gameObject);
            for (int i = 0; i < max; i++)
            {
                int index = i;
                var item = i < chosen.Count ? Item(chosen[i]) : null;
                var b = UIStyle.Plain(row, "Slot" + i, item == null ? (i + 1).ToString() : "", () => Remove(index), 90f, 90f, 20f);
                if (item == null) continue;
                var icon = UIFactory.Image("Icon", b.transform, item.icon != null ? Color.white : item.iconColor, item.icon);
                icon.rectTransform.Stretch(8f);
                icon.preserveAspect = true;
            }
            foreach (var pair in picks)
            {
                var item = Item(pair.Key);
                int left = Left(pair.Key);
                pair.Value.SetLabel((item != null ? ItemKnowledge.Name(item) : pair.Key) + "  ×" + left);
                pair.Value.interactable = left > 0 && chosen.Count < max;
            }
            cupTitle.text = available.Count == 0 ? Loc.Get("brew.none") : chosen.Count == 0 ? Loc.Get("brew.water") : Name();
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
    }
}

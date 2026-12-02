using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>The bag (Tab): click a slot to pick it, click another to swap. Eat or drop the picked item.</summary>
    public class InventoryPanel : MonoBehaviour
    {
        private class SlotView
        {
            public Image Frame, Icon;
            public TextMeshProUGUI Letters, Count;
        }

        private PlayerContext ctx;
        private SlotView[] views;
        private int picked = -1;
        private TextMeshProUGUI title, details, weight, body, hint;
        private Image bigIcon;
        private Button eatButton, dropButton, coverButton;
        private float spoilRefreshTimer;
        private static readonly Color RottenTint = new Color(0.58f, 0.72f, 0.43f, 1f);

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

        private void Build(RectTransform root)
        {
            var pr = UIFactory.Panel("Panel", root, new Vector2(1060f, 660f), Loc.Get("hud.inventory"));
            title = pr.Find("Title").GetComponent<TextMeshProUGUI>();
            weight = UIFactory.Text("Weight", pr, "", 22f, UIFactory.InkDim, TextAlignmentOptions.TopRight);
            weight.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one, new Vector2(-40f, -32f), new Vector2(300f, 30f));

            // Hands (slots 1-6) on top, the bag below, with a gap between.
            const float cell = 82f, gap = 10f;
            var grid = UIFactory.Rect("Grid", pr);
            grid.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -104f), new Vector2(6 * cell + 5 * gap, 480f));
            var hands = UIFactory.Text("HandsLabel", pr, "In hand", 18f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft);
            hands.fontStyle = FontStyles.SmallCaps;
            hands.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(42f, -102f), new Vector2(200f, 24f));

            int count = 20;
            views = new SlotView[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                int row = i / 6, col = i % 6;
                float y = -(row * (cell + gap) + (row > 0 ? 30f : 0f));
                var frame = UIFactory.Image("Slot" + i, grid, Color.white, UIFactory.SlotFrame);
                frame.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(col * (cell + gap), y), new Vector2(cell, cell));
                frame.raycastTarget = true;
                var btn = frame.gameObject.AddComponent<Button>();
                btn.targetGraphic = frame;
                var bc = btn.colors; bc.highlightedColor = new Color(1f, 0.85f, 0.65f); bc.pressedColor = new Color(1f, 0.6f, 0.3f); btn.colors = bc;
                btn.onClick.AddListener(() => Click(index));
                var v = new SlotView { Frame = frame };
                v.Icon = UIFactory.Image("Icon", frame.rectTransform, Color.clear);
                v.Icon.rectTransform.Stretch(9f);
                v.Letters = UIFactory.Text("Letters", frame.rectTransform, "", 18f, new Color(0f, 0f, 0f, 0.75f));
                v.Letters.rectTransform.Stretch(4f);
                v.Count = UIFactory.Text("Count", frame.rectTransform, "", 18f, UIFactory.Ink, TextAlignmentOptions.BottomRight);
                v.Count.fontStyle = FontStyles.Bold;
                v.Count.rectTransform.Stretch(6f);
                if (i < Inventory.HotbarSize)
                {
                    var key = UIFactory.Text("Key", frame.rectTransform, (i + 1).ToString(), 14f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
                    key.rectTransform.Stretch(7f);
                }
                views[i] = v;
            }
            var bagLabel = UIFactory.Text("BagLabel", grid, "Bag", 18f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft);
            bagLabel.fontStyle = FontStyles.SmallCaps;
            bagLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(2f, -(cell + gap) - 28f), new Vector2(200f, 24f));

            // The picked thing: a card with its picture, name, what it is and what you can do with it.
            var side = UIFactory.Image("Side", pr, Color.white, UIFactory.SlotFrame).rectTransform;
            side.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -104f), new Vector2(390f, 440f));
            bigIcon = UIFactory.Image("BigIcon", side, Color.clear);
            bigIcon.preserveAspect = true;
            bigIcon.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(150f, 150f));
            details = UIFactory.Text("Details", side, "", 21f, UIFactory.Ink, TextAlignmentOptions.Top);
            details.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(-40f, 190f));

            var buttons = UIFactory.Rect("Buttons", side);
            buttons.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(0f, 50f));
            UIFactory.HorizontalList(buttons, 12f, TextAnchor.MiddleCenter);
            eatButton = UIFactory.Button("Eat", buttons, "Eat", Eat, 100f, 48f, 22f);
            dropButton = UIFactory.Button("Drop", buttons, "Drop", Drop, 100f, 48f, 22f);
            coverButton = UIFactory.Button("Cover", buttons, Loc.Get("inv.cover"), ToggleHideCover, 145f, 48f, 18f);

            body = UIFactory.Text("Body", pr, "", 19f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            body.fontStyle = FontStyles.Italic;
            body.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 26f), new Vector2(560f, 90f));

            hint = UIFactory.Text("Hint", pr, Loc.Get("inv.swaphint"), 17f, UIFactory.InkDim, TextAlignmentOptions.BottomRight);
            hint.rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 24f), new Vector2(390f, 60f));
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
            if (picked < 0) return;
            ctx.Bag.EatFromSlot(picked);
            if (ctx.Bag.Inventory[picked] == null) picked = -1;
            Refresh();
        }

        private void Drop()
        {
            if (picked < 0) return;
            ctx.Bag.DropSlot(picked);
            picked = -1;
            Refresh();
        }

        private void ToggleHideCover()
        {
            if (ctx == null) return;
            ctx.Vitals.ToggleHideCover();
            Refresh();
        }

        private static string Feel(float c) =>
            c < -10f ? "bitter cold" : c < 0f ? "freezing" : c < 8f ? "cold" : c < 14f ? "cool" : c < 22f ? "mild" : c < 30f ? "warm" : "hot";

        private void Refresh()
        {
            if (ctx == null || views == null) return;
            var inv = ctx.Bag.Inventory;
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                var s = i < inv.SlotCount ? inv[i] : null;
                bool has = s != null && s.item != null;
                bool pic = has && s.item.icon != null;
                bool spoiled = has && s.item.IsFood && ctx.Bag.IsSpoiled(s);
                Color baseIcon = pic ? Color.white : has ? s.item.iconColor : Color.clear;
                v.Icon.sprite = pic ? s.item.icon : null;
                v.Icon.preserveAspect = true;
                v.Icon.color = spoiled ? Color.Lerp(baseIcon, RottenTint, 0.72f) : baseIcon;
                v.Letters.text = has && !pic ? HUD.ShortName(s.item.displayName) : "";
                v.Count.text = has && s.count > 1 ? s.count.ToString() : "";
                v.Frame.color = i == picked ? new Color(1f, 0.62f, 0.3f, 1f)
                    : spoiled ? new Color(0.62f, 0.48f, 0.32f, 0.95f)
                    : i < Inventory.HotbarSize ? new Color(1f, 0.93f, 0.82f, 1f) : new Color(0.85f, 0.85f, 0.85f, 0.9f);
                v.Frame.gameObject.SetActive(i < inv.SlotCount);
            }
            weight.text = Loc.Format("hud.weight", inv.TotalWeight, inv.MaxWeightKg);

            var ps = picked >= 0 ? inv[picked] : null;
            if (ps != null && ps.item != null)
            {
                var it = ps.item;
                bool spoiled = it.IsFood && ctx.Bag.IsSpoiled(ps);
                string extra = "";
                if (spoiled) extra = "\n<color=#d9553f>" + Loc.Get("msg.spoiled") + "</color>";
                if (it.id == "hide" && !ctx.Vitals.CanUseHideCover)
                    extra += "\n<color=#e9b879>" + Loc.Get("inv.cover.hint") + "</color>";
                if (it.durability > 0) extra += $"\nWear: {ps.durabilityLeft}/{it.durability}";
                string hitLine = it.damage > 0f ? "\n<color=#ffffff88>" + Loc.Format("inv.hit", it.damage) + "</color>" : "";
                string foodLine = it.IsFood
                    ? $"\n<color=#ffffff88>Food: hunger +{it.hungerRestore:0} · thirst +{it.thirstRestore:0} · health {it.healthChange:+0;-0;0}</color>"
                    : "";
                details.text = $"<size=30><smallcaps>{it.displayName}</smallcaps></size>\n<color=#e8e0d0cc>{it.description}</color>\n<color=#ffffff88>{ps.Weight:0.0} kg · {(it.IsFood ? "Edible" : "Not edible")}</color>{foodLine}{hitLine}{extra}";
                bigIcon.sprite = it.icon;
                Color detailIcon = it.icon != null ? Color.white : it.iconColor;
                bigIcon.color = spoiled ? Color.Lerp(detailIcon, RottenTint, 0.72f) : detailIcon;
                eatButton.gameObject.SetActive(it.IsFood);
                dropButton.gameObject.SetActive(true);
            }
            else
            {
                details.text = "<color=#e8e0d088>Pick something to look at it.</color>";
                bigIcon.color = Color.clear;
                eatButton.gameObject.SetActive(false);
                dropButton.gameObject.SetActive(false);
            }

            bool covered = ctx.Vitals.IsCoveredWithHide;
            bool selectedHide = ps != null && ps.item != null && ps.item.id == "hide";
            bool coverUnlocked = ctx.Vitals.CanUseHideCover;
            coverButton.gameObject.SetActive(covered || selectedHide);
            coverButton.interactable = covered || coverUnlocked;
            coverButton.GetComponentInChildren<TextMeshProUGUI>().text =
                Loc.Get(covered ? "inv.removecover" : coverUnlocked ? "inv.cover" : "inv.coverlocked");

            var vit = ctx.Vitals;
            string state = vit.Model.IsPoisoned ? "\nYou feel sick." : "";
            if (vit.BrokenLeg) state += "\nYour leg is broken.";
            if (vit.Model.Wetness > 30f) state += "\nYou are wet.";
            if (vit.IsCoveredWithHide) state += "\n" + Loc.Get("state.covered");
            body.text = $"The air feels {Feel(vit.AmbientTemperature)}." + (vit.NearFire ? "\nThe fire warms you." : "") + state;
        }
    }
}

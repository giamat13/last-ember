using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Net;
using LastEmber.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// Swapping and talking. Two skins lie between you: on yours goes what you give, on theirs what you want. Under them
    /// your bag and theirs, each with its things and its know-how (ideas and foods, taught by swapping them).
    /// With a person of the tribe a balance shows whether they find it fair.
    /// With another player each lays down their own, can ask for what they want, and it is swapped once both hold to agree.
    /// A tame wolf standing by goes along like any other thing.
    /// </summary>
    public class PersonPanel : MonoBehaviour
    {
        private const float MaxDistance = 6f, Tile = 80f, Put = 104f;
        private static readonly Color Dim = new Color(0.70f, 0.64f, 0.56f);
        private static readonly Color Tan = new Color(0.66f, 0.51f, 0.34f);
        private static readonly Color Back = new Color(0.91f, 0.83f, 0.68f, 0.2f);
        private static readonly Color Bark = new Color(0.90f, 0.85f, 0.73f);
        private static readonly Color BarkInk = new Color(0.17f, 0.125f, 0.09f);
        private static readonly Color Moss = new Color(0.62f, 0.73f, 0.42f);
        private static readonly Color Refused = new Color(0.82f, 0.38f, 0.29f);

        private class Side
        {
            public RectTransform Laid, Grid;
            public TextMeshProUGUI Name, Weight, Heading, AskLabel;
            public Image Bar, Things, Lore; // the lines under the two tabs
            public Button ThingsTab, LoreTab;
            public ScrollRect Scroll;
            public bool ShowLore;
            public readonly Dictionary<int, int> Picked = new Dictionary<int, int>(); // slot -> how many
            public readonly HashSet<string> Know = new HashSet<string>();             // knowledge lines laid down
            public bool HasWolf, Wolf; // one stands by; it goes along
        }

        private PersonBrain who; // one of these two
        private CoopAvatar friend;
        private AnimalSpawner spawner;
        private Side mine, theirs;
        private RectTransform stage, tilt;
        private TextMeshProUGUI status, verdict, tip;
        private GameObject beam, drawer, orders, jobs, asks;
        private Button askFor;
        private Button swap, amount, askDrawer, tell, askThem, shareWolf;
        private HoldButton hold;
        private Image swapDisc;
        private readonly Button[] jobButtons = new Button[8];
        private readonly Button[] orderButtons = new Button[3];
        private bool whole, dirty;
        private int shownVersion;
        private float nextState, angle, wantedAngle;

        public bool Showing => gameObject.activeSelf;

        public static PersonPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("Person", parent).Stretch();
            var shade = UIFactory.Image("Shade", root, new Color(0.07f, 0.05f, 0.035f, 0.97f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            var p = root.gameObject.AddComponent<PersonPanel>();
            p.Build(root);
            root.gameObject.SetActive(false);
            return p;
        }

        // ---------- Building (positions are from the top left of a 1600 x 900 stage) ----------

        private static RectTransform At(RectTransform rt, float x, float y, float w, float h)
        {
            var corner = new Vector2(0f, 1f);
            return rt.Anchor(corner, corner, corner, new Vector2(x, -y), new Vector2(w, h));
        }

        private static TextMeshProUGUI Words(Transform parent, float x, float y, float w, float h, float size, Color color, TextAlignmentOptions align, string text = "")
        {
            var t = UIFactory.Text("Text", parent, text, size, color, align);
            At(t.rectTransform, x, y, w, h);
            return t;
        }

        private static Button Flat(string name, Transform parent, Color color, Sprite sprite, System.Action click)
        {
            var image = UIFactory.Image(name, parent, color, sprite);
            image.raycastTarget = true;
            var b = image.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.75f, 0.45f, 1f);
            colors.pressedColor = new Color(1f, 0.6f, 0.3f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
            b.colors = colors;
            if (click != null) b.onClick.AddListener(() => click());
            return b;
        }

        private void Build(RectTransform root)
        {
            stage = UIFactory.Rect("Stage", root).Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 900f));
            stage.localScale = Vector3.one * 1.2f; // 1600 x 900 fills the 1920 x 1080 canvas
            mine = MakeSide("Mine", 48f, TextAlignmentOptions.TopLeft);
            theirs = MakeSide("Theirs", 942f, TextAlignmentOptions.TopRight);
            status = Words(stage, 942f, 80f, 610f, 26f, 18f, Dim, TextAlignmentOptions.TopRight);
            MakeBalance();

            verdict = Words(stage, 658f, 250f, 284f, 56f, 19f, UIFactory.Ink, TextAlignmentOptions.Center);
            swap = Flat("Swap", stage, Color.white, UIFactory.Circle, null);
            At((RectTransform)swap.transform, 725f, 318f, 150f, 150f);
            swapDisc = swap.GetComponent<Image>();
            var ring = UIFactory.Image("Ring", swap.transform, UIFactory.Ember, UIFactory.Ring);
            ring.rectTransform.Stretch(-12f);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillAmount = 0f;
            var label = UIFactory.Text("Label", swap.transform, "", 23f, UIFactory.Ink);
            label.fontStyle = FontStyles.SmallCaps;
            label.rectTransform.Stretch(14f);
            hold = swap.gameObject.AddComponent<HoldButton>();
            hold.Ring = ring;
            hold.Done = Swap;

            tip = Words(stage, 48f, 852f, 600f, 40f, 16f, Dim, TextAlignmentOptions.MidlineLeft);
            var foot = UIFactory.Rect("Foot", stage);
            At(foot, 652f, 848f, 900f, 46f);
            UIFactory.HorizontalList(foot, 10f, TextAnchor.MiddleRight);
            amount = UIFactory.Button("Amount", foot, "", () => { whole = !whole; dirty = true; }, 180f, 44f, 17f);
            UIFactory.Button("Clear", foot, Loc.Get("trade2.clear"), () => { if (!Locked) Clear(); }, 180f, 44f, 17f);
            shareWolf = UIFactory.Button("ShareWolf", foot, "", ShareWolf, 250f, 44f, 14f);
            askDrawer = UIFactory.Button("AskOf", foot, "", () => drawer.SetActive(!drawer.activeSelf), 190f, 44f, 17f);
            tell = UIFactory.Button("TellFriend", foot, Loc.Get("person.ui.tell"), Tell, 210f, 44f, 17f);
            UIFactory.Button("Close", foot, Loc.Get("ui.close"), Close, 120f, 44f, 17f);
            MakeDrawer();
        }

        private Side MakeSide(string name, float x, TextAlignmentOptions align)
        {
            var side = new Side();
            side.Name = Words(stage, x, 26f, 610f, 50f, 40f, UIFactory.Ink, align);
            side.Name.fontStyle = FontStyles.SmallCaps;
            side.Weight = Words(stage, x, 106f, 610f, 24f, 18f, Dim, align);
            var track = UIFactory.Image(name + "Track", stage, new Color(1f, 1f, 1f, 0.12f));
            At(track.rectTransform, align == TextAlignmentOptions.TopRight ? x + 370f : x, 136f, 240f, 6f);
            side.Bar = UIFactory.Image("Bar", track.rectTransform, Tan);
            side.Bar.rectTransform.Stretch();

            var skin = UIFactory.Image(name + "Hide", stage, Color.white, TradeArt.Hide);
            At(skin.rectTransform, x, 150f, 610f, 360f);
            skin.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -10f);
            side.Heading = Words(skin.rectTransform, 0f, 66f, 610f, 30f, 22f, new Color(0.98f, 0.93f, 0.84f), TextAlignmentOptions.Center);
            side.Heading.fontStyle = FontStyles.SmallCaps;
            side.Laid = MakeGrid(skin.rectTransform, name + "Laid", 75f, 100f, 460f, 224f, Put, 12f, TextAnchor.MiddleCenter, out _);

            var tabs = UIFactory.Rect(name + "Tabs", stage);
            At(tabs, x, 526f, 610f, 40f);
            UIFactory.HorizontalList(tabs, 24f, TextAnchor.MiddleLeft);
            side.AskLabel = UIFactory.Text("Ask", tabs, "", 22f, UIFactory.Ink, TextAlignmentOptions.MidlineLeft);
            side.AskLabel.fontStyle = FontStyles.SmallCaps;
            side.ThingsTab = Tab(tabs, "trade2.things", () => { side.ShowLore = false; dirty = true; }, out side.Things);
            side.LoreTab = Tab(tabs, "trade2.lore", () => { side.ShowLore = true; dirty = true; }, out side.Lore);
            side.Grid = MakeGrid(stage, name + "Bag", x, 572f, 616f, 262f, Tile, 8f, TextAnchor.UpperLeft, out side.Scroll);
            return side;
        }

        private static Button Tab(Transform parent, string key, System.Action click, out Image line)
        {
            var b = Flat(key, parent, new Color(1f, 1f, 1f, 0.01f), null, click);
            ((RectTransform)b.transform).sizeDelta = new Vector2(120f, 40f);
            var le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 120f; le.preferredHeight = 40f;
            var t = UIFactory.Text("Label", b.transform, Loc.Get(key), 22f, UIFactory.Ink);
            t.fontStyle = FontStyles.SmallCaps;
            t.rectTransform.Stretch();
            line = UIFactory.Image("Line", b.transform, UIFactory.Ember);
            line.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-16f, 3f));
            return b;
        }

        private static RectTransform MakeGrid(Transform parent, string name, float x, float y, float w, float h, float cell, float gap, TextAnchor align, out ScrollRect scroll)
        {
            var view = UIFactory.Image(name, parent, new Color(0f, 0f, 0f, 0f));
            view.raycastTarget = true; // catches the wheel between tiles
            var viewport = At(view.rectTransform, x, y, w, h);
            viewport.gameObject.AddComponent<RectMask2D>();
            var grid = UIFactory.Rect("Grid", viewport).Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var cells = grid.gameObject.AddComponent<GridLayoutGroup>();
            cells.cellSize = new Vector2(cell, cell);
            cells.spacing = new Vector2(gap, gap);
            cells.padding = new RectOffset(3, 3, 3, 3);
            cells.childAlignment = align;
            var fit = grid.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = grid;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;
            // a few things sit in the middle of the skin
            if (align == TextAnchor.MiddleCenter) grid.gameObject.AddComponent<LayoutElement>().minHeight = h;
            return grid;
        }

        private void MakeBalance()
        {
            var root = At(UIFactory.Rect("Balance", stage), 658f, 150f, 284f, 96f);
            beam = root.gameObject;
            var wood = new Color(0.36f, 0.25f, 0.16f);
            var bone = new Color(0.85f, 0.76f, 0.61f);
            Line(root, new Vector2(142f, 34f), new Vector2(126f, 92f), 8f, wood);
            Line(root, new Vector2(142f, 34f), new Vector2(158f, 92f), 8f, wood);
            Line(root, new Vector2(126f, 92f), new Vector2(158f, 92f), 8f, wood);
            tilt = UIFactory.Rect("Tilt", root);
            At(tilt, 142f, 34f, 0f, 0f);
            tilt.pivot = new Vector2(0.5f, 0.5f);
            // drawn round the middle of the beam
            Vector2 o = new Vector2(0f, 0f);
            Line(tilt, o + new Vector2(-106f, 0f), o + new Vector2(106f, 0f), 6f, bone);
            foreach (float side in new[] { -106f, 106f })
            {
                Vector2 end = new Vector2(side, 0f), left = end + new Vector2(-20f, 34f), right = end + new Vector2(20f, 34f);
                Line(tilt, end, left, 2f, bone);
                Line(tilt, end, right, 2f, bone);
                Line(tilt, left, right, 3f, bone);
            }
            var pin = UIFactory.Image("Pin", root, UIFactory.Ember, UIFactory.Circle);
            At(pin.rectTransform, 134f, 26f, 16f, 16f);
        }

        /// <summary>A straight stroke from one point to another, both measured down and right from the parent's top left.</summary>
        private static void Line(RectTransform parent, Vector2 a, Vector2 b, float thick, Color color)
        {
            var rt = UIFactory.Image("Line", parent, color).rectTransform;
            Vector2 d = new Vector2(b.x - a.x, a.y - b.y), corner = new Vector2(0f, 1f);
            rt.Anchor(corner, corner, new Vector2(0.5f, 0.5f), new Vector2((a.x + b.x) * 0.5f, -(a.y + b.y) * 0.5f), new Vector2(d.magnitude + thick * 0.5f, thick));
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        /// <summary>What to ask of a person of the tribe: kept out of the way of the swapping.</summary>
        private void MakeDrawer()
        {
            var back = UIFactory.Image("Drawer", stage, new Color(0.13f, 0.1f, 0.08f, 0.98f), UIFactory.White);
            back.raycastTarget = true;
            At(back.rectTransform, 802f, 566f, 750f, 272f);
            drawer = back.gameObject;
            var row = Row(back.rectTransform, 14f);
            orders = row.gameObject;
            for (int i = 0; i < orderButtons.Length; i++)
            {
                var order = (PersonOrder)i;
                orderButtons[i] = UIFactory.Button("Order" + i, row, Loc.Get("person.ui.order." + i), () => { who.Order(order); nextState = 0f; }, 236f, 48f, 18f);
            }
            var top = Row(back.rectTransform, 76f);
            var bottom = Row(back.rectTransform, 134f);
            jobs = UIFactory.Rect("Jobs", back.rectTransform).gameObject;
            for (int i = 0; i < jobButtons.Length; i++)
            {
                var job = (PersonJob)i;
                jobButtons[i] = UIFactory.Button("Job" + i, i < 4 ? top : bottom, Loc.Get("person.job." + i), () => { who.Employ(job); nextState = 0f; }, 175f, 48f, 16f);
            }
            row = Row(back.rectTransform, 206f);
            UIFactory.Button("Tell", row, Loc.Get("person.ui.tell"), Tell, 270f, 48f, 17f);
            askThem = UIFactory.Button("AskThem", row, Loc.Get("person.ui.ask"), () => who.AskThem(), 270f, 48f, 17f);
            askFor = UIFactory.Button("AskFor", row, Loc.Get("person.ask.open"), () => asks.SetActive(true), 170f, 48f, 17f);
            MakeAsks(back.rectTransform);
        }

        /// <summary>The things you can ask them to bring, over the drawer.</summary>
        private void MakeAsks(RectTransform over)
        {
            var sheet = UIFactory.Image("Asks", over, new Color(0.13f, 0.1f, 0.08f, 1f), UIFactory.White);
            sheet.raycastTarget = true;
            sheet.rectTransform.Stretch();
            asks = sheet.gameObject;
            var list = TribeSettings.Instance.asks;
            RectTransform row = null;
            for (int i = 0; i <= list.Length; i++)
            {
                if (i % 4 == 0) row = Row(sheet.rectTransform, 14f + i / 4 * 60f);
                string what = i < list.Length ? list[i] : null;
                var item = what != null && what != PersonBrain.AskFood && PlayerContext.Local != null ? PlayerContext.Local.Bag.Database.Get(what) : null;
                string label = what == null ? Loc.Get("person.ask.none") : item != null ? item.Title : Loc.Get("person.ask.food");
                UIFactory.Button("Ask" + i, row, label, () => { who.Ask(what); asks.SetActive(false); drawer.SetActive(false); }, 175f, 48f, 16f);
            }
            asks.SetActive(false);
        }

        private static RectTransform Row(RectTransform parent, float y)
        {
            var row = At(UIFactory.Rect("Row", parent), 12f, y, 726f, 50f);
            UIFactory.HorizontalList(row, 8f, TextAnchor.MiddleCenter);
            return row;
        }

        // ---------- Opening and closing ----------

        public void Open(PersonBrain person)
        {
            who = person;
            friend = null;
            theirs.Name.text = person.Data.joined ? person.Data.name : person.GetDisplayName(PlayerContext.Local);
            Open();
        }

        public void Open(CoopAvatar player)
        {
            friend = player;
            who = null;
            theirs.Name.text = player.PlayerName;
            CoopTrade.OnBack += PickAgain;
            Open();
        }

        private void Open()
        {
            gameObject.SetActive(true);
            if (spawner == null) spawner = FindAnyObjectByType<AnimalSpawner>();
            drawer.SetActive(false);
            asks.SetActive(false);
            askDrawer.gameObject.SetActive(who != null);
            askDrawer.SetLabel(Loc.Format("trade2.askof", theirs.Name.text));
            tell.gameObject.SetActive(friend != null);
            beam.SetActive(who != null);
            mine.Name.text = Loc.Get("person.ui.mine");
            mine.Heading.text = Loc.Get("trade2.yougive");
            theirs.Heading.text = Loc.Format("trade2.theygive", theirs.Name.text);
            mine.ShowLore = theirs.ShowLore = false;
            tip.text = Loc.Get("trade2.help");
            angle = wantedAngle = 0f;
            nextState = 0f;
            GameEvents.OnInventoryChanged += Clear;
            Clear();
        }

        public void Close()
        {
            if (!Showing) return;
            Forget();
            gameObject.SetActive(false);
            if (friend != null && CoopTrade.Friend == friend) CoopTrade.Leave();
        }

        private void OnDestroy() => Forget();

        private void Forget()
        {
            GameEvents.OnInventoryChanged -= Clear;
            CoopTrade.OnBack -= PickAgain;
        }

        private void Tell()
        {
            if (who != null) who.TellThem();
            else friend.GetComponent<CoopTeaching>().Tell();
        }

        /// <summary>The slots may have moved under what was picked, so any change of a bag starts over.</summary>
        private void Clear()
        {
            mine.Picked.Clear();
            theirs.Picked.Clear();
            mine.Know.Clear();
            theirs.Know.Clear();
            mine.Wolf = theirs.Wolf = false;
            dirty = true;
        }

        /// <summary>The other player changed their offer after I agreed: my things are back, still picked.</summary>
        private void PickAgain(List<StackSave> things)
        {
            Clear();
            var bag = PlayerContext.Local.Bag.Inventory;
            foreach (var s in things)
            {
                if (Knowledge.Is(s)) { mine.Know.Add(s.item.Substring(Knowledge.Traded.Length)); continue; }
                int left = s.count;
                for (int i = 0; i < bag.SlotCount && left > 0; i++)
                {
                    if (bag[i] == null || bag[i].item == null || bag[i].item.id != s.item) continue;
                    mine.Picked.TryGetValue(i, out int have);
                    int more = Mathf.Min(left, bag[i].count - have);
                    if (more <= 0) continue;
                    mine.Picked[i] = have + more;
                    left -= more;
                }
            }
        }

        private void Update()
        {
            var me = PlayerContext.Local;
            var other = who != null ? who.transform : friend != null ? friend.transform : null;
            if (me == null || other == null || me.Brewing || (who != null ? who.IsDead : CoopTrade.Friend != friend) ||
                (other.position - me.transform.position).sqrMagnitude > MaxDistance * MaxDistance) { Close(); return; }
            angle = Mathf.Lerp(angle, wantedAngle, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            tilt.localRotation = Quaternion.Euler(0f, 0f, angle);
            int version = who != null ? who.Version : CoopTrade.Version;
            if (version != shownVersion)
            {
                shownVersion = version;
                if (who != null) Clear();
                nextState = 0f;
                dirty = true;
            }
            if (Time.unscaledTime >= nextState)
            {
                nextState = Time.unscaledTime + 0.5f;
                LookForWolves(me);
                ShowShareWolf();
                if (who != null) ShowPerson();
                else status.text = !CoopTrade.Began ? Loc.Format("trade.ui.waits", friend.PlayerName) : Loc.Get("trade2.friend");
            }
            if (!dirty) return;
            dirty = false;
            Redraw(me);
        }

        private void ShowPerson()
        {
            var d = who.Data;
            status.text = d.joined
                ? Loc.Format("person.ui.state", Loc.Get("person.talent." + (int)d.talent), Loc.Get(d.brave ? "person.brave" : "person.careful"),
                    Mathf.RoundToInt(d.health / TribeSettings.Instance.maxHealth * 100f), Mathf.RoundToInt(d.fed), who.Activity) + " " + Loc.Get(PersonBrain.TrustKey(d.trust)) + "."
                : d.visitor ? Loc.Get("person.ui.visitor") : Loc.Get(who.Grateful(GameSession.MyKey()) ? "person.ui.grateful" : d.hurt ? "person.ui.needherb" : "person.ui.needfood");
            orders.SetActive(d.joined);
            askFor.gameObject.SetActive(d.joined);
            for (int i = 0; i < jobButtons.Length; i++)
            {
                jobButtons[i].gameObject.SetActive(d.joined);
                jobButtons[i].interactable = (int)d.job != i;
            }
            for (int i = 0; i < orderButtons.Length; i++) orderButtons[i].interactable = (int)d.order != i;
        }

        /// <summary>My wolf is tame to this friend too: here I say whether it listens to them.</summary>
        private void ShowShareWolf()
        {
            bool? heeds = friend != null && CompanionOrders.Head != null ? CompanionOrders.Head.Heeds(friend) : null;
            shareWolf.gameObject.SetActive(heeds.HasValue);
            if (heeds.HasValue) shareWolf.SetLabel(Loc.Format(heeds.Value ? "trade.ui.wolf.on" : "trade.ui.wolf.off", friend.PlayerName));
        }

        private void ShareWolf()
        {
            var wolf = CompanionOrders.Head;
            if (friend != null && wolf != null && wolf.Heeds(friend) is bool heeds) wolf.Share(friend, !heeds);
            nextState = 0f;
        }

        /// <summary>A tame wolf close by can go along: mine unless it sits in my bag, where it has its own slot, and theirs.</summary>
        private void LookForWolves(PlayerContext me)
        {
            float near = TribeSettings.Instance.wolfNear;
            bool my = !Carries && CompanionBrain.Closest(c => c.Decides, me.transform.position, near) != null;
            bool their = who != null ? CompanionBrain.Of(who, near) != null : CoopTrade.TheirWolf;
            if (my == mine.HasWolf && their == theirs.HasWolf) return;
            if (!my && !Carries) mine.Wolf = false;
            if (!their) theirs.Wolf = false;
            mine.HasWolf = my; theirs.HasWolf = their;
            dirty = true;
        }

        private bool Carries => spawner != null && spawner.CarriesTame;

        private PersonBrain.Deal ThisDeal(Inventory bag)
        {
            var deal = new PersonBrain.Deal
            { give = Picked(mine, bag), take = who != null ? Picked(theirs, who.Bag) : new List<StackSave>(), giveWolf = mine.Wolf, takeWolf = theirs.Wolf };
            foreach (var line in mine.Know) deal.give.Add(Knowledge.Thing(line));
            foreach (var line in theirs.Know) deal.take.Add(Knowledge.Thing(line));
            return deal;
        }

        private static float Creativity => PlayerContext.Local.Skills.Model.Level01(Skill.Creativity);

        // ---------- Drawing ----------

        private void Redraw(PlayerContext me)
        {
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            string was = selected != null && selected.transform.IsChildOf(stage) ? selected.name : null;
            var bag = me.Bag.Inventory;
            var db = me.Bag.Database;
            float mineAt = mine.Scroll.verticalNormalizedPosition, theirsAt = theirs.Scroll.verticalNormalizedPosition;
            Empty(mine.Laid); Empty(mine.Grid); Empty(theirs.Laid); Empty(theirs.Grid);

            amount.SetLabel(Loc.Get(whole ? "person.ui.all" : "person.ui.one"));
            Tabs(mine, "");
            Tabs(theirs, friend != null ? Loc.Format("trade2.askfor", friend.PlayerName) : "");
            DrawMyBag(me, bag);
            if (who != null) DrawPersonBag(me);
            else DrawAsking(me, db);
            DrawLaid(me, bag, db);
            Judge(me, bag, db);
            mine.Scroll.verticalNormalizedPosition = mineAt;
            theirs.Scroll.verticalNormalizedPosition = theirsAt;

            // keyboard and gamepad stay where they were
            if (was == null) return;
            foreach (var b in stage.GetComponentsInChildren<Selectable>())
                if (b.name == was) { events.SetSelectedGameObject(b.gameObject); break; }
        }

        private static void Empty(RectTransform grid)
        {
            for (int i = grid.childCount - 1; i >= 0; i--)
            {
                var child = grid.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private static void Tabs(Side side, string ask)
        {
            side.AskLabel.text = ask;
            side.AskLabel.gameObject.SetActive(ask.Length > 0);
            side.Things.enabled = !side.ShowLore;
            side.Lore.enabled = side.ShowLore;
            var cells = side.Grid.GetComponent<GridLayoutGroup>();
            cells.cellSize = side.ShowLore ? new Vector2(301f, 62f) : new Vector2(Tile, Tile);
        }

        private void DrawMyBag(PlayerContext me, Inventory bag)
        {
            if (!mine.ShowLore)
            {
                if (mine.HasWolf) WolfTile(mine.Grid, "my-wolf", mine.Wolf, () => PickWolf(mine), mine);
                for (int i = 0; i < bag.SlotCount; i++)
                {
                    var s = bag[i];
                    int slot = i;
                    if (s == null || s.item == null) continue;
                    if (spawner != null && spawner.IsCarried(s.item)) { WolfTile(mine.Grid, "my-wolf", mine.Wolf, () => PickWolf(mine), mine); continue; }
                    mine.Picked.TryGetValue(i, out int picked);
                    int left = s.count - picked;
                    var tile = Thing(mine.Grid, "m" + i, s.item, left > 1 ? left.ToString() : "", left > 0 ? Back : new Color(1f, 1f, 1f, 0.05f),
                        () => Pick(mine, bag, slot, whole || Shift), () => Pick(mine, bag, slot, true), Loc.Format("trade2.kg", ItemKnowledge.Name(s.item), s.item.weightKg));
                    if (left <= 0) Fade(tile);
                }
                return;
            }
            string knows = who != null ? who.Knows : CoopTrade.TheirKnows;
            Lore(mine, me, Knowledge.Mine(), knows, "m", true);
        }

        private void DrawPersonBag(PlayerContext me)
        {
            if (theirs.ShowLore) { Lore(theirs, me, who.Knows, Knowledge.Mine(), "t", false); return; }
            var bag = who.Bag;
            if (theirs.HasWolf) WolfTile(theirs.Grid, "their-wolf", theirs.Wolf, () => PickWolf(theirs), theirs);
            for (int i = 0; i < bag.SlotCount; i++)
            {
                var s = bag[i];
                int slot = i;
                if (s == null || s.item == null) continue;
                theirs.Picked.TryGetValue(i, out int picked);
                int left = s.count - picked;
                var tile = Thing(theirs.Grid, "t" + i, s.item, left > 1 ? left.ToString() : "", left > 0 ? Back : new Color(1f, 1f, 1f, 0.05f),
                    () => Pick(theirs, bag, slot, whole || Shift), () => Pick(theirs, bag, slot, true), Loc.Format("trade2.kg", ItemKnowledge.Name(s.item), s.item.weightKg));
                if (left <= 0) Fade(tile);
            }
        }

        /// <summary>Another player's bag is theirs; from here things and know-how are asked of them.</summary>
        private void DrawAsking(PlayerContext me, ItemDatabase db)
        {
            if (!theirs.ShowLore)
            {
                foreach (var item in db.items)
                {
                    if (item == null || spawner != null && item == spawner.WolfItem) continue;
                    var it = item;
                    int n = Asked(it.id);
                    var tile = Thing(theirs.Grid, "ask" + it.id, it, n > 0 ? n.ToString() : "", n > 0 ? UIFactory.Ember : Back,
                        () => Ask(it.id, whole || Shift ? n + 5 : n + 1), () => Ask(it.id, n + 5), Loc.Format("trade2.askhint", friend.PlayerName, ItemKnowledge.Name(it)));
                }
                return;
            }
            var mineNow = Lines(Knowledge.Mine());
            foreach (var line in Lines(CoopTrade.TheirKnows))
            {
                if (mineNow.Contains(line) || !Describe(me, line, false, out string title, out string about)) continue;
                string id = Knowledge.Traded + line, l = line;
                int n = Asked(id);
                Entry(theirs.Grid, "ask" + line, title, n > 0 ? Loc.Get("trade2.asked") : about, true, () => Ask(id, n > 0 ? 0 : 1));
            }
        }

        private void Lore(Side side, PlayerContext me, string from, string other, string prefix, bool giving)
        {
            var theyKnow = Lines(other);
            var lines = new List<string>(Lines(from));
            lines.Sort((a, b) => theyKnow.Contains(a).CompareTo(theyKnow.Contains(b))); // what is new first
            foreach (var line in lines)
            {
                if (!Describe(me, line, giving, out string title, out string about)) continue;
                bool known = theyKnow.Contains(line), early = !known && !Ready(me, line, giving), laid = side.Know.Contains(line);
                if (known) about = giving ? Loc.Format("trade2.theyknow", theirs.Name.text) : Loc.Get("trade2.youknow");
                else if (early) about = Loc.Get("trade2.early");
                else if (laid) about = Loc.Get("trade2.onhide");
                string l = line;
                Entry(side.Grid, prefix + line, title, about, !known && !early, () => Teach(side, l));
            }
        }

        private static HashSet<string> Lines(string knowledge)
        {
            var set = new HashSet<string>();
            foreach (var line in (knowledge ?? "").Split('\n')) if (line.Length > 1) set.Add(line);
            return set;
        }

        /// <summary>What to call a piece of knowledge. A food the player does not know yet keeps its unknown name.</summary>
        private static bool Describe(PlayerContext me, string line, bool giving, out string title, out string about)
        {
            title = about = null;
            string id = line.Substring(1);
            if (line[0] == 'r')
            {
                var recipe = me.GetComponent<CraftingSystem>().Book.FindRecipe(id);
                if (recipe == null) return false;
                title = recipe.Title;
                about = Loc.Get("trade2.idea");
                return true;
            }
            var item = me.Bag.Database.Get(id);
            if (item == null) return false;
            title = giving ? item.Title : ItemKnowledge.Name(item);
            about = Loc.Get(giving || ItemKnowledge.IsKnown(item) ? item.Poisonous ? "trade2.food.bad" : "trade2.food.good" : "trade2.food.unknown");
            return true;
        }

        /// <summary>An idea can only be taken in after the ones before it (foods any time).</summary>
        private bool Ready(PlayerContext me, string line, bool giving)
        {
            if (line[0] != 'r' || who == null && giving) return true; // a friend's own game sorts that out
            var book = giving ? who.Book : me.GetComponent<CraftingSystem>().Book;
            return book.CanDiscover(book.FindRecipe(line.Substring(1)));
        }

        private void DrawLaid(PlayerContext me, Inventory bag, ItemDatabase db)
        {
            // what I give
            if (mine.Wolf) WolfTile(mine.Laid, "laid-wolf", true, () => PickWolf(mine), mine);
            var given = new Dictionary<string, int>();
            foreach (var p in mine.Picked)
            {
                if (p.Key >= bag.SlotCount || bag[p.Key] == null) continue;
                var item = bag[p.Key].item;
                int slot = p.Key;
                given.TryGetValue(item.id, out int n);
                given[item.id] = n + p.Value;
                Thing(mine.Laid, "give" + slot, item, p.Value > 1 ? p.Value.ToString() : "", new Color(0f, 0f, 0f, 0f),
                    () => TakeBack(mine, slot, whole || Shift), () => TakeBack(mine, slot, true), Loc.Format("trade2.takeback", ItemKnowledge.Name(item)));
            }
            foreach (var line in mine.Know) LaidKnow(mine, me, line, true);
            // what they ask of me, until it lies there
            foreach (var ask in CoopTrade.TheirAsks)
            {
                if (friend == null) break;
                if (Knowledge.Is(ask))
                {
                    string line = ask.item.Substring(Knowledge.Traded.Length);
                    if (line.Length > 1 && !mine.Know.Contains(line) && Describe(me, line, true, out string title, out _))
                        Ghost(mine.Laid, "want" + line, null, Loc.Format("trade2.theyask", title), () => { if (Lines(Knowledge.Mine()).Contains(line)) Teach(mine, line); });
                    continue;
                }
                var item = db.Get(ask.item);
                given.TryGetValue(ask.item ?? "", out int have);
                if (item == null || have >= ask.count) continue;
                int missing = ask.count - have;
                Ghost(mine.Laid, "want" + ask.item, item, Loc.Format("trade2.theyask.n", missing), () => Give(bag, item, missing));
            }

            // what I get
            if (friend == null)
            {
                if (theirs.Wolf) WolfTile(theirs.Laid, "laid-wolf2", true, () => PickWolf(theirs), theirs);
                foreach (var p in theirs.Picked)
                {
                    if (p.Key >= who.Bag.SlotCount || who.Bag[p.Key] == null) continue;
                    var item = who.Bag[p.Key].item;
                    int slot = p.Key;
                    Thing(theirs.Laid, "take" + slot, item, p.Value > 1 ? p.Value.ToString() : "", new Color(0f, 0f, 0f, 0f),
                        () => TakeBack(theirs, slot, whole || Shift), () => TakeBack(theirs, slot, true), Loc.Format("trade2.takeback", ItemKnowledge.Name(item)));
                }
                foreach (var line in theirs.Know) LaidKnow(theirs, me, line, false);
                return;
            }
            if (CoopTrade.TheirWolf) WolfTile(theirs.Laid, "laid-wolf2", CoopTrade.TheyAgree, null, theirs);
            var shown = new Dictionary<string, int>();
            foreach (var s in CoopTrade.Theirs)
            {
                if (Knowledge.Is(s))
                {
                    string line = s.item.Substring(Knowledge.Traded.Length);
                    shown[s.item] = 1;
                    if (line.Length > 1 && Describe(me, line, false, out string title, out string about)) Note(theirs.Laid, "got" + line, title, about, null);
                    continue;
                }
                var item = db.Get(s.item);
                if (item == null) continue;
                shown.TryGetValue(item.id, out int n);
                shown[item.id] = n + s.count;
                Thing(theirs.Laid, "got" + item.id, item, s.count > 1 ? s.count.ToString() : "", new Color(0f, 0f, 0f, 0f), null, null, ItemKnowledge.Name(item));
            }
            foreach (var ask in CoopTrade.Asks)
            {
                shown.TryGetValue(ask.item, out int have);
                if (have >= ask.count) continue;
                string id = ask.item;
                if (Knowledge.Is(ask))
                {
                    if (Describe(me, id.Substring(Knowledge.Traded.Length), false, out string title, out _))
                        Ghost(theirs.Laid, "mywant" + id, null, Loc.Format("trade2.youask", title), () => Ask(id, 0));
                    continue;
                }
                var item = db.Get(id);
                if (item != null) Ghost(theirs.Laid, "mywant" + id, item, Loc.Format("trade2.youask.n", ask.count - have), () => Ask(id, 0));
            }
        }

        private void LaidKnow(Side side, PlayerContext me, string line, bool giving)
        {
            if (Describe(me, line, giving, out string title, out string about)) Note(side.Laid, "know" + line, title, about, () => Teach(side, line));
        }

        /// <summary>The verdict, the balance, the weights and whether the big button can be held.</summary>
        private void Judge(PlayerContext me, Inventory bag, ItemDatabase db)
        {
            var deal = ThisDeal(bag);
            bool some = deal.give.Count + deal.take.Count > 0 || mine.Wolf || theirs.Wolf;
            var label = swap.GetComponentInChildren<TextMeshProUGUI>();
            float given = Weight(deal.give, db), taken = Weight(friend != null ? CoopTrade.Theirs : deal.take, db);
            Carried(mine, bag.TotalWeight - (CoopTrade.Agreed && friend != null ? 0f : given) + taken, bag.MaxWeightKg);
            if (who != null) Carried(theirs, who.Bag.TotalWeight - taken + given, who.Bag.MaxWeightKg);
            else Carried(theirs, 0f, 0f);
            hold.Instant = false;
            verdict.color = UIFactory.Ink;
            wantedAngle = 0f;
            if (who != null)
            {
                bool grateful = who.Grateful(GameSession.MyKey());
                bool fair = who.Fair(deal, Creativity, grateful);
                label.text = Loc.Get("trade2.hold.swap");
                swap.interactable = some && fair;
                if (who.Data.joined) verdict.text = some ? Loc.Get("trade2.ours") : Loc.Get("trade2.lay");
                else
                {
                    who.Weigh(deal, Creativity, grateful, out float got, out float wanted);
                    if (some) wantedAngle = Mathf.Clamp((got - wanted) * 2f, -14f, 14f); // the heavier side goes down
                    verdict.text = Loc.Get(!some ? "trade2.lay" : !fair ? got < wanted * 0.5f ? "trade2.muchmore" : "trade2.more" : got > wanted * 1.4f + 1f ? "trade2.generous" : "trade2.fair");
                    if (some) verdict.color = fair ? Moss : Refused;
                }
            }
            else
            {
                if (!CoopTrade.Agreed) CoopTrade.Offer(deal.give, deal.giveWolf);
                label.text = Loc.Get(CoopTrade.Agreed ? "trade.ui.takeback" : "trade2.hold.agree");
                hold.Instant = CoopTrade.Agreed;
                swap.interactable = CoopTrade.Began && (CoopTrade.Agreed || some || CoopTrade.Theirs.Count > 0 || CoopTrade.TheirWolf);
                verdict.text = !CoopTrade.Began ? Loc.Format("trade.ui.waits", friend.PlayerName) : CoopTrade.Agreed ? Loc.Format("trade.ui.agreed", friend.PlayerName)
                    : CoopTrade.TheyAgree ? Loc.Format("trade.ui.theyagree", friend.PlayerName) : Loc.Get(some ? "trade2.whenright" : "trade2.both");
                if (CoopTrade.TheyAgree) verdict.color = Moss;
            }
            swapDisc.color = new Color(0.44f, 0.21f, 0.08f);
        }

        private static float Weight(List<StackSave> things, ItemDatabase db)
        {
            float kg = 0f;
            foreach (var s in things) if (!Knowledge.Is(s) && db.Get(s.item) is ItemDefinition item) kg += item.weightKg * s.count;
            return kg;
        }

        private static void Carried(Side side, float kg, float max)
        {
            side.Bar.transform.parent.gameObject.SetActive(max > 0f);
            side.Weight.text = max > 0f ? Loc.Format("trade2.carries", kg, max) : "";
            if (max <= 0f) return;
            side.Bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(kg / max), 1f);
            side.Bar.color = kg > max ? Refused : Tan;
        }

        // ---------- Tiles ----------

        private static bool Shift => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

        private Button Thing(RectTransform grid, string name, ItemDefinition item, string count, Color back, System.Action click, System.Action all, string hint)
        {
            var b = Flat(name, grid, back, UIFactory.White, click);
            var icon = UIFactory.Image("Icon", b.transform, item != null && item.icon != null ? Color.white : item != null ? item.iconColor : Color.white, item != null ? item.icon : null);
            icon.preserveAspect = true;
            icon.rectTransform.Stretch(7f);
            var n = UIFactory.Text("Count", b.transform, count, 19f, UIFactory.Ink, TextAlignmentOptions.BottomRight);
            n.fontStyle = FontStyles.Bold;
            n.rectTransform.Stretch(4f);
            if (all != null) b.gameObject.AddComponent<SecondClick>().Done = all;
            Hint(b, hint);
            return b;
        }

        private static void Fade(Button tile) => tile.gameObject.AddComponent<CanvasGroup>().alpha = 0.3f;

        private void WolfTile(RectTransform grid, string name, bool picked, System.Action click, Side side)
        {
            var item = spawner != null ? spawner.WolfItem : null;
            Thing(grid, name, item, Loc.Get("person.ui.wolf"), grid == side.Laid ? new Color(0f, 0f, 0f, 0f) : picked ? UIFactory.Ember : Back, click, null, Loc.Get("person.ui.wolf"));
        }

        /// <summary>Something asked for and not yet laid down.</summary>
        private void Ghost(RectTransform grid, string name, ItemDefinition item, string text, System.Action click)
        {
            var b = Flat(name, grid, new Color(0.95f, 0.85f, 0.68f, 0.16f), UIFactory.SlotFrame, click);
            if (item != null)
            {
                var icon = UIFactory.Image("Icon", b.transform, new Color(1f, 1f, 1f, 0.4f), item.icon);
                icon.preserveAspect = true;
                icon.rectTransform.Stretch(14f);
            }
            var t = UIFactory.Text("Text", b.transform, text, 14f, UIFactory.Ink, item != null ? TextAlignmentOptions.Bottom : TextAlignmentOptions.Center);
            t.rectTransform.Stretch(5f);
            Hint(b, text);
        }

        /// <summary>A strip of bark with a piece of knowledge, lying on a skin.</summary>
        private void Note(RectTransform grid, string name, string title, string about, System.Action click)
        {
            var b = Flat(name, grid, Bark, UIFactory.White, click);
            var t = UIFactory.Text("Text", b.transform, title, 16f, BarkInk);
            t.rectTransform.Stretch(6f);
            t.enableAutoSizing = true;
            t.fontSizeMin = 11f; t.fontSizeMax = 17f;
            Hint(b, title + ": " + about);
        }

        /// <summary>A line in a know-how list.</summary>
        private static void Entry(RectTransform grid, string name, string title, string about, bool open, System.Action click)
        {
            var b = Flat(name, grid, Back, UIFactory.White, click);
            b.interactable = open;
            var t = UIFactory.Text("Text", b.transform, title + "\n<size=14><color=#B3A48C>" + about + "</color></size>", 17f, UIFactory.Ink, TextAlignmentOptions.MidlineLeft);
            t.rectTransform.Stretch(10f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            if (!open) b.gameObject.AddComponent<CanvasGroup>().alpha = 0.6f;
        }

        /// <summary>Pointing at a tile (or selecting it) names it at the bottom.</summary>
        private void Hint(Button b, string text)
        {
            var trigger = b.gameObject.AddComponent<EventTrigger>();
            foreach (var on in new[] { EventTriggerType.PointerEnter, EventTriggerType.Select })
            {
                var entry = new EventTrigger.Entry { eventID = on };
                entry.callback.AddListener(_ => tip.text = text);
                trigger.triggers.Add(entry);
            }
        }

        // ---------- Picking ----------

        private bool Locked => friend != null && CoopTrade.Agreed;

        private void PickWolf(Side side)
        {
            if (Locked) return;
            if (side == mine && !mine.HasWolf && !Carries) { GameEvents.Message(Loc.Get("msg.wolf.nogive"), MessageKind.Denied); return; }
            side.Wolf = !side.Wolf;
            dirty = true;
        }

        private void Pick(Side side, Inventory bag, int slot, bool all)
        {
            if (Locked || slot >= bag.SlotCount || bag[slot] == null) return;
            side.Picked.TryGetValue(slot, out int n);
            if (n >= bag[slot].count) return;
            side.Picked[slot] = all ? bag[slot].count : n + 1;
            dirty = true;
        }

        private void TakeBack(Side side, int slot, bool all)
        {
            if (Locked || !side.Picked.TryGetValue(slot, out int n)) return;
            if (all || n <= 1) side.Picked.Remove(slot);
            else side.Picked[slot] = n - 1;
            dirty = true;
        }

        private void Teach(Side side, string line)
        {
            if (Locked) return;
            if (!side.Know.Remove(line)) side.Know.Add(line);
            dirty = true;
        }

        /// <summary>Lays down what the other one asked for, as far as I have it.</summary>
        private void Give(Inventory bag, ItemDefinition item, int count)
        {
            for (int i = 0; i < bag.SlotCount && count > 0; i++)
            {
                if (bag[i] == null || bag[i].item != item) continue;
                mine.Picked.TryGetValue(i, out int have);
                int more = Mathf.Min(count, bag[i].count - have);
                if (more <= 0 || Locked) continue;
                mine.Picked[i] = have + more;
                count -= more;
                dirty = true;
            }
        }

        private static int Asked(string id)
        {
            var a = CoopTrade.Asks.Find(s => s.item == id);
            return a != null ? a.count : 0;
        }

        private void Ask(string id, int count)
        {
            if (Locked) return;
            var asks = new List<StackSave>(CoopTrade.Asks);
            int i = asks.FindIndex(s => s.item == id);
            if (i < 0 && count > 0 && asks.Count < TradeDesk.MaxStacks) asks.Add(new StackSave { item = id, count = count });
            else if (i >= 0 && count <= 0) asks.RemoveAt(i);
            else if (i >= 0) asks[i] = new StackSave { item = id, count = Mathf.Min(count, 99) };
            CoopTrade.Ask(asks);
            dirty = true;
        }

        private static List<StackSave> Picked(Side side, Inventory bag)
        {
            var list = new List<StackSave>();
            foreach (var p in side.Picked)
            {
                if (p.Key >= bag.SlotCount || bag[p.Key] == null) continue;
                var s = bag[p.Key].ToSave();
                s.count = Mathf.Min(p.Value, s.count);
                list.Add(s);
            }
            return list;
        }

        private void Swap()
        {
            if (Locked) { CoopTrade.TakeBack(); return; }
            var me = PlayerContext.Local;
            var bag = me.Bag.Inventory;
            var deal = ThisDeal(bag);
            // the last slots first: taking a basket out moves the slots after it
            var slots = new List<KeyValuePair<int, int>>(mine.Picked);
            slots.Sort((a, b) => b.Key.CompareTo(a.Key));
            // a carried pup stands up first and walks over
            if (deal.giveWolf && Carries && spawner.PutDown(me) == null) { GameEvents.Message(Loc.Get("msg.person.trade.gone"), MessageKind.Denied); return; }
            float creativity = Creativity;
            deal.give.RemoveAll(s => !Knowledge.Is(s)); // knowledge is not taken out of anything
            foreach (var p in slots)
            {
                var taken = p.Key < bag.SlotCount && bag[p.Key] != null ? bag.TakeSlot(p.Key, p.Value) : null;
                if (taken != null) deal.give.Add(taken.ToSave());
            }
            if (who != null) who.Offer(deal, creativity);
            else CoopTrade.Agree(deal.give, deal.giveWolf);
            Clear();
        }
    }
}

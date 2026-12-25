using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Net;
using LastEmber.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// Talking to a person: your bag on the left, theirs on the right. Pick things on both sides and swap;
    /// below, what to ask of them and telling each other what you know.
    /// Another player: each picks from their own bag, sees what the other offers, and it is swapped once both agree.
    /// A tame wolf standing by goes along like any other thing.
    /// </summary>
    public class PersonPanel : MonoBehaviour
    {
        private const float Cell = 66f, Gap = 8f, Width = 6 * Cell + 5 * Gap, MaxDistance = 6f;
        private static readonly Color Empty = new Color(0.62f, 0.58f, 0.52f, 0.9f);

        private class Side
        {
            public RectTransform Grid;
            public TextMeshProUGUI Label;
            public readonly Dictionary<int, int> Picked = new Dictionary<int, int>(); // slot -> how many
            public bool HasWolf, Wolf; // one stands by; it goes along
        }

        private PersonBrain who; // one of these two
        private CoopAvatar friend;
        private AnimalSpawner spawner;
        private Side mine, theirs;
        private TextMeshProUGUI title, state;
        private Button swap, amount, ask, shareWolf;
        private GameObject orders, jobs;
        private readonly Button[] jobButtons = new Button[8];
        private readonly Button[] orderButtons = new Button[3];
        private bool whole, dirty;
        private int shownVersion;
        private float nextState;

        public bool Showing => gameObject.activeSelf;

        public static PersonPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("Person", parent).Stretch();
            var shade = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.55f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            var p = root.gameObject.AddComponent<PersonPanel>();
            p.Build(root);
            root.gameObject.SetActive(false);
            return p;
        }

        private void Build(RectTransform root)
        {
            var panel = UIFactory.Panel("Panel", root, new Vector2(1060f, 824f), " ");
            title = panel.Find("Title").GetComponent<TextMeshProUGUI>();
            state = UIFactory.Text("State", panel, "", 18f, UIFactory.InkDim);
            state.rectTransform.Anchor(new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(-80f, 28f));
            mine = MakeSide(panel, 0f, 40f);
            theirs = MakeSide(panel, 1f, -40f);

            var row = MakeRow(panel, 220f);
            swap = UIFactory.Button("Swap", row, "", Swap, 300f, 52f, 22f);
            amount = UIFactory.Button("Amount", row, "", () => { whole = !whole; dirty = true; }, 300f, 52f, 19f);
            UIFactory.Button("Clear", row, Loc.Get("person.ui.clear"), Clear, 200f, 52f, 19f);

            row = MakeRow(panel, 156f);
            orders = row.gameObject;
            for (int i = 0; i < orderButtons.Length; i++)
            {
                var order = (PersonOrder)i;
                orderButtons[i] = UIFactory.Button("Order" + i, row, Loc.Get("person.ui.order." + i), () => { who.Order(order); nextState = 0f; }, 267f, 52f, 19f);
            }

            row = MakeRow(panel, 92f);
            jobs = row.gameObject;
            for (int i = 0; i < jobButtons.Length; i++)
            {
                var job = (PersonJob)i;
                jobButtons[i] = UIFactory.Button("Job" + i, row, Loc.Get("person.job." + i), () => { who.Employ(job); nextState = 0f; }, i == 0 ? 158f : 105f, 52f, 16f);
            }

            row = MakeRow(panel, 28f);
            UIFactory.Button("Tell", row, Loc.Get("person.ui.tell"), Tell, 300f, 52f, 19f);
            ask = UIFactory.Button("Ask", row, Loc.Get("person.ui.ask"), () => who.AskThem(), 300f, 52f, 19f);
            shareWolf = UIFactory.Button("ShareWolf", row, "", ShareWolf, 420f, 52f, 17f);
            UIFactory.Button("Close", row, Loc.Get("ui.close"), Close, 200f, 52f, 19f);
        }

        private static RectTransform MakeRow(RectTransform panel, float y)
        {
            var row = UIFactory.Rect("Row", panel).Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(980f, 52f));
            UIFactory.HorizontalList(row, 12f, TextAnchor.MiddleCenter);
            return row;
        }

        private static Side MakeSide(RectTransform panel, float edge, float x)
        {
            var side = new Side { Label = UIFactory.Text("Label", panel, "", 19f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft) };
            var corner = new Vector2(edge, 1f);
            side.Label.rectTransform.Anchor(corner, corner, corner, new Vector2(x, -112f), new Vector2(Width, 28f));
            var image = UIFactory.Image("Viewport", panel, new Color(0f, 0f, 0f, 0.2f));
            image.raycastTarget = true; // catches the wheel between slots
            var viewport = image.rectTransform.Anchor(corner, corner, corner, new Vector2(x, -146f), new Vector2(Width, 5 * Cell + 5 * Gap));
            viewport.gameObject.AddComponent<RectMask2D>();
            side.Grid = UIFactory.Rect("Grid", viewport).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(Width, 0f));
            var cells = side.Grid.gameObject.AddComponent<GridLayoutGroup>();
            cells.cellSize = new Vector2(Cell, Cell);
            cells.spacing = new Vector2(Gap, Gap);
            side.Grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = side.Grid;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;
            return side;
        }

        public void Open(PersonBrain person)
        {
            who = person;
            friend = null;
            title.text = person.Data.joined ? person.Data.name : person.GetDisplayName(PlayerContext.Local);
            Open();
        }

        public void Open(CoopAvatar player)
        {
            friend = player;
            who = null;
            title.text = player.PlayerName;
            CoopTrade.OnBack += PickAgain;
            Open();
        }

        private void Open()
        {
            gameObject.SetActive(true);
            if (spawner == null) spawner = FindAnyObjectByType<AnimalSpawner>();
            bool person = who != null;
            orders.SetActive(person);
            jobs.SetActive(person);
            ask.gameObject.SetActive(person);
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
                else state.text = !CoopTrade.Began ? Loc.Format("trade.ui.waits", friend.PlayerName) : CoopTrade.Agreed ? Loc.Format("trade.ui.agreed", friend.PlayerName)
                    : Loc.Format(CoopTrade.TheyAgree ? "trade.ui.theyagree" : "trade.ui.pick", friend.PlayerName);
            }
            if (!dirty) return;
            dirty = false;
            Draw(mine, me.Bag.Inventory, Loc.Get("person.ui.mine"));
            if (who != null) Draw(theirs, who.Bag, title.text);
            else DrawOffer(me.Bag.Database);
            amount.SetLabel(Loc.Get(whole ? "person.ui.all" : "person.ui.one"));
            var deal = ThisDeal(me.Bag.Inventory);
            bool some = mine.Picked.Count + theirs.Picked.Count > 0 || mine.Wolf || theirs.Wolf;
            if (who != null)
            {
                swap.SetLabel(Loc.Get(who.Data.joined ? "person.ui.share" : "person.ui.swap"));
                swap.interactable = some && who.Fair(deal, Creativity);
                return;
            }
            if (!CoopTrade.Agreed) CoopTrade.Offer(deal.give, deal.giveWolf);
            swap.SetLabel(Loc.Get(CoopTrade.Agreed ? "trade.ui.takeback" : "trade.ui.agree"));
            swap.interactable = CoopTrade.Began && (CoopTrade.Agreed || some || CoopTrade.Theirs.Count > 0 || CoopTrade.TheirWolf);
        }

        private void ShowPerson()
        {
            var d = who.Data;
            state.text = d.joined
                ? Loc.Format("person.ui.state", Loc.Get("person.talent." + (int)d.talent), Loc.Get(d.brave ? "person.brave" : "person.careful"),
                    Mathf.RoundToInt(d.health / TribeSettings.Instance.maxHealth * 100f), Mathf.RoundToInt(d.fed), Loc.Get("person.order." + (int)d.order))
                : Loc.Get(d.hurt ? "person.ui.needherb" : "person.ui.needfood");
            orders.SetActive(d.joined);
            jobs.SetActive(d.joined);
            for (int i = 0; i < jobButtons.Length; i++) jobButtons[i].interactable = (int)d.job != i;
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

        private PersonBrain.Deal ThisDeal(Inventory bag) => new PersonBrain.Deal
        { give = Picked(mine, bag), take = who != null ? Picked(theirs, who.Bag) : new List<StackSave>(), giveWolf = mine.Wolf, takeWolf = theirs.Wolf };

        private static float Creativity => PlayerContext.Local.Skills.Model.Level01(Skill.Creativity);

        private void Draw(Side side, Inventory bag, string name)
        {
            side.Label.text = Loc.Format("person.ui.weight", name, bag.TotalWeight, bag.MaxWeightKg);
            for (int i = side.Grid.childCount - 1; i >= 0; i--) Destroy(side.Grid.GetChild(i).gameObject);
            if (side.HasWolf) WolfCell(side, () => PickWolf(side));
            for (int i = 0; i < bag.SlotCount; i++)
            {
                var s = bag[i];
                int slot = i;
                if (s == null || s.item == null) { Thing(side, null, "", false, null); continue; }
                if (side == mine && spawner != null && spawner.IsCarried(s.item)) { WolfCell(side, () => PickWolf(side)); continue; }
                side.Picked.TryGetValue(i, out int picked);
                Thing(side, s.item, picked > 0 ? $"{picked}/{s.count}" : s.count > 1 ? s.count.ToString() : "", picked > 0, () => Pick(side, bag, slot));
            }
        }

        /// <summary>What the other player would give.</summary>
        private void DrawOffer(ItemDatabase db)
        {
            theirs.Label.text = Loc.Format("trade.ui.theirs", title.text);
            for (int i = theirs.Grid.childCount - 1; i >= 0; i--) Destroy(theirs.Grid.GetChild(i).gameObject);
            if (CoopTrade.TheirWolf) WolfCell(theirs, null);
            foreach (var s in CoopTrade.Theirs)
            {
                var item = db.Get(s.item);
                if (item != null) Thing(theirs, item, s.count > 1 ? s.count.ToString() : "", CoopTrade.TheyAgree, null);
            }
        }

        private void WolfCell(Side side, UnityEngine.Events.UnityAction pick) =>
            Thing(side, spawner != null ? spawner.WolfItem : null, Loc.Get("person.ui.wolf"), side.Wolf || pick == null && CoopTrade.TheyAgree, pick);

        private static void Thing(Side side, ItemDefinition item, string text, bool picked, UnityEngine.Events.UnityAction pick)
        {
            var frame = UIFactory.Image("Slot", side.Grid, picked ? UIFactory.Ember : Empty, UIFactory.SlotFrame);
            if (item == null) return;
            if (pick != null)
            {
                frame.raycastTarget = true;
                frame.gameObject.AddComponent<Button>().onClick.AddListener(pick);
            }
            var icon = UIFactory.Image("Icon", frame.rectTransform, item.icon != null ? Color.white : item.iconColor, item.icon);
            icon.preserveAspect = true;
            icon.rectTransform.Stretch(7f);
            var count = UIFactory.Text("Count", frame.rectTransform, text, 16f, UIFactory.Ink, TextAlignmentOptions.BottomRight);
            count.rectTransform.Stretch(5f);
        }

        private bool Locked => friend != null && CoopTrade.Agreed;

        private void PickWolf(Side side)
        {
            if (Locked) return;
            if (side == mine && !mine.HasWolf && !Carries) { GameEvents.Message(Loc.Get("msg.wolf.nogive"), MessageKind.Denied); return; }
            side.Wolf = !side.Wolf;
            dirty = true;
        }

        /// <summary>One more of it (or the whole stack); past the last one it is taken back.</summary>
        private void Pick(Side side, Inventory bag, int slot)
        {
            if (Locked || slot >= bag.SlotCount || bag[slot] == null) return;
            side.Picked.TryGetValue(slot, out int n);
            int next = n >= bag[slot].count ? 0 : whole ? bag[slot].count : n + 1;
            if (next == 0) side.Picked.Remove(slot);
            else side.Picked[slot] = next;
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
            deal.give.Clear();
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

using System;
using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>Swapping with another player: this computer's side of it, and on the host the <see cref="TradeDesk"/> both talk to.</summary>
    public class CoopTrade : MonoBehaviour
    {
        private const string ToDesk = "trade", FromDesk = "traded";
        private const float Range = 8f, AskAgainSeconds = 15f;

        /// <summary>The window is asked for (the UI opens it).</summary>
        public static event Action<CoopAvatar> OnOpen;
        /// <summary>My things came back because the other one changed something: the window picks them again.</summary>
        public static event Action<List<StackSave>> OnBack;

        /// <summary>Who I trade with; null = nobody.</summary>
        public static CoopAvatar Friend { get; private set; }
        /// <summary>The other one has opened their window too.</summary>
        public static bool Began { get; private set; }
        public static bool Agreed { get; private set; }
        public static bool TheyAgree { get; private set; }
        public static bool TheirWolf { get; private set; }
        public static List<StackSave> Theirs { get; private set; } = new List<StackSave>();
        /// <summary>What they would like from me, and what I asked of them.</summary>
        public static List<StackSave> TheirAsks { get; private set; } = new List<StackSave>();
        public static List<StackSave> Asks { get; private set; } = new List<StackSave>();
        public static string TheirKnows { get; private set; } = "";
        /// <summary>Grows with everything the other side does.</summary>
        public static int Version { get; private set; }

        private static int theirVersion;
        private static string shown;
        private static List<StackSave> held = new List<StackSave>(); // mine, at the desk
        private static TradeDesk desk;
        private static readonly Dictionary<ulong, float> asked = new Dictionary<ulong, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            Forget();
            held.Clear();
            asked.Clear();
            desk = null;
            CoopNet.Listen(ToDesk, (from, text) => { if (CoopNet.IsHost && Read(text) is TradeDesk.Note n) Desk.Hear(from, n); });
            CoopNet.Listen(FromDesk, (from, text) => { if (from == CoopNet.HostId && Read(text) is TradeDesk.Note n) Told(n); });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (FindAnyObjectByType<CoopTrade>() == null) DontDestroyOnLoad(new GameObject("CoopTrade", typeof(CoopTrade)));
        }

        private static TradeDesk.Note Read(string text)
        {
            try { return JsonUtility.FromJson<TradeDesk.Note>(text); } catch (ArgumentException) { return null; }
        }

        private static void Tell(TradeDesk.Kind kind, List<StackSave> things = null, bool wolf = false, int version = 0) =>
            CoopNet.SendToHost(ToDesk, JsonUtility.ToJson(new TradeDesk.Note
            { kind = (int)kind, with = Friend != null ? Friend.OwnerClientId : 0, things = things ?? new List<StackSave>(), wolf = wolf, version = version }));

        // ---------- This player ----------

        public static void Open(CoopAvatar friend)
        {
            Forget();
            Friend = friend;
            OnOpen?.Invoke(friend);
            Send(new TradeDesk.Note { kind = (int)TradeDesk.Kind.Open, with = friend.OwnerClientId, knows = Knowledge.Mine() });
        }

        /// <summary>Say what I would like from them.</summary>
        public static void Ask(List<StackSave> things)
        {
            if (Friend == null) return;
            Asks = things;
            Version++;
            Send(new TradeDesk.Note { kind = (int)TradeDesk.Kind.Ask, with = Friend.OwnerClientId, asks = things });
        }

        private static void Send(TradeDesk.Note n) => CoopNet.SendToHost(ToDesk, JsonUtility.ToJson(n));

        /// <summary>What I would give. Changing it takes back what either of us agreed to.</summary>
        public static void Offer(List<StackSave> things, bool wolf)
        {
            string now = JsonUtility.ToJson(new TradeDesk.Note { things = things, wolf = wolf });
            if (Friend == null || now == shown) return;
            shown = now;
            Tell(TradeDesk.Kind.Offer, things, wolf);
        }

        /// <summary>I agree: these things have left my bag and wait at the desk.</summary>
        public static void Agree(List<StackSave> things, bool wolf)
        {
            if (Friend == null || Agreed) return;
            Agreed = true;
            held = things;
            Version++;
            Tell(TradeDesk.Kind.Agree, things, wolf, theirVersion);
        }

        /// <summary>Thought better of it: my things come back.</summary>
        public static void TakeBack()
        {
            shown = null;
            Tell(TradeDesk.Kind.Offer);
        }

        public static void Leave()
        {
            if (Friend == null) return;
            Tell(TradeDesk.Kind.Leave);
            Forget();
        }

        private static void Forget()
        {
            Friend = null;
            Began = Agreed = TheyAgree = TheirWolf = false;
            Theirs = new List<StackSave>();
            TheirAsks = new List<StackSave>();
            Asks = new List<StackSave>();
            TheirKnows = "";
            theirVersion = 0;
            shown = null;
            Version++;
        }

        private static void Told(TradeDesk.Note n)
        {
            var other = CoopAvatar.Of(n.with);
            n.things ??= new List<StackSave>();
            switch ((TradeDesk.Kind)n.kind)
            {
                case TradeDesk.Kind.Asked:
                    if (other == null || Friend != null || asked.TryGetValue(n.with, out float until) && Time.unscaledTime < until) return;
                    asked[n.with] = Time.unscaledTime + AskAgainSeconds;
                    GameEvents.Message(Loc.Format("msg.trade.asked", other.PlayerName));
                    return;
                case TradeDesk.Kind.Began when other == Friend: Began = true; break;
                case TradeDesk.Kind.Shown when other == Friend:
                    Theirs = n.things; TheirAsks = n.asks ?? new List<StackSave>(); TheirKnows = n.knows ?? ""; TheirWolf = n.wolf; TheyAgree = n.agreed; theirVersion = n.version;
                    break;
                case TradeDesk.Kind.Back:
                    held = new List<StackSave>();
                    Agreed = false;
                    PersonBrain.Receive(new PersonBrain.Deal { take = n.things, message = n.message });
                    OnBack?.Invoke(n.things);
                    break;
                case TradeDesk.Kind.Done:
                    held = new List<StackSave>();
                    Forget();
                    PersonBrain.Receive(new PersonBrain.Deal { take = n.things, done = true });
                    return;
                case TradeDesk.Kind.Ended when other == Friend:
                    if (Friend != null) GameEvents.Message(Loc.Format("msg.trade.ended", Friend.PlayerName));
                    Forget();
                    return;
            }
            Version++;
        }

        private void Update()
        {
            if (CoopNet.IsHost && desk != null)
                foreach (ulong id in new List<ulong>(desk.Seated())) if (CoopAvatar.Of(id) == null) desk.Gone(id);
            if (CoopNet.Online) return;
            desk = null;
            if (Friend != null || Agreed) Forget();
            if (held.Count == 0) return;
            // the connection broke while my things were at the desk
            PersonBrain.Receive(new PersonBrain.Deal { take = held });
            held = new List<StackSave>();
        }

        // ---------- The host ----------

        private static TradeDesk Desk => desk ??= new TradeDesk((to, n) => CoopNet.Send(FromDesk, JsonUtility.ToJson(n), to), Near, PassWolves, DropBeside) { Swapped = CoopTradeShow.BetweenPlayers };

        private static bool Near(ulong a, ulong b)
        {
            var x = CoopAvatar.Of(a); var y = CoopAvatar.Of(b);
            return x != null && y != null && !x.Down && !y.Down && (x.transform.position - y.transform.position).sqrMagnitude < Range * Range;
        }

        private static CompanionBrain WolfOf(CoopAvatar a) =>
            WolfMaster.IdOf(a.transform) is string id ? CompanionBrain.Of(id, a.transform.position, TribeSettings.Instance.wolfNear) : null;

        private static bool PassWolves(ulong a, ulong b, bool aGives, bool bGives)
        {
            if (!aGives && !bGives) return true;
            var x = CoopAvatar.Of(a); var y = CoopAvatar.Of(b);
            string xId = WolfMaster.IdOf(x.transform), yId = WolfMaster.IdOf(y.transform);
            var fromX = aGives ? WolfOf(x) : null;
            var fromY = bGives ? WolfOf(y) : null;
            if (xId == null || yId == null || aGives && fromX == null || bGives && fromY == null) return false;
            if (fromX != null) fromX.GiveTo(yId);
            if (fromY != null) fromY.GiveTo(xId);
            return true;
        }

        private static void DropBeside(ulong id, List<StackSave> things)
        {
            var at = CoopAvatar.Of(id);
            var me = PlayerContext.Local;
            if (me == null) return;
            Vector3 spot = (at != null ? at.transform : me.transform).position + Vector3.up;
            foreach (var s in things)
                if (s.ToStack(me.Bag.Database) is ItemStack stack) WorldItem.Spawn(stack, spot + UnityEngine.Random.insideUnitSphere * 0.4f, UnityEngine.Random.rotation);
        }
    }
}

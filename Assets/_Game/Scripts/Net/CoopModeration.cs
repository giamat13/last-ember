using System;
using System.Collections.Generic;
using System.Linq;
using LastEmber.Core;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// kick, ban and unban. The host decides: a guest with cheats sends a request. Bans are kept in the world
    /// (<see cref="CoopPermissions.Players"/>) by player id.
    /// </summary>
    public static class CoopModeration
    {
        private const string RequestChannel = "mod.request";
        private const string ReplyChannel = "mod.reply";

        [Serializable]
        private class Request
        {
            public string verb, name, message;
        }

        /// <summary>Host: which connected client is which player.</summary>
        public static readonly Dictionary<ulong, string> ClientIds = new Dictionary<ulong, string>();

        /// <summary>Host: drop this client after showing them the text (set by <see cref="CoopWorld"/>).</summary>
        public static Action<ulong, string> Drop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            ClientIds.Clear();
            GameEvents.OnModerationRequested -= Ask;
            GameEvents.OnModerationRequested += Ask;
        }

        /// <summary>Call once on start: the channels between guests and host.</summary>
        public static void Listen()
        {
            CoopNet.Listen(RequestChannel, (from, text) =>
            {
                if (!CoopNet.IsHost) return;
                var request = JsonUtility.FromJson<Request>(text);
                var sender = CoopAvatar.Of(from);
                string reply = sender == null || !sender.MayModerate ? Loc.Get("mod.denied") : Apply(request, from);
                CoopNet.Send(ReplyChannel, reply, from);
            });
            CoopNet.Listen(ReplyChannel, (from, text) =>
            {
                if (from == CoopNet.HostId) GameEvents.Message(text);
            });
        }

        /// <summary>Host: the host is a known player too, so a command naming them is refused, not "unknown".</summary>
        public static void RememberHost()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized || !AuthenticationService.Instance.IsSignedIn) return;
            string id = AuthenticationService.Instance.PlayerId;
            ClientIds[CoopNet.HostId] = id;
            WorldPlayers.Remember(CoopPermissions.Players, id, LocalName());
        }

        private static string NameKey => "coop.name" + CoopSession.CommandLineValue("-coopProfile");

        /// <summary>The name picked before going online without an account.</summary>
        public static string ChosenName
        {
            get => PlayerPrefs.GetString(NameKey, "");
            set { PlayerPrefs.SetString(NameKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>The name a player without an account goes by: told apart by their player id.</summary>
        public static string LocalName()
        {
            if (!string.IsNullOrEmpty(Cloud.UserName)) return Cloud.UserName;
            if (ChosenName.Length > 0) return ChosenName;
            bool signedIn = UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn;
            string id = signedIn ? AuthenticationService.Instance.PlayerId : "";
            return id.Length < 4 ? Loc.Get("coop.noname") : Loc.Get("coop.noname") + "-" + id.Substring(0, 4);
        }

        /// <summary>The text a banned or kicked player sees.</summary>
        public static string Text(string key, string message) =>
            string.IsNullOrEmpty(message) ? Loc.Get(key) : Loc.Get(key) + " " + message;

        private static void Ask(string verb, string name, string message)
        {
            var request = new Request { verb = verb, name = name, message = message };
            if (CoopSession.IsGuest) CoopNet.SendToHost(RequestChannel, JsonUtility.ToJson(request));
            else if (!GameSession.CheatsAllowed()) GameEvents.Message(Loc.Get("mod.denied"), MessageKind.Denied);
            else GameEvents.Message(Apply(request, null));
        }

        // Host only. Returns the line for whoever asked; sender is null for the host.
        private static string Apply(Request request, ulong? sender)
        {
            var players = CoopPermissions.Players;
            if (request.verb == "list")
            {
                var banned = players.Where(p => p.banned).Select(p => string.IsNullOrEmpty(p.banMessage) ? p.name : $"{p.name} ({p.banMessage})").ToArray();
                return banned.Length == 0 ? Loc.Get("mod.list.empty") : Loc.Format("mod.list", string.Join(", ", banned));
            }

            var online = Online();
            if (request.verb == "kick" && online.Count == 0) return Loc.Get("mod.nobody");
            var candidates = request.verb == "kick" ? players.FindAll(p => online.ContainsKey(p.id)) : players;
            var lookup = WorldPlayers.Find(candidates, request.name, out var target, p => online.ContainsKey(p.id));
            if (lookup != PlayerLookup.Found)
                return Loc.Format(lookup == PlayerLookup.Unknown ? "mod.unknown" : "mod.ambiguous", request.name);

            if (request.verb == "unban")
            {
                if (!target.banned) return Loc.Format("mod.notbanned", target.name);
                WorldPlayers.Unban(target);
                return Loc.Format("mod.unbanned", target.name);
            }

            bool connected = online.TryGetValue(target.id, out ulong client);
            if (connected && (sender ?? CoopNet.HostId) == client) return Loc.Get("mod.self");
            if (target.owner || IsHostPlayer(target.id)) return Loc.Get("mod.owner");
            if (request.verb == "ban" && !WorldPlayers.Ban(target, request.message)) return Loc.Get("mod.owner");
            if (connected) Drop?.Invoke(client, Text(request.verb == "ban" ? "mod.youbanned" : "mod.youkicked", request.message));
            return Loc.Format(request.verb == "ban" ? "mod.banned" : "mod.kicked", target.name);
        }

        private static bool IsHostPlayer(string id) =>
            UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn
            && AuthenticationService.Instance.PlayerId == id;

        private static Dictionary<string, ulong> Online()
        {
            var online = new Dictionary<string, ulong>();
            if (!CoopNet.IsHost) return online;
            foreach (ulong client in NetworkManager.Singleton.ConnectedClientsIds)
                if (ClientIds.TryGetValue(client, out var id)) online[id] = client;
            return online;
        }
    }
}

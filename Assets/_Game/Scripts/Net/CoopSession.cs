using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using LastEmber.Core;
using LastEmber.Player;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Online co-op: one player hosts their world and friends join it with a short code, at any time while it runs.
    /// Lives on PF_Coop next to the NetworkManager (which keeps itself alive across scenes).
    /// The host's game is the real one; a guest walks the same seeded world and does not save.
    /// </summary>
    public class CoopSession : MonoBehaviour
    {
        private const string SeedKey = "seed";
        private const string BuildKey = "build";
        private const string CloudKey = "cloud"; // an always-open world: listed from the cloud instead
        // Two different versions may not understand each other's network data. The version number is the same on
        // Windows, Mac and Android (a build's own id is not), so they can play together.
        // -anyVersion (testing against a game run in the editor) skips the check.
        private static string GameVersion => Array.IndexOf(Environment.GetCommandLineArgs(), "-anyVersion") >= 0 || Application.isEditor ? "" : Application.version;

        [SerializeField, Min(2)] private int maxPlayers = 4;
        [SerializeField, Min(8)] private int codeFontSize = 22;
        [SerializeField, Min(1)] private int publicListSize = 20;

        public static CoopSession Instance { get; private set; }

        /// <summary>In an online game right now.</summary>
        public static bool Active => Instance != null && Instance.session != null;

        /// <summary>Playing in someone else's world: nothing is saved on this computer.</summary>
        public static bool IsGuest => Active && !Instance.session.IsHost;

        /// <summary>Why the last online game ended on its own (read once by the main menu).</summary>
        public static string Notice { get; set; }

        public string Code => session?.Code;

        private ISession session;
        private GUIStyle codeStyle;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Opens an online game for the world with this seed. Returns the code friends type to join.
        /// A public game is also listed for everyone under its name.
        /// </summary>
        public async Task<string> Host(int seed, string worldName, bool isPublic, string cloudCode = null, int players = 0)
        {
            Debug.Log($"[Coop] Hosting: world '{worldName}', seed {seed}, public={isPublic}, build '{GameVersion}', netListening={NetworkManager.Singleton.IsListening}, oldSession={(session != null)}");
            await SignIn();
            var options = new SessionOptions
            {
                MaxPlayers = players > 0 ? players : maxPlayers,
                IsPrivate = !isPublic,
                Name = worldName,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { SeedKey, new SessionProperty(seed.ToString(CultureInfo.InvariantCulture), VisibilityPropertyOptions.Member) },
                    { BuildKey, new SessionProperty(GameVersion, VisibilityPropertyOptions.Public) }
                }
            }.WithRelayNetwork();
            if (cloudCode != null) options.SessionProperties[CloudKey] = new SessionProperty(cloudCode, VisibilityPropertyOptions.Public);
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            Debug.Log($"[Coop] Host session created: id {session.Id}, code {session.Code}, listening={NetworkManager.Singleton.IsListening}, host={NetworkManager.Singleton.IsHost}");
            NetworkManager.Singleton.OnClientStopped -= OnNetworkStopped;
            NetworkManager.Singleton.OnClientStopped += OnNetworkStopped;
            NetworkManager.Singleton.OnClientConnectedCallback -= LogConnected;
            NetworkManager.Singleton.OnClientConnectedCallback += LogConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= LogDisconnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += LogDisconnected;
            CoopNet.Hook();
            return session.Code;
        }

        /// <summary>The permanent code of the always-open world this game runs, or null for an ordinary game.</summary>
        public string CloudCode => session != null && session.Properties.TryGetValue(CloudKey, out var p) ? p.Value : null;

        /// <summary>Public online games that still have room.</summary>
        public async Task<IList<ISessionInfo>> FindPublic()
        {
            Debug.Log("[Coop] Listing public games");
            await SignIn();
            var found = await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions { Count = publicListSize });
            var same = new List<ISessionInfo>();
            foreach (var s in found.Sessions)
            {
                // shortcut: filtered here, so a page full of other versions can show fewer games; use a query filter if that happens
                string build = s.Properties != null && s.Properties.TryGetValue(BuildKey, out var b) ? b.Value : "";
                bool shared = s.Properties != null && s.Properties.ContainsKey(CloudKey);
                if (!shared && (GameVersion == "" || build == GameVersion)) same.Add(s);
            }
            return same;
        }

        /// <summary>Joins a friend's online game by its code. Returns their world as it is now.</summary>
        public Task<SaveData> JoinByCode(string code) =>
            Join(() => MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant()));

        /// <summary>Joins a game from the public list. Returns its world as it is now.</summary>
        public Task<SaveData> JoinById(string id) => Join(() => MultiplayerService.Instance.JoinSessionByIdAsync(id));

        private async Task<SaveData> Join(Func<Task<ISession>> join)
        {
            Debug.Log($"[Coop] Joining: build '{GameVersion}', netListening={NetworkManager.Singleton.IsListening}, oldSession={(session != null)}");
            await SignIn();
            session = await join();
            Debug.Log($"[Coop] Joined session {session.Id} (code {session.Code}), players {session.PlayerCount}, connected={NetworkManager.Singleton.IsConnectedClient}");
            NetworkManager.Singleton.OnClientStopped -= OnNetworkStopped;
            NetworkManager.Singleton.OnClientStopped += OnNetworkStopped;
            CoopNet.Hook();
            try
            {
                // the editor skips the check; an old host without one is a different version too
                string hostBuild = session.Properties.TryGetValue(BuildKey, out var b) ? b.Value : "";
                Debug.Log($"[Coop] Version check: mine '{GameVersion}', host '{hostBuild}'");
                if (GameVersion != "" && hostBuild != GameVersion) throw new DifferentVersionException(hostBuild);
                return await GetComponent<CoopWorld>().FetchWorld();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Joining the online game failed: {e}");
                await Leave();
                throw;
            }
        }

        /// <summary>Leaves the online game (the host closes it for everyone). Safe to call when not online.</summary>
        public async Task Leave()
        {
            var leaving = session;
            session = null; // first, so the network stopping is not taken as the host being lost
            await CloudWorlds.Release(); // an always-open world goes back to the cloud before friends are dropped
            if (leaving == null) { Debug.Log("[Coop] Leave: no session"); return; }
            Debug.Log($"[Coop] Leaving session {leaving.Id} (host={leaving.IsHost})");
            try
            {
                if (leaving.IsHost) await leaving.AsHost().DeleteAsync();
                else await leaving.LeaveAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Leaving the online game failed: {e.Message}");
            }
        }

        // The same computer is the same player every time (their character waits for them in shared worlds).
        // "-coopProfile <name>" on the command line gives a second copy on one computer its own player.
        /// <summary>This computer's player id (the key of its character in shared worlds).</summary>
        public static async Task<string> PlayerId()
        {
            await SignIn();
            return AuthenticationService.Instance.PlayerId;
        }

        private static async Task SignIn()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                string profile = CommandLineValue("-coopProfile");
                if (!string.IsNullOrEmpty(profile)) options.SetProfile(profile);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        internal static string CommandLineValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private static void LogConnected(ulong id) => Debug.Log($"[Coop] Client connected: {id}");
        private static void LogDisconnected(ulong id) => Debug.Log($"[Coop] Client disconnected: {id}");

        private void OnNetworkStopped(bool wasHost)
        {
            NetworkManager.Singleton.OnClientStopped -= OnNetworkStopped;
            Debug.Log($"[Coop] Network stopped (wasHost={wasHost}, onPurpose={session == null})");
            if (session == null) return; // we left on purpose
            CloudWorlds.Rejoin = CloudWorlds.SharedCode; // an always-open world: someone else will run it
            _ = Leave();
            Notice = Loc.Get(CloudWorlds.Rejoin != null ? "coop.rejoin" : "coop.lost");
            if (GameManager.Instance != null) GameManager.Instance.QuitToMenu();
        }

        private void OnGUI()
        {
            if (!Active || !session.IsHost || PlayerContext.Local == null) return;
            codeStyle ??= new GUIStyle(GUI.skin.label) { fontSize = codeFontSize };
            GUI.Label(new Rect(16f, 12f, 700f, 40f), Loc.Format("coop.code", CloudCode ?? session.Code, session.PlayerCount), codeStyle);
        }
    }
}

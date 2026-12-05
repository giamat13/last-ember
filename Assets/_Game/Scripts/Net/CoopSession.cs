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
        // Every build gets its own id; two different builds may not understand each other's network data.
        // -anyVersion (testing against a game run in the editor) skips the check.
        private static string BuildId => Array.IndexOf(Environment.GetCommandLineArgs(), "-anyVersion") >= 0 ? "" : Application.buildGUID ?? "";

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
        public async Task<string> Host(int seed, string worldName, bool isPublic)
        {
            await SignIn();
            var options = new SessionOptions
            {
                MaxPlayers = maxPlayers,
                IsPrivate = !isPublic,
                Name = worldName,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { SeedKey, new SessionProperty(seed.ToString(CultureInfo.InvariantCulture), VisibilityPropertyOptions.Member) },
                    { BuildKey, new SessionProperty(BuildId, VisibilityPropertyOptions.Public) }
                }
            }.WithRelayNetwork();
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            NetworkManager.Singleton.OnClientStopped += OnNetworkStopped;
            CoopNet.Hook();
            return session.Code;
        }

        /// <summary>Public online games that still have room.</summary>
        public async Task<IList<ISessionInfo>> FindPublic()
        {
            await SignIn();
            var found = await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions { Count = publicListSize });
            var same = new List<ISessionInfo>();
            foreach (var s in found.Sessions)
            {
                // shortcut: filtered here, so a page full of other versions can show fewer games; use a query filter if that happens
                string build = s.Properties != null && s.Properties.TryGetValue(BuildKey, out var b) ? b.Value : "";
                if (BuildId == "" || build == BuildId) same.Add(s);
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
            await SignIn();
            session = await join();
            NetworkManager.Singleton.OnClientStopped += OnNetworkStopped;
            CoopNet.Hook();
            try
            {
                // the editor has no build id; an old host without one is a different version too
                string hostBuild = session.Properties.TryGetValue(BuildKey, out var b) ? b.Value : "";
                if (BuildId != "" && hostBuild != BuildId) throw new Exception(Loc.Get("coop.version"));
                return await GetComponent<CoopWorld>().FetchWorld();
            }
            catch
            {
                await Leave();
                throw;
            }
        }

        /// <summary>Leaves the online game (the host closes it for everyone). Safe to call when not online.</summary>
        public async Task Leave()
        {
            if (session == null) return;
            var leaving = session;
            session = null; // first, so the network stopping is not taken as the host being lost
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

        private void OnNetworkStopped(bool wasHost)
        {
            NetworkManager.Singleton.OnClientStopped -= OnNetworkStopped;
            if (session == null) return; // we left on purpose
            _ = Leave();
            Notice = Loc.Get("coop.lost");
            if (GameManager.Instance != null) GameManager.Instance.QuitToMenu();
        }

        private void OnGUI()
        {
            if (!Active || !session.IsHost || PlayerContext.Local == null) return;
            codeStyle ??= new GUIStyle(GUI.skin.label) { fontSize = codeFontSize };
            GUI.Label(new Rect(16f, 12f, 700f, 40f), Loc.Format("coop.code", session.Code, session.PlayerCount), codeStyle);
        }
    }
}

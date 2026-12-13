using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using LastEmber.Core;
using LastEmber.Player;
using Unity.Services.Authentication;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Keeps one world for everyone in an online game. The host's world is the real one: a guest who joins
    /// first receives the whole world as it is now (like loading a save), then changes are sent as they happen.
    /// Lives on PF_Coop.
    /// </summary>
    public class CoopWorld : MonoBehaviour
    {
        private const string AskWorldChannel = "world.ask";
        private const string WorldChannel = "world";
        private const string PlayerChannel = "world.player";

        [SerializeField, Min(1f)] private float joinTimeoutSeconds = 30f;
        [SerializeField, Min(1f)] private float guestUploadSeconds = 5f; // what a crash can lose

        private static TaskCompletionSource<string> waitingForWorld;
        private float nextWaitLog;
        private readonly List<ulong> askers = new List<ulong>();
        // shortcut: the guest tells us who they are; fine among friends, use the session's player list if strangers cheat
        private readonly Dictionary<ulong, string> guestIds = new Dictionary<ulong, string>();
        private float nextUpload;

        private void Awake()
        {
            SaveService.GuestSaving += UploadPlayer;
            CoopNet.Listen(PlayerChannel, (from, text) =>
            {
                var manager = GameManager.Instance;
                if (!CoopNet.IsHost || manager == null || !manager.WorldReady || !guestIds.TryGetValue(from, out var id)) return;
                try { GuestSave.Put(manager.Guests, id, JsonUtility.FromJson<PlayerSave>(text)); }
                catch (ArgumentException e) { Debug.LogWarning($"[Coop] Bad player state from {from}: {e.Message}"); }
            });
            CoopNet.Listen(AskWorldChannel, (from, id) =>
            {
                if (CoopNet.IsHost) guestIds[from] = id;
                Debug.Log($"[Coop] World asked by {from}: isHost={CoopNet.IsHost}, worldReady={GameManager.Instance != null && GameManager.Instance.WorldReady}");
                if (CoopNet.IsHost && !askers.Contains(from)) askers.Add(from);
            });
            CoopNet.Listen(WorldChannel, (from, text) =>
            {
                Debug.Log($"[Coop] World arrived from {from} (host id {CoopNet.HostId}), {text?.Length ?? 0} chars, waiting={waitingForWorld != null}");
                if (from == CoopNet.HostId) waitingForWorld?.TrySetResult(text);
            });
        }

        private void OnDestroy() => SaveService.GuestSaving -= UploadPlayer;

        // Guest: the host keeps our character, so leaving and coming back does not empty the bag.
        private void UploadPlayer()
        {
            var manager = GameManager.Instance;
            var player = PlayerContext.Local;
            if (!CoopNet.IsGuest || manager == null || !manager.WorldReady || player == null) return;
            nextUpload = Time.unscaledTime + guestUploadSeconds;
            var data = new SaveData();
            player.Capture(data);
            if (StatsRecorder.Instance != null) StatsRecorder.Instance.Capture(data);
            CoopNet.SendToHost(PlayerChannel, JsonUtility.ToJson(data.player));
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextUpload) UploadPlayer();

            // The host may still be loading its world when a friend asks for it.
            if (askers.Count == 0) return;
            if (GameManager.Instance == null || !GameManager.Instance.WorldReady)
            {
                if (Time.unscaledTime >= nextWaitLog)
                {
                    nextWaitLog = Time.unscaledTime + 2f;
                    Debug.Log($"[Coop] {askers.Count} guest(s) waiting; host world not ready (manager={GameManager.Instance != null})");
                }
                return;
            }
            Debug.Log($"[Coop] Host world ready, sending it to {askers.Count} guest(s)");
            var guests = askers.ToArray();
            askers.Clear(); // first, so a failed send is not repeated every frame
            var data = SaveService.Capture();
            var known = data.guests;
            foreach (ulong guest in guests)
            {
                // only their own character goes to them
                var mine = guestIds.TryGetValue(guest, out var id) ? GuestSave.Find(known, id) : null;
                data.guests = mine != null ? new List<GuestSave> { mine } : new List<GuestSave>();
                CoopNet.Send(WorldChannel, SaveStore.ToText(data), guest);
            }
        }

        /// <summary>Guest: asks the host for the world as it is now. The player part is our own from last time, or none (someone new).</summary>
        public async Task<SaveData> FetchWorld()
        {
            Debug.Log($"[Coop] Asking host for the world (online={CoopNet.Online}, guest={CoopNet.IsGuest}, myId={CoopNet.MyId})");
            waitingForWorld = new TaskCompletionSource<string>();
            CoopNet.SendToHost(AskWorldChannel, AuthenticationService.Instance.PlayerId);
            var arrived = waitingForWorld.Task;
            if (await Task.WhenAny(arrived, Task.Delay(TimeSpan.FromSeconds(joinTimeoutSeconds))) != arrived)
            {
                Debug.LogWarning($"[Coop] No world from host after {joinTimeoutSeconds}s (online={CoopNet.Online}, guest={CoopNet.IsGuest})");
                throw new TimeoutException(Loc.Get("coop.noworld"));
            }
            var result = SaveStore.Parse(arrived.Result, out var data);
            Debug.Log($"[Coop] World parsed: {result}");
            if (result != SaveResult.Ok) throw new InvalidDataException(Loc.Get("save.error." + result));
            data.player = data.guests.Count > 0 ? data.guests[0].player : null;
            data.guests.Clear();
            return data;
        }
    }
}

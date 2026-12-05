using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using LastEmber.Core;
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

        [SerializeField, Min(1f)] private float joinTimeoutSeconds = 30f;

        private static TaskCompletionSource<string> waitingForWorld;
        private readonly List<ulong> askers = new List<ulong>();

        private void Awake()
        {
            CoopNet.Listen(AskWorldChannel, (from, _) => { if (CoopNet.IsHost && !askers.Contains(from)) askers.Add(from); });
            CoopNet.Listen(WorldChannel, (from, text) => { if (from == CoopNet.HostId) waitingForWorld?.TrySetResult(text); });
        }

        private void Update()
        {
            // The host may still be loading its world when a friend asks for it.
            if (askers.Count == 0 || GameManager.Instance == null || !GameManager.Instance.WorldReady) return;
            var guests = askers.ToArray();
            askers.Clear(); // first, so a failed send is not repeated every frame
            string world = SaveStore.ToText(SaveService.Capture());
            foreach (ulong guest in guests) CoopNet.Send(WorldChannel, world, guest);
        }

        /// <summary>Guest: asks the host for the world as it is now. The player part is left out (the guest is someone new).</summary>
        public async Task<SaveData> FetchWorld()
        {
            waitingForWorld = new TaskCompletionSource<string>();
            CoopNet.SendToHost(AskWorldChannel, "");
            var arrived = waitingForWorld.Task;
            if (await Task.WhenAny(arrived, Task.Delay(TimeSpan.FromSeconds(joinTimeoutSeconds))) != arrived)
                throw new TimeoutException(Loc.Get("coop.noworld"));
            var result = SaveStore.Parse(arrived.Result, out var data);
            if (result != SaveResult.Ok) throw new InvalidDataException(Loc.Get("save.error." + result));
            data.player = null;
            return data;
        }
    }
}

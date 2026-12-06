using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Unity.Collections;
using Unity.Netcode;

namespace LastEmber.Net
{
    /// <summary>
    /// Text messages between the players of an online game, on named channels. Texts are compressed and cut into
    /// parts, so a whole world can be sent. Only the host relays: a guest always talks to the host.
    /// </summary>
    public static class CoopNet
    {
        private const string MessageName = "le";
        private const int PartBytes = 4000; // under the transport payload limit; parts are fragmented

        private static readonly Dictionary<string, Action<ulong, string>> handlers = new Dictionary<string, Action<ulong, string>>();
        private static readonly Dictionary<(ulong, int), byte[][]> incoming = new Dictionary<(ulong, int), byte[][]>();
        private static int nextMessageId;
        private static CustomMessagingManager hooked;

        private static NetworkManager Net => NetworkManager.Singleton;

        public static bool IsHost => Net != null && Net.IsServer;
        public static bool IsGuest => Net != null && Net.IsConnectedClient && !Net.IsServer;
        public static bool Online => Net != null && Net.IsListening;
        public static ulong HostId => NetworkManager.ServerClientId;
        public static ulong MyId => Net != null ? Net.LocalClientId : 0;

        /// <summary>What to do with a text that arrives on this channel: (sender, text).</summary>
        public static void Listen(string channel, Action<ulong, string> onText) => handlers[channel] = onText;

        /// <summary>Call once the network is running (host or guest).</summary>
        public static void Hook()
        {
            // NGO makes a new messaging manager on every start, so the handler must be registered again each time
            if (Net == null || Net.CustomMessagingManager == null) { UnityEngine.Debug.Log($"[Coop] Hook skipped: manager={(Net != null)}, messaging={(Net != null && Net.CustomMessagingManager != null)}"); return; }
            if (hooked == Net.CustomMessagingManager) { UnityEngine.Debug.Log("[Coop] Hook: already registered on this messaging manager"); return; }
            UnityEngine.Debug.Log($"[Coop] Hook: registering handler (host={Net.IsServer}, client={Net.IsClient}, listening={Net.IsListening}, myId={Net.LocalClientId})");
            hooked = Net.CustomMessagingManager;
            incoming.Clear();
            Net.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, Receive);
        }

        public static void SendToHost(string channel, string text) => Send(channel, text, HostId);

        /// <summary>Host only: to every guest, optionally leaving one out (the one it came from).</summary>
        public static void SendToGuests(string channel, string text, ulong except = ulong.MaxValue)
        {
            if (!IsHost) return;
            foreach (ulong id in Net.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId && id != except) Send(channel, text, id);
        }

        public static void Send(string channel, string text, ulong to)
        {
            if (!Online) { UnityEngine.Debug.LogWarning($"[Coop] Send '{channel}' dropped: network not listening"); return; }
            if (to == MyId)
            {
                Deliver(to, channel, text);
                return;
            }
            byte[] packed = Pack(channel, text);
            int parts = Math.Max(1, (packed.Length + PartBytes - 1) / PartBytes);
            int id = ++nextMessageId;
            UnityEngine.Debug.Log($"[Coop] Send '{channel}' to {to}: {text?.Length ?? 0} chars, {packed.Length} bytes, {parts} parts (msg {id})");
            for (int i = 0; i < parts; i++)
            {
                int start = i * PartBytes, length = Math.Min(PartBytes, packed.Length - start);
                using var writer = new FastBufferWriter(length + 16, Allocator.Temp);
                writer.WriteValueSafe(id);
                writer.WriteValueSafe(i);
                writer.WriteValueSafe(parts);
                writer.WriteValueSafe(length);
                writer.WriteBytesSafe(packed, length, start);
                Net.CustomMessagingManager.SendNamedMessage(MessageName, to, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        private static void Receive(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int id);
            reader.ReadValueSafe(out int index);
            reader.ReadValueSafe(out int parts);
            reader.ReadValueSafe(out int length);
            // Anything from the network is checked before it is trusted.
            if (parts < 1 || parts > 4096 || index < 0 || index >= parts || length < 0 || length > PartBytes)
            {
                UnityEngine.Debug.LogWarning($"[Coop] Receive from {sender}: bad part header (index {index}/{parts}, length {length})");
                return;
            }
            var bytes = new byte[length];
            reader.ReadBytesSafe(ref bytes, length);

            var key = (sender, id);
            if (!incoming.TryGetValue(key, out var got) || got.Length != parts) incoming[key] = got = new byte[parts][];
            got[index] = bytes;
            foreach (var part in got) if (part == null) return;
            incoming.Remove(key);

            using var whole = new MemoryStream();
            foreach (var part in got) whole.Write(part, 0, part.Length);
            string channel, text;
            try { (channel, text) = Unpack(whole.ToArray()); }
            catch (Exception e) { UnityEngine.Debug.LogWarning($"[Coop] Receive from {sender}: damaged message ignored: {e.Message}"); return; }
            UnityEngine.Debug.Log($"[Coop] Received '{channel}' from {sender}: {text?.Length ?? 0} chars, {parts} parts");
            Deliver(sender, channel, text);
        }

        private static void Deliver(ulong sender, string channel, string text)
        {
            if (handlers.TryGetValue(channel, out var handler)) handler(sender, text);
            else UnityEngine.Debug.LogWarning($"[Coop] No handler for channel '{channel}' (from {sender})");
        }

        private static byte[] Pack(string channel, string text)
        {
            using var output = new MemoryStream();
            using (var zip = new GZipStream(output, CompressionLevel.Fastest))
            using (var w = new BinaryWriter(zip, Encoding.UTF8))
            {
                w.Write(channel);
                w.Write(text ?? "");
            }
            return output.ToArray();
        }

        private static (string, string) Unpack(byte[] packed)
        {
            using var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var r = new BinaryReader(zip, Encoding.UTF8);
            return (r.ReadString(), r.ReadString());
        }
    }
}

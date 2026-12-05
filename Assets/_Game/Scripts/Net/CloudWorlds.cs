using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using LastEmber.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Copies of the signed-in player's worlds in the cloud, so they are safe and follow the player to any computer.
    /// A world is the save text, packed and cut into parts (worlds/CODE/parts/N). The CODE (6 letters) is also
    /// what friends type to find it. Newest copy wins: the save time inside each copy decides.
    /// </summary>
    public static class CloudWorlds
    {
        private const string Collection = "worlds";
        private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O, 1/I
        private const int CodeLength = 6;

        private static float lastUploadTime = float.NegativeInfinity;
        private static bool uploading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            SaveService.Saved -= OnSaved;
            SaveService.Saved += OnSaved;
        }

        // While playing: a copy every few minutes, so little is lost if the computer dies.
        private static async void OnSaved(SaveData data)
        {
            var world = WorldLibrary.ActiveRecord;
            if (!Cloud.SignedIn || world == null || uploading) return;
            if (Time.realtimeSinceStartup - lastUploadTime < CloudSettings.Instance.uploadMinutes * 60f) return;
            lastUploadTime = Time.realtimeSinceStartup;
            try { await Upload(world); }
            catch (CloudException e) { Debug.LogWarning("Cloud copy failed: " + e.Message); }
        }

        /// <summary>
        /// Main menu: brings down worlds made or played on other computers, and puts up worlds played here.
        /// Returns how many worlds changed here.
        /// </summary>
        public static async Task<int> Sync()
        {
            if (!Cloud.SignedIn) return 0;
            int changed = 0;
            var cloud = new Dictionary<string, JObject>();
            foreach (var doc in await Cloud.Query(Collection, "owner", Cloud.Uid)) cloud[Cloud.IdOf(doc)] = doc;

            foreach (var pair in cloud)
            {
                string saved = Cloud.Str(pair.Value, "saved") ?? "";
                if (Cloud.Long(pair.Value, "parts") == 0) continue;
                var local = FindLocal(pair.Key);
                if (local != null && string.CompareOrdinal(saved, local.savedAtUtc ?? "") <= 0) continue;
                string text = await Download(pair.Value);
                var result = WorldLibrary.PutCloudWorld(pair.Key, Cloud.Str(pair.Value, "name"), PrivacyOf(pair.Value),
                    Cloud.Bool(pair.Value, "alwaysOpen"), text);
                if (result == SaveResult.Ok) changed++;
                else Debug.LogWarning($"Cloud world {pair.Key} could not be stored: {result}");
            }

            foreach (var world in WorldLibrary.GetWorlds())
            {
                bool inCloud = !string.IsNullOrEmpty(world.cloudId) && cloud.ContainsKey(world.cloudId);
                string cloudSaved = inCloud ? Cloud.Str(cloud[world.cloudId], "saved") ?? "" : "";
                if (inCloud && string.CompareOrdinal(world.savedAtUtc ?? "", cloudSaved) <= 0) continue;
                await Upload(world);
            }
            return changed;
        }

        /// <summary>Puts this world's current save in the cloud (creating its cloud copy the first time).</summary>
        public static async Task Upload(WorldRecord world)
        {
            if (WorldLibrary.ReadText(world.id, out string text) != SaveResult.Ok) return; // not saved yet
            uploading = true;
            try
            {
                var meta = Meta(world);
                string code = world.cloudId;
                if (string.IsNullOrEmpty(code) || await Cloud.Get($"{Collection}/{code}") == null)
                {
                    code = await CreateDoc(meta);
                    WorldLibrary.SetCloudId(world.id, code);
                }
                var parts = Cut(Pack(text), CloudSettings.Instance.worldPartChars);
                for (int i = 0; i < parts.Count; i++)
                    await Cloud.Set($"{Collection}/{code}/parts/{i}", new Dictionary<string, object> { { "data", parts[i] } });
                meta["parts"] = parts.Count;
                meta["saved"] = world.savedAtUtc ?? "";
                await Cloud.Set($"{Collection}/{code}", meta);
            }
            finally { uploading = false; }
        }

        /// <summary>Changes who may play a world, here and in its cloud copy.</summary>
        public static async Task SetSharing(WorldRecord world, WorldPrivacy privacy, bool alwaysOpen)
        {
            WorldLibrary.SetSharing(world.id, privacy, alwaysOpen);
            if (!Cloud.SignedIn || string.IsNullOrEmpty(world.cloudId)) return;
            await Cloud.Set($"{Collection}/{world.cloudId}", new Dictionary<string, object>
            {
                { "privacy", privacy.ToString().ToLowerInvariant() },
                { "alwaysOpen", privacy != WorldPrivacy.Solo && alwaysOpen }
            });
        }

        /// <summary>Removes the cloud copy too, so it does not come back on the next sync.</summary>
        public static async Task Delete(WorldRecord world)
        {
            if (!Cloud.SignedIn || string.IsNullOrEmpty(world.cloudId)) return;
            string path = $"{Collection}/{world.cloudId}";
            var doc = await Cloud.Get(path);
            if (doc == null || Cloud.Str(doc, "owner") != Cloud.Uid) return;
            long parts = Cloud.Long(doc, "parts");
            for (int i = 0; i < parts; i++) await Cloud.Delete($"{path}/parts/{i}");
            await Cloud.Delete(path);
        }

        /// <summary>The save text of a cloud world.</summary>
        public static async Task<string> Download(JObject doc)
        {
            string path = $"{Collection}/{Cloud.IdOf(doc)}";
            long count = Cloud.Long(doc, "parts");
            var packed = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                var part = await Cloud.Get($"{path}/parts/{i}");
                if (part == null) throw new CloudException("NOT_FOUND");
                packed.Append(Cloud.Str(part, "data"));
            }
            try { return Unpack(packed.ToString()); }
            catch (Exception e) when (e is FormatException || e is InvalidDataException) { throw new CloudException("DAMAGED"); }
        }

        public static WorldPrivacy PrivacyOf(JObject doc) =>
            Enum.TryParse(Cloud.Str(doc, "privacy"), true, out WorldPrivacy p) ? p : WorldPrivacy.Solo;

        private static Dictionary<string, object> Meta(WorldRecord world)
        {
            var privacy = WorldLibrary.PrivacyOf(world);
            return new Dictionary<string, object>
            {
                { "owner", Cloud.Uid },
                { "ownerName", Cloud.UserName },
                { "name", world.name },
                { "seed", world.seed },
                { "privacy", privacy.ToString().ToLowerInvariant() },
                { "alwaysOpen", privacy != WorldPrivacy.Solo && world.alwaysOpen }
            };
        }

        private static async Task<string> CreateDoc(Dictionary<string, object> meta)
        {
            var fields = new Dictionary<string, object>(meta) { { "parts", 0 }, { "saved", "" } };
            for (int attempt = 0; ; attempt++)
            {
                string code = NewCode();
                try
                {
                    await Cloud.Create(Collection, code, fields);
                    return code;
                }
                // A taken code is refused (it is someone else's world): try another.
                catch (CloudException e) when ((e.Code == "ALREADY_EXISTS" || e.Code == "PERMISSION_DENIED") && attempt < 5) { }
            }
        }

        private static string NewCode()
        {
            var code = new char[CodeLength];
            for (int i = 0; i < code.Length; i++) code[i] = CodeLetters[UnityEngine.Random.Range(0, CodeLetters.Length)];
            return new string(code);
        }

        private static WorldRecord FindLocal(string cloudId)
        {
            foreach (var world in WorldLibrary.GetWorlds()) if (world.cloudId == cloudId) return world;
            return null;
        }

        private static string Pack(string text)
        {
            using var output = new MemoryStream();
            using (var zip = new GZipStream(output, System.IO.Compression.CompressionLevel.Optimal))
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                zip.Write(bytes, 0, bytes.Length);
            }
            return Convert.ToBase64String(output.ToArray());
        }

        private static string Unpack(string packed)
        {
            using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress);
            using var reader = new StreamReader(zip, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        private static List<string> Cut(string text, int size)
        {
            var parts = new List<string>();
            for (int i = 0; i < text.Length; i += size) parts.Add(text.Substring(i, Math.Min(size, text.Length - i)));
            if (parts.Count == 0) parts.Add("");
            return parts;
        }
    }
}

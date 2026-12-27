using System;
using System.Collections.Generic;
using System.Globalization;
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
            if (Cloud.IsAnonymous && !world.alwaysOpen) return; // no account: only shared worlds go up
            if (Time.realtimeSinceStartup - lastUploadTime < CloudSettings.Instance.uploadMinutes * 60f) return;
            lastUploadTime = Time.realtimeSinceStartup;
            try { await Upload(world); }
            catch (CloudException e) { Debug.LogWarning("Cloud copy failed: " + e.Message); }
        }

        /// <summary>
        /// Main menu: brings down worlds made or played on other computers, and puts up worlds played here.
        /// Deleted worlds are kept in the cloud too, for as long as on the computer.
        /// Returns how many worlds changed here. One world failing does not stop the others.
        /// </summary>
        public static async Task<int> Sync()
        {
            if (!Cloud.SignedIn || Cloud.IsAnonymous) return 0;
            int changed = 0;
            CloudException failed = null;
            void Failed(string code, CloudException e)
            {
                Debug.LogWarning($"Cloud sync of world {code} failed: {e.Message}");
                failed ??= e;
            }
            var cloud = new Dictionary<string, JObject>();
            foreach (var doc in await Cloud.Query(Collection, "owner", Cloud.Uid)) cloud[Cloud.IdOf(doc)] = doc;

            foreach (var pair in cloud)
            {
                try { if (await Bring(pair.Key, pair.Value)) changed++; }
                catch (CloudException e) { Failed(pair.Key, e); }
            }

            foreach (var world in WorldLibrary.GetWorlds())
            {
                if (!string.IsNullOrEmpty(world.cloudId) && cloud.TryGetValue(world.cloudId, out var doc))
                {
                    string deleted = Cloud.Str(doc, "deleted");
                    bool back = !string.IsNullOrEmpty(deleted) && Later(world.restoredAtUtc, deleted);
                    if (!back && !Later(world.savedAtUtc, Cloud.Str(doc, "saved"))) continue;
                }
                try { await Upload(world); }
                catch (CloudException e) { Failed(world.cloudId, e); }
            }
            if (failed != null) throw failed;
            return changed;
        }

        // Times are all written the same way ("o", UTC), so text order is time order.
        private static bool Later(string a, string b) => string.CompareOrdinal(a ?? "", b ?? "") > 0;

        /// <summary>Makes this computer match one of our cloud worlds. True when something changed here.</summary>
        private static async Task<bool> Bring(string code, JObject doc)
        {
            string saved = Cloud.Str(doc, "saved") ?? "", deleted = Cloud.Str(doc, "deleted");
            var local = FindLocal(code);
            var trashed = WorldLibrary.DeletedWorlds().Find(w => w.cloudId == code);
            if (!string.IsNullOrEmpty(deleted))
            {
                if (DateTime.TryParse(deleted, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
                    && (DateTime.UtcNow - at.ToUniversalTime()).TotalDays > WorldLibrary.DeletedDays)
                {
                    await Purge(code);
                    return false;
                }
                // played or brought back here since it was deleted elsewhere: it stays, and goes up again
                if (local != null)
                    return !Later(local.savedAtUtc, saved) && !Later(local.restoredAtUtc, deleted) && WorldLibrary.DeleteWorld(local.id, false, deleted);
                if (trashed != null || Cloud.Long(doc, "deletedParts") == 0) return false;
                if (!await Store(code, doc, Cloud.Long(doc, "deletedParts"))) return false;
                return WorldLibrary.DeleteWorld(FindLocal(code).id, false, deleted);
            }
            // deleted here without the cloud hearing of it (offline)
            if (trashed != null && !Later(saved, trashed.savedAtUtc) && !Later(Cloud.Str(doc, "restored"), trashed.deletedAtUtc))
            {
                await MarkDeleted(code, doc, trashed.deletedAtUtc);
                return false;
            }
            if (Cloud.Long(doc, "parts") == 0 || local != null && !Later(saved, local.savedAtUtc)) return false;
            return await Store(code, doc, Cloud.Long(doc, "parts"));
        }

        private static async Task<bool> Store(string code, JObject doc, long parts)
        {
            string text = await Download(doc, parts);
            var result = WorldLibrary.PutCloudWorld(code, Cloud.Str(doc, "name"), PrivacyOf(doc), Cloud.Bool(doc, "alwaysOpen"), text);
            if (result != SaveResult.Ok) Debug.LogWarning($"Cloud world {code} could not be stored: {result}");
            return result == SaveResult.Ok;
        }

        // No parts and closed to friends: older games then neither bring it down nor join it.
        private static Task MarkDeleted(string code, JObject doc, string at) => Cloud.Set($"{Collection}/{code}", new Dictionary<string, object>
        {
            { "deleted", at },
            { "deletedParts", (int)Math.Max(Cloud.Long(doc, "parts"), Cloud.Long(doc, "deletedParts")) },
            { "parts", 0 },
            { "privacy", "solo" },
            { "alwaysOpen", false }
        });

        /// <summary>The player deleted this world: its cloud copy and backups are kept, marked deleted.</summary>
        public static async Task Trash(WorldRecord world)
        {
            if (!Cloud.SignedIn || string.IsNullOrEmpty(world.cloudId)) return;
            await Upload(world); // the newest save is the one to keep
            var doc = await Cloud.Get($"{Collection}/{world.cloudId}");
            if (doc == null || Cloud.Str(doc, "owner") != Cloud.Uid) return;
            await MarkDeleted(world.cloudId, doc, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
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
                var doc = string.IsNullOrEmpty(code) ? null : await Cloud.Get($"{Collection}/{code}");
                if (doc == null)
                {
                    code = await CreateDoc(meta);
                    WorldLibrary.SetCloudId(world.id, code);
                }
                else if (RunByOther(doc)) return; // a friend's game runs it now: theirs is the newer world
                else if (Cloud.Str(doc, "owner") != Cloud.Uid)
                {
                    if (!IsShared(doc) || !Later(world.savedAtUtc, Cloud.Str(doc, "saved"))) return; // nothing newer to give
                    meta = new Dictionary<string, object>(); // a friend's world: only the save itself
                }
                var parts = Cut(Pack(text), CloudSettings.Instance.worldPartChars);
                for (int i = 0; i < parts.Count; i++)
                    await Cloud.Set($"{Collection}/{code}/parts/{i}", new Dictionary<string, object> { { "data", parts[i] } });
                meta["parts"] = parts.Count;
                meta["saved"] = world.savedAtUtc ?? "";
                meta["minVersion"] = NewerOf(Cloud.Str(doc, "minVersion"), Application.version); // only ever goes up
                await Cloud.Set($"{Collection}/{code}", meta);
            }
            finally { uploading = false; }
        }

        /// <summary>Changes who may play a world, here and in its cloud copy.</summary>
        public static async Task SetSharing(WorldRecord world, WorldPrivacy privacy, bool alwaysOpen)
        {
            // An always-open world changes in the cloud first: offline it stays shared, so no copy goes its own way.
            bool shared = world.alwaysOpen && !string.IsNullOrEmpty(world.cloudId);
            if (shared) await Cloud.SignInQuietly();
            else WorldLibrary.SetSharing(world.id, privacy, alwaysOpen);
            if (!Cloud.SignedIn || string.IsNullOrEmpty(world.cloudId)) return;
            await Cloud.Set($"{Collection}/{world.cloudId}", new Dictionary<string, object>
            {
                { "privacy", privacy.ToString().ToLowerInvariant() },
                { "alwaysOpen", privacy != WorldPrivacy.Solo && alwaysOpen }
            });
            if (shared) WorldLibrary.SetSharing(world.id, privacy, alwaysOpen);
        }

        /// <summary>Gone for good: removes the cloud copy too, so it does not come back on the next sync.</summary>
        public static async Task Purge(string code)
        {
            if (!Cloud.SignedIn || string.IsNullOrEmpty(code)) return;
            string path = $"{Collection}/{code}";
            var doc = await Cloud.Get(path);
            if (doc == null || Cloud.Str(doc, "owner") != Cloud.Uid) return;
            await CloudBackups.DeleteAll(doc);
            long parts = Math.Max(Cloud.Long(doc, "parts"), Cloud.Long(doc, "deletedParts"));
            for (int i = 0; i < parts; i++) await Cloud.Delete($"{path}/parts/{i}");
            await Cloud.Delete(path);
        }

        /// <summary>The save text of a cloud world.</summary>
        public static Task<string> Download(JObject doc) => Download(doc, Cloud.Long(doc, "parts"));

        private static async Task<string> Download(JObject doc, long count)
        {
            string path = $"{Collection}/{Cloud.IdOf(doc)}";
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

        // ---------- always-open worlds: whoever comes first runs it, the others join them ----------

        /// <summary>The always-open world this computer is in (running it or as a guest), or null.</summary>
        public static string SharedCode { get; private set; }

        /// <summary>Set when the runner of a shared world left: the menu goes straight back in.</summary>
        public static string Rejoin { get; set; }

        private static bool running;       // this computer runs SharedCode
        private static string runningId;   // its local copy
        private static int beatRun;        // stops an old heartbeat loop

        /// <summary>How strong this computer is: cores x GHz + GB of memory + GB of graphics memory.</summary>
        public static float PerformanceScore =>
            SystemInfo.processorCount * SystemInfo.processorFrequency / 1000f + SystemInfo.systemMemorySize / 1024f + SystemInfo.graphicsMemorySize / 1024f;

        /// <summary>How long a friend waits before taking over a world nobody runs: the stronger the computer, the shorter.</summary>
        public static int TakeoverDelayMs(float score)
        {
            var s = CloudSettings.Instance;
            return Mathf.Min(s.takeoverMaxMs, s.takeoverBaseMs + Mathf.RoundToInt(s.takeoverSpreadMs / Mathf.Max(1f, score)));
        }

        /// <summary>The later of two game versions (an unreadable one loses).</summary>
        public static string NewerOf(string a, string b) =>
            !Version.TryParse(a, out var va) ? b : !Version.TryParse(b, out var vb) ? a : va >= vb ? a : b;

        /// <summary>The world was saved by a later game than this one (older worlds have no minVersion: fine).</summary>
        public static bool NeedsUpdate(JObject doc) =>
            Version.TryParse(Cloud.Str(doc, "minVersion"), out var need) && Version.TryParse(Application.version, out var mine) && need > mine;

        public static bool IsShared(JObject doc) => doc != null && PrivacyOf(doc) != WorldPrivacy.Solo && Cloud.Bool(doc, "alwaysOpen");

        /// <summary>Someone's game runs this world right now (its heartbeat is recent).</summary>
        // shortcut: compares the other computer's clock with ours; fine with normal clock drift, use server time if clocks are far off
        public static bool Running(JObject doc)
        {
            var s = CloudSettings.Instance;
            return DateTime.TryParse(Cloud.Str(doc, "heartbeat"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var beat)
                && (DateTime.UtcNow - beat.ToUniversalTime()).TotalSeconds < s.heartbeatSeconds * s.missedBeats;
        }

        /// <summary>Run by another player (our own old heartbeat is from a game that is gone).</summary>
        public static bool RunByOther(JObject doc) => Running(doc) && Cloud.Str(doc, "hostUid") != Cloud.Uid;

        private static string Now => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

        /// <summary>The guest side: we play in this shared world, run by someone else.</summary>
        public static async Task Entered(JObject doc)
        {
            SharedCode = Cloud.IdOf(doc);
            // Keep a copy here so the world shows in our list next time.
            if (FindLocal(SharedCode) == null)
                WorldLibrary.PutCloudWorld(SharedCode, Cloud.Str(doc, "name"), PrivacyOf(doc), true, await Download(doc));
        }

        /// <summary>
        /// Takes the job of running a shared world nobody runs, and returns it ready to load with our own character.
        /// world is null when another player took the job first.
        /// </summary>
        public static async Task<(WorldRecord world, SaveData data)> Claim(JObject doc, string playerId)
        {
            string code = Cloud.IdOf(doc);
            try
            {
                await Cloud.Set($"{Collection}/{code}", new Dictionary<string, object>
                    { { "hostUid", Cloud.Uid }, { "hostSession", "" }, { "heartbeat", Now } }, Cloud.UpdateTimeOf(doc));
            }
            catch (CloudException e) when (e.Code == "FAILED_PRECONDITION") { return (null, null); }
            SharedCode = code;
            running = true;
            Beat(code);

            string text = await Download(doc);
            var result = WorldLibrary.PutCloudWorld(code, Cloud.Str(doc, "name"), PrivacyOf(doc), true, text);
            SaveData data = null;
            if (result == SaveResult.Ok) result = SaveStore.Parse(text, out data);
            if (result != SaveResult.Ok) throw new InvalidDataException(Loc.Get("save.error." + result));
            var world = FindLocal(code);
            runningId = world.id;
            string owner = Cloud.Str(doc, "owner");
            if (string.IsNullOrEmpty(data.ownerUid)) data.ownerUid = owner; // cheats stay the owner's, whoever runs it
            GuestSave.TakeOver(data, playerId, owner == Cloud.Uid);
            return (world, data);
        }

        /// <summary>Tells joiners which online game runs the world.</summary>
        public static Task Announce(string sessionCode) => Cloud.Set($"{Collection}/{SharedCode}",
            new Dictionary<string, object> { { "hostSession", sessionCode }, { "heartbeat", Now } });

        private static async void Beat(string code)
        {
            int run = ++beatRun;
            var wait = TimeSpan.FromSeconds(CloudSettings.Instance.heartbeatSeconds);
            while (true)
            {
                await Task.Delay(wait);
                if (run != beatRun || !Application.isPlaying) return;
                try { await Cloud.Set($"{Collection}/{code}", new Dictionary<string, object> { { "heartbeat", Now } }); }
                catch (CloudException e) { Debug.LogWarning("Always-open heartbeat failed: " + e.Message); }
            }
        }

        /// <summary>
        /// Leaving a shared world: if we ran it, put it in the cloud (already saved here) and free it, before the
        /// friends are dropped, so whoever runs it next has everything. Never throws.
        /// </summary>
        public static async Task Release()
        {
            string code = SharedCode, id = runningId;
            bool ran = running;
            SharedCode = runningId = null;
            running = false;
            beatRun++;
            if (!ran) return;
            try
            {
                var world = id == null ? null : FindLocal(code);
                if (world != null) await Upload(world);
                await Cloud.Set($"{Collection}/{code}", new Dictionary<string, object> { { "hostSession", "" }, { "heartbeat", "" } });
            }
            catch (Exception e) { Debug.LogWarning("Handing back the always-open world failed: " + e.Message); }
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
                { "alwaysOpen", privacy != WorldPrivacy.Solo && world.alwaysOpen },
                { "deleted", "" }, // being uploaded, it is alive
                { "restored", world.restoredAtUtc ?? "" }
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

        internal static string Pack(string text)
        {
            using var output = new MemoryStream();
            using (var zip = new GZipStream(output, System.IO.Compression.CompressionLevel.Optimal))
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                zip.Write(bytes, 0, bytes.Length);
            }
            return Convert.ToBase64String(output.ToArray());
        }

        internal static string Unpack(string packed)
        {
            using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress);
            using var reader = new StreamReader(zip, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        internal static List<string> Cut(string text, int size)
        {
            var parts = new List<string>();
            for (int i = 0; i < text.Length; i += size) parts.Add(text.Substring(i, Math.Min(size, text.Length - i)));
            if (parts.Count == 0) parts.Add("");
            return parts;
        }
    }
}

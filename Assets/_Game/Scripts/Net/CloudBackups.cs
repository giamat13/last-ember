using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using LastEmber.Core;

namespace LastEmber.Net
{
    /// <summary>
    /// The best few backups of each of the player's worlds, beside its cloud copy, so they come along to a new computer.
    /// Their list is kept in the world's document, their contents as extra parts of it.
    /// </summary>
    public static class CloudBackups
    {
        public class Entry
        {
            public string file; // file name without extension: when and why
            public string name = "";
            public int parts;
            public bool picture;
        }

        private static bool syncing;

        /// <summary>Main menu, after the worlds: sends up new backups and brings them down for worlds that are new here.</summary>
        public static async Task Sync()
        {
            if (syncing || !Cloud.SignedIn || Cloud.IsAnonymous) return;
            syncing = true;
            try
            {
                foreach (var doc in await Cloud.Query("worlds", "owner", Cloud.Uid))
                {
                    var world = WorldLibrary.GetWorlds().FirstOrDefault(w => w.cloudId == Cloud.IdOf(doc));
                    if (world == null) continue;
                    string folder = WorldLibrary.BackupFolder(world.id), waiting = WorldLibrary.CloudBackupsWaiting(world.id);
                    if (File.Exists(waiting))
                    {
                        foreach (var entry in Index(doc)) await Download(Cloud.IdOf(doc), folder, entry);
                        File.Delete(waiting);
                    }
                    await Upload(doc, SaveBackups.Files(folder));
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { UnityEngine.Debug.LogWarning("Cloud backups: " + e.Message); }
            finally { syncing = false; }
        }

        /// <summary>
        /// Which backups the cloud should hold: the newest ones, those the player made or named before the automatic ones.
        /// </summary>
        public static List<Entry> Choose(List<Entry> cloud, List<SaveBackup> local, int count)
        {
            var all = local.Select(b => new Entry { file = Path.GetFileNameWithoutExtension(b.path), name = b.name }).ToList();
            foreach (var there in cloud)
            {
                var here = all.Find(e => e.file == there.file);
                if (here == null) all.Add(there);
                else { here.parts = there.parts; here.picture = there.picture; }
            }
            return all.OrderByDescending(e => e.name != "" || e.file.EndsWith("-manual")).ThenByDescending(e => e.file, StringComparer.Ordinal).Take(count).ToList();
        }

        private static async Task Upload(JObject doc, List<SaveBackup> local)
        {
            string code = Cloud.IdOf(doc);
            var before = Index(doc);
            var kept = Choose(before, local, CloudSettings.Instance.cloudBackups);
            foreach (var entry in kept.Where(e => e.parts == 0))
            {
                string path = local.Find(b => Path.GetFileNameWithoutExtension(b.path) == entry.file).path;
                var parts = CloudWorlds.Cut(CloudWorlds.Pack(File.ReadAllText(path)), CloudSettings.Instance.worldPartChars);
                for (int i = 0; i < parts.Count; i++) await Put(code, entry.file + "_" + i, parts[i]);
                string picture = Path.ChangeExtension(path, SaveBackups.PictureExtension);
                entry.picture = File.Exists(picture);
                if (entry.picture) await Put(code, entry.file + "_picture", Convert.ToBase64String(File.ReadAllBytes(picture)));
                entry.parts = parts.Count;
            }
            await Store(code, before, kept);
        }

        /// <summary>The player deleted this backup: here and there.</summary>
        public static async Task Delete(WorldRecord world, string path)
        {
            if (!Cloud.SignedIn || string.IsNullOrEmpty(world.cloudId)) return;
            var doc = await Cloud.Get("worlds/" + world.cloudId);
            if (doc == null || Cloud.Str(doc, "owner") != Cloud.Uid) return;
            var before = Index(doc);
            await Store(world.cloudId, before, before.Where(e => e.file != Path.GetFileNameWithoutExtension(path)).ToList());
        }

        /// <summary>The whole cloud world goes.</summary>
        internal static Task DeleteAll(JObject doc) => Store(Cloud.IdOf(doc), Index(doc), new List<Entry>());

        // The list first: a list naming parts that are gone would be worse than parts nobody names.
        private static async Task Store(string code, List<Entry> before, List<Entry> after)
        {
            string text = JsonConvert.SerializeObject(after);
            if (text == JsonConvert.SerializeObject(before)) return;
            await Cloud.Set("worlds/" + code, new Dictionary<string, object> { { "backups", text } });
            foreach (var gone in before.Where(b => after.All(a => a.file != b.file)))
            {
                for (int i = 0; i < gone.parts; i++) await Cloud.Delete($"worlds/{code}/parts/{Part(gone.file + "_" + i)}");
                if (gone.picture) await Cloud.Delete($"worlds/{code}/parts/{Part(gone.file + "_picture")}");
            }
        }

        private static async Task Download(string code, string folder, Entry entry)
        {
            string path = Path.Combine(folder, entry.file + "." + SaveStore.Extension);
            // the name comes from outside: only a plain file name goes to the disk
            if (entry.file.Any(c => !char.IsLetterOrDigit(c) && c != '-') || File.Exists(path)) return;
            var packed = new System.Text.StringBuilder();
            for (int i = 0; i < entry.parts; i++) packed.Append(await Get(code, entry.file + "_" + i));
            try
            {
                string text = CloudWorlds.Unpack(packed.ToString());
                if (SaveStore.Parse(text, out _) != SaveResult.Ok) return;
                if (entry.picture) File.WriteAllBytes(Path.ChangeExtension(path, SaveBackups.PictureExtension), Convert.FromBase64String(await Get(code, entry.file + "_picture")));
                SaveBackups.Rename(path, entry.name);
                File.WriteAllText(path, text);
            }
            catch (Exception e) when (e is FormatException || e is InvalidDataException) { UnityEngine.Debug.LogWarning("Damaged cloud backup: " + e.Message); }
        }

        private static List<Entry> Index(JObject doc)
        {
            try { return JsonConvert.DeserializeObject<List<Entry>>(Cloud.Str(doc, "backups") ?? "") ?? new List<Entry>(); }
            catch (JsonException) { return new List<Entry>(); }
        }

        private static string Part(string id) => "backup_" + id;

        private static Task Put(string code, string id, string data) =>
            Cloud.Set($"worlds/{code}/parts/{Part(id)}", new Dictionary<string, object> { { "data", data } });

        private static async Task<string> Get(string code, string id) =>
            Cloud.Str(await Cloud.Get($"worlds/{code}/parts/{Part(id)}"), "data") ?? "";
    }
}

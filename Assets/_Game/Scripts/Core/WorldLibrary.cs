using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LastEmber.Core
{
    [Serializable]
    public sealed class WorldRecord
    {
        public string id;
        public string name;
        public string createdAtUtc;
        public string lastPlayedUtc;
        public string savedAtUtc;
        public int seed;
        public string species;
        public string difficulty;  // Difficulty name; empty in older catalogs = Normal
        public double totalHours;
        public string cloudId;     // code of its cloud copy; empty = not uploaded yet
        public string privacy;     // WorldPrivacy name; empty in older catalogs = Solo
        public bool alwaysOpen;    // friends may play it while the owner is away
        public bool pvp;           // players may hurt each other (off by default)
        public bool protectBuilds; // players may not take apart what others built (off by default)
        public string gameVersion; // the latest game that saved it; empty in older catalogs
        public string deletedAtUtc; // only in the list of deleted worlds
        public string restoredAtUtc; // last brought back from that list (tells the cloud it is alive again)
        public int maxPlayers; // 0 = the usual number (also older worlds)
    }

    /// <summary>Who may play a world: only its owner, friends with its code, or anyone from the public list.</summary>
    public enum WorldPrivacy { Solo, Private, Public }

    [Serializable]
    internal sealed class WorldCatalog
    {
        public string format;
        public int version;
        public List<WorldRecord> worlds = new List<WorldRecord>();
        public List<WorldRecord> deleted = new List<WorldRecord>(); // kept for a while, see DeletedDays
    }

    /// <summary>
    /// Index of independent worlds. Each entry owns its own SaveStore, backup and metadata.
    /// The old single-slot save is copied into the library on first launch and is never deleted.
    /// </summary>
    public static class WorldLibrary
    {
        private const string CatalogFormat = "last-ember-worlds";
        private const int CatalogVersion = 1;

        private static WorldCatalog catalog;
        private static string activeWorldId;
        private static bool catalogIsNewer;

        private static string SaveRoot => Path.Combine(Application.persistentDataPath,
            Application.isEditor ? "SavesEditor" : "Saves");
        private static string WorldsFolder => Path.Combine(SaveRoot, "Worlds");
        private static string CatalogPath => Path.Combine(SaveRoot, "worlds.json");
        public static string ActiveId => activeWorldId;

        /// <summary>The save used by SaveService in the world currently being played.</summary>
        public static SaveStore ActiveStore
        {
            get
            {
                EnsureLoaded();
                return string.IsNullOrEmpty(ActiveId) ? new SaveStore(SaveRoot) : StoreForId(ActiveId);
            }
        }

        public static string ActiveWorldName
        {
            get
            {
                EnsureLoaded();
                var entry = Find(ActiveId);
                return entry != null ? entry.name : string.Empty;
            }
        }

        public static IReadOnlyList<WorldRecord> GetWorlds()
        {
            EnsureLoaded();
            var result = new List<WorldRecord>();
            foreach (var world in catalog.worlds) result.Add(Clone(world));
            result.Sort((a, b) => string.CompareOrdinal(SortDate(b), SortDate(a)));
            return result;
        }

        public static WorldRecord CreateWorld(string name, int seed, HumanSpecies species, Difficulty difficulty = Difficulty.Normal)
        {
            EnsureLoaded();
            var entry = new WorldRecord
            {
                id = Guid.NewGuid().ToString("N"),
                name = CleanName(name),
                createdAtUtc = DateTime.UtcNow.ToString("o"),
                lastPlayedUtc = DateTime.UtcNow.ToString("o"),
                seed = seed == 0 ? UnityEngine.Random.Range(1, int.MaxValue) : seed,
                species = species.ToString(),
                difficulty = difficulty.ToString(),
                totalHours = 0
            };
            catalog.worlds.Add(entry);
            activeWorldId = entry.id;
            Persist();
            return Clone(entry);
        }

        public static bool ActivateWorld(string id)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return false;
            BackUp(id, BackupKind.Session); // as it was before this time
            activeWorldId = entry.id;
            entry.lastPlayedUtc = DateTime.UtcNow.ToString("o");
            Persist();
            return true;
        }

        public static bool RenameWorld(string id, string name)
        {
            EnsureLoaded();
            if (string.IsNullOrWhiteSpace(name)) return false;
            var entry = Find(id);
            if (entry == null) return false;
            entry.name = CleanName(name);
            Persist();
            return true;
        }

        /// <summary>How long a deleted world can be brought back.</summary>
        public const int DeletedDays = 30;

        /// <summary>Takes a world off the list. It can be brought back for <see cref="DeletedDays"/> days, unless it is gone for good.</summary>
        public static bool DeleteWorld(string id, bool forGood = false, string at = null)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return false;

            try
            {
                string folder = WorldFolder(entry.id);
                if (forGood || !StoreForId(entry.id).HasSave)
                {
                    if (Directory.Exists(folder)) Directory.Delete(folder, true);
                }
                else
                {
                    entry.deletedAtUtc = at ?? DateTime.UtcNow.ToString("o");
                    catalog.deleted.Add(entry); // its files stay where they are
                }
                catalog.worlds.Remove(entry);
                if (activeWorldId == id) activeWorldId = null;
                Persist();
                return true;
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning("Could not delete world: " + e.Message);
                return false;
            }
        }

        /// <summary>The deleted worlds that can still be brought back, newest first.</summary>
        public static List<WorldRecord> DeletedWorlds()
        {
            EnsureLoaded();
            var result = catalog.deleted.ConvertAll(Clone);
            result.Sort((a, b) => string.CompareOrdinal(b.deletedAtUtc, a.deletedAtUtc));
            return result;
        }

        public static int DaysUntilGone(WorldRecord world) =>
            Mathf.Max(0, Mathf.CeilToInt((float)(DeletedAt(world).AddDays(DeletedDays) - DateTime.UtcNow).TotalDays));

        private static DateTime DeletedAt(WorldRecord world) =>
            DateTime.TryParse(world.deletedAtUtc, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var at)
                ? at.ToUniversalTime() : DateTime.UtcNow;

        public static bool RestoreDeleted(string id)
        {
            EnsureLoaded();
            var entry = catalog.deleted.Find(w => w.id == id);
            if (entry == null) return false;
            catalog.deleted.Remove(entry);
            entry.deletedAtUtc = null;
            entry.restoredAtUtc = DateTime.UtcNow.ToString("o");
            // deleted offline, it may have come back from the cloud meanwhile: this one is then a world of its own
            if (catalog.worlds.Exists(w => !string.IsNullOrEmpty(entry.cloudId) && w.cloudId == entry.cloudId)) entry.cloudId = null;
            catalog.worlds.Add(entry);
            Persist();
            return true;
        }

        /// <summary>Removes a deleted world's files too.</summary>
        public static bool Forget(string id)
        {
            EnsureLoaded();
            var entry = catalog.deleted.Find(w => w.id == id);
            if (entry == null) return false;
            try
            {
                if (Directory.Exists(WorldFolder(id))) Directory.Delete(WorldFolder(id), true);
                catalog.deleted.Remove(entry);
                Persist();
                return true;
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning("Could not delete world: " + e.Message);
                return false;
            }
        }

        /// <summary>Imports a validated .ember save as a new world without replacing another world.</summary>
        public static SaveResult ImportWorld(string source, out WorldRecord imported, string name = null)
        {
            imported = null;
            EnsureLoaded();
            var read = SaveStore.ReadFile(source, out var data);
            if (read != SaveResult.Ok) return read;

            string id = Guid.NewGuid().ToString("N");
            var store = StoreForId(id);
            var result = store.Write(data);
            if (result != SaveResult.Ok) return result;

            name ??= Path.GetFileNameWithoutExtension(source);
            string picture = Path.ChangeExtension(source, SaveBackups.PictureExtension); // a backup has one
            if (File.Exists(picture)) WorldPictures.Replace(WorldFolder(id), File.ReadAllBytes(picture));
            if (string.IsNullOrWhiteSpace(name)) name = "Imported World";
            var entry = new WorldRecord
            {
                id = id,
                name = CleanName(name),
                createdAtUtc = DateTime.UtcNow.ToString("o"),
                lastPlayedUtc = string.Empty,
                savedAtUtc = data.savedAtUtc ?? string.Empty,
                seed = data.seed,
                species = HumanTypes.Parse(data.species).ToString(),
                difficulty = Difficulties.Parse(data.difficulty).ToString(),
                totalHours = data.totalHours
            };
            catalog.worlds.Add(entry);
            Persist();
            imported = Clone(entry);
            return SaveResult.Ok;
        }

        public static SaveResult ExportWorld(string id, string destination)
        {
            EnsureLoaded();
            if (Find(id) == null) return SaveResult.Missing;
            return StoreForId(id).Export(destination);
        }

        public static string BackupFolder(string id) => Path.Combine(WorldFolder(id), "Backups"); // deleted with the world

        /// <summary>This file exists while a world that came from the cloud still lacks its backups.</summary>
        public static string CloudBackupsWaiting(string id) => Path.Combine(BackupFolder(id), "cloud.waiting");

        /// <summary>The world's own folder: its save and its pictures.</summary>
        public static string FolderOf(string id) => WorldFolder(id);

        public static SaveResult BackUp(string id, BackupKind kind = BackupKind.Manual)
        {
            EnsureLoaded();
            return Find(id) == null ? SaveResult.Missing : SaveBackups.Create(StoreForId(id), BackupFolder(id), kind);
        }

        /// <summary>Every world, before a new version of the game touches them.</summary>
        public static void BackUpAll()
        {
            EnsureLoaded();
            foreach (var world in catalog.worlds) BackUp(world.id, BackupKind.Update);
        }

        public static List<SaveBackup> Backups(string id)
        {
            EnsureLoaded();
            return Find(id) == null ? new List<SaveBackup>() : SaveBackups.List(BackupFolder(id));
        }

        public static SaveResult Restore(string id, string backup)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return SaveResult.Missing;
            var store = StoreForId(id);
            var result = SaveBackups.Restore(store, BackupFolder(id), backup);
            if (result != SaveResult.Ok || store.TryRead(out var data) != SaveResult.Ok) return result;
            entry.species = HumanTypes.Parse(data.species).ToString();
            entry.totalHours = data.totalHours;
            entry.savedAtUtc = data.savedAtUtc;
            Persist();
            return result;
        }

        /// <summary>Updates the selected world's list metadata after a successful save.</summary>
        public static void UpdateActiveFrom(SaveData data)
        {
            EnsureLoaded();
            var entry = Find(ActiveId);
            if (entry == null || data == null) return;
            entry.seed = data.seed;
            entry.species = HumanTypes.Parse(data.species).ToString();
            entry.difficulty = Difficulties.Parse(data.difficulty).ToString();
            entry.totalHours = data.totalHours;
            entry.savedAtUtc = data.savedAtUtc ?? DateTime.UtcNow.ToString("o");
            entry.gameVersion = LastEmber.Net.CloudWorlds.NewerOf(entry.gameVersion, Application.version);
            Persist();
        }

        public static WorldPrivacy PrivacyOf(WorldRecord world) =>
            world != null && Enum.TryParse(world.privacy, out WorldPrivacy p) ? p : WorldPrivacy.Solo;

        /// <summary>The world being played, or null.</summary>
        public static WorldRecord ActiveRecord
        {
            get
            {
                EnsureLoaded();
                var entry = Find(ActiveId);
                return entry != null ? Clone(entry) : null;
            }
        }

        public static void SetSharing(string id, WorldPrivacy privacy, bool alwaysOpen)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return;
            entry.privacy = privacy.ToString();
            entry.alwaysOpen = privacy != WorldPrivacy.Solo && alwaysOpen;
            Persist();
        }

        public static void SetPvp(string id, bool on)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return;
            entry.pvp = on;
            Persist();
        }

        public static void SetProtectBuilds(string id, bool on)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return;
            entry.protectBuilds = on;
            Persist();
        }

        public const int UsualPlayers = 4;

        public static int MaxPlayersOf(WorldRecord world) => world.maxPlayers > 0 ? world.maxPlayers : UsualPlayers;

        public static void SetMaxPlayers(string id, int most)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return;
            entry.maxPlayers = most;
            Persist();
        }

        public static void SetCloudId(string id, string cloudId)
        {
            EnsureLoaded();
            var entry = Find(id);
            if (entry == null) return;
            entry.cloudId = cloudId;
            Persist();
        }

        public static SaveResult ReadText(string id, out string text)
        {
            EnsureLoaded();
            text = null;
            return Find(id) == null ? SaveResult.Missing : StoreForId(id).ReadText(out text);
        }

        /// <summary>Stores a world that came from the cloud: replaces the local copy with that code, or adds it.</summary>
        public static SaveResult PutCloudWorld(string cloudId, string name, WorldPrivacy privacy, bool alwaysOpen, string text)
        {
            EnsureLoaded();
            var result = SaveStore.Parse(text, out var data);
            if (result != SaveResult.Ok) return result;
            WorldRecord entry = null;
            foreach (var world in catalog.worlds) if (world.cloudId == cloudId) entry = world;
            entry ??= catalog.deleted.Find(w => w.cloudId == cloudId); // deleted here but not in the cloud
            bool added = entry == null || !catalog.worlds.Contains(entry);
            entry ??= new WorldRecord { id = Guid.NewGuid().ToString("N"), createdAtUtc = DateTime.UtcNow.ToString("o"), cloudId = cloudId };
            result = StoreForId(entry.id).WriteText(text);
            if (result != SaveResult.Ok) return result;
            catalog.deleted.Remove(entry);
            entry.deletedAtUtc = null;
            WorldPictures.Replace(WorldFolder(entry.id), null); // they showed the older save
            entry.name = CleanName(name);
            entry.seed = data.seed;
            entry.species = HumanTypes.Parse(data.species).ToString();
            entry.difficulty = Difficulties.Parse(data.difficulty).ToString();
            entry.totalHours = data.totalHours;
            entry.savedAtUtc = data.savedAtUtc ?? string.Empty;
            entry.privacy = privacy.ToString();
            entry.alwaysOpen = alwaysOpen;
            if (added)
            {
                catalog.worlds.Add(entry);
                try
                {
                    Directory.CreateDirectory(BackupFolder(entry.id));
                    File.WriteAllText(CloudBackupsWaiting(entry.id), "");
                }
                catch (Exception e) when (IsFileError(e)) { Debug.LogWarning("The cloud backups will not come: " + e.Message); }
            }
            Persist();
            return SaveResult.Ok;
        }

        /// <summary>Use when returning to the title screen or starting a flow with no selected world.</summary>
        public static void ClearActiveWorld() => activeWorldId = null;

        private static void EnsureLoaded()
        {
            if (catalog != null) return;

            try { Directory.CreateDirectory(SaveRoot); }
            catch (Exception e) when (IsFileError(e)) { Debug.LogWarning("Could not create save folder: " + e.Message); }

            catalog = ReadCatalog(CatalogPath) ?? ReadCatalog(CatalogPath + ".bak");
            if (catalog != null)
            {
                catalogIsNewer = false;
                if (catalog.worlds == null) catalog.worlds = new List<WorldRecord>();
                catalog.worlds.RemoveAll(w => w == null || !IsSafeId(w.id));
                catalog.deleted ??= new List<WorldRecord>();
                catalog.deleted.RemoveAll(w => w == null || !IsSafeId(w.id));
                foreach (var old in catalog.deleted.FindAll(w => DeletedAt(w).AddDays(DeletedDays) < DateTime.UtcNow)) Forget(old.id);
                return;
            }

            catalog = new WorldCatalog { format = CatalogFormat, version = CatalogVersion };
            if (catalogIsNewer)
            {
                Debug.LogError("This world list was created by a newer version of Last Ember. It will not be overwritten.");
                return;
            }
            MigrateLegacySave();
            Persist();
        }

        private static WorldCatalog ReadCatalog(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var data = JsonUtility.FromJson<WorldCatalog>(File.ReadAllText(path));
                if (data == null || data.format != CatalogFormat || data.version < 1 || data.worlds == null)
                    return null;
                if (data.version > CatalogVersion)
                {
                    catalogIsNewer = true;
                    return null;
                }
                return data;
            }
            catch (Exception e) when (e is ArgumentException || IsFileError(e))
            {
                Debug.LogWarning("Could not read world list: " + e.Message);
                return null;
            }
        }

        private static void MigrateLegacySave()
        {
            // If an interrupted migration already copied the data, reuse it rather than duplicating it.
            const string legacyId = "legacy-world";
            var migratedStore = StoreForId(legacyId);
            SaveData data = null;
            SaveResult result = migratedStore.TryRead(out data);

            if (result != SaveResult.Ok)
            {
                var legacyStore = new SaveStore(SaveRoot);
                result = legacyStore.TryRead(out data);
                if (result != SaveResult.Ok) return;
                result = migratedStore.Write(data);
                if (result != SaveResult.Ok) return;
            }

            catalog.worlds.Add(new WorldRecord
            {
                id = legacyId,
                name = "Survival World",
                createdAtUtc = DateTime.UtcNow.ToString("o"),
                lastPlayedUtc = data.savedAtUtc ?? string.Empty,
                savedAtUtc = data.savedAtUtc ?? string.Empty,
                seed = data.seed,
                species = HumanTypes.Parse(data.species).ToString(),
                difficulty = Difficulties.Parse(data.difficulty).ToString(),
                totalHours = data.totalHours
            });
        }

        private static void Persist()
        {
            if (catalogIsNewer) return;
            try
            {
                Directory.CreateDirectory(SaveRoot);
                var json = JsonUtility.ToJson(catalog, true);
                string temp = CatalogPath + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(CatalogPath)) File.Replace(temp, CatalogPath, CatalogPath + ".bak");
                else File.Move(temp, CatalogPath);
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning("Could not save world list: " + e.Message);
            }
        }

        private static SaveStore StoreForId(string id)
        {
            if (!IsSafeId(id)) throw new ArgumentException("Invalid world id.", nameof(id));
            return new SaveStore(WorldFolder(id));
        }

        private static string WorldFolder(string id) => Path.Combine(WorldsFolder, id);

        private static WorldRecord Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var world in catalog.worlds)
                if (world.id == id) return world;
            return null;
        }

        private static bool IsSafeId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 80) return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '-' && c != '_') return false;
            return true;
        }

        private static string CleanName(string name)
        {
            string value = string.IsNullOrWhiteSpace(name) ? "New World" : name.Trim();
            return value.Length > 48 ? value.Substring(0, 48) : value;
        }

        private static string SortDate(WorldRecord world) =>
            !string.IsNullOrEmpty(world.lastPlayedUtc) ? world.lastPlayedUtc : world.createdAtUtc ?? string.Empty;

        private static WorldRecord Clone(WorldRecord source) => new WorldRecord
        {
            id = source.id,
            name = source.name,
            createdAtUtc = source.createdAtUtc,
            lastPlayedUtc = source.lastPlayedUtc,
            savedAtUtc = source.savedAtUtc,
            seed = source.seed,
            species = source.species,
            difficulty = source.difficulty,
            totalHours = source.totalHours,
            cloudId = source.cloudId,
            privacy = source.privacy,
            alwaysOpen = source.alwaysOpen,
            pvp = source.pvp,
            protectBuilds = source.protectBuilds,
            gameVersion = source.gameVersion,
            deletedAtUtc = source.deletedAtUtc,
            maxPlayers = source.maxPlayers
        };

        private static bool IsFileError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is NotSupportedException ||
            e is System.Security.SecurityException;
    }
}
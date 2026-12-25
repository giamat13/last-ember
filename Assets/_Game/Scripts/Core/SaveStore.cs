using System;
using System.IO;
using UnityEngine;

namespace LastEmber.Core
{
    public enum SaveResult { Ok, Missing, Corrupt, Newer, Failed }

    /// <summary>
    /// One world's save file, written safely. The previous version is kept as a backup.
    /// Export copies a valid save to a file the player chose; import validates before replacing this slot.
    /// </summary>
    public sealed class SaveStore
    {
        public const string Extension = "ember";

        private readonly string folder;

        public SaveStore(string folder) => this.folder = folder;

        public string MainPath => Path.Combine(folder, "world." + Extension);
        public string BackupPath => MainPath + ".bak";
        public bool HasSave => File.Exists(MainPath) || File.Exists(BackupPath);

        public SaveResult Write(SaveData data) => Replace(ToText(data));

        /// <summary>The current save as stored (for the cloud): the text is kept exactly, with its own save time.</summary>
        public SaveResult ReadText(out string text)
        {
            text = null;
            foreach (string path in new[] { MainPath, BackupPath })
            {
                if (ReadFile(path, out _) != SaveResult.Ok) continue;
                try { text = File.ReadAllText(path); return SaveResult.Ok; }
                catch (Exception e) when (IsFileError(e)) { Debug.LogWarning($"Could not read the save: {e.Message}"); }
            }
            return HasSave ? SaveResult.Failed : SaveResult.Missing;
        }

        /// <summary>Makes checked save text (from the cloud) this slot's save, keeping its own save time.</summary>
        public SaveResult WriteText(string json)
        {
            var result = Parse(json, out _);
            return result == SaveResult.Ok ? Replace(json) : result;
        }

        /// <summary>The current save, or the one before it if the current file is gone or damaged.</summary>
        public SaveResult TryRead(out SaveData data)
        {
            var result = ReadFile(MainPath, out data);
            if (result != SaveResult.Missing && result != SaveResult.Corrupt) return result;
            return ReadFile(BackupPath, out data) == SaveResult.Ok ? SaveResult.Ok : result;
        }

        /// <summary>Copies the newest valid save, falling back to the backup if needed.</summary>
        public SaveResult Export(string destination)
        {
            var result = TryRead(out _);
            if (result != SaveResult.Ok) return result;

            // The main file can be missing or corrupt while the backup is still recoverable.
            string source = ReadFile(MainPath, out _) == SaveResult.Ok ? MainPath : BackupPath;
            try
            {
                File.Copy(source, destination, true);
                return SaveResult.Ok;
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning($"Export failed: {e.Message}");
                return SaveResult.Failed;
            }
        }

        /// <summary>Makes a file the player chose this slot's save. A bad file changes nothing.</summary>
        public SaveResult Import(string source)
        {
            var result = ReadFile(source, out _);
            if (result != SaveResult.Ok) return result;
            try
            {
                return Replace(File.ReadAllText(source));
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning($"Import failed: {e.Message}");
                return SaveResult.Failed;
            }
        }

        public static SaveResult ReadFile(string path, out SaveData data)
        {
            data = null;
            if (!File.Exists(path)) return SaveResult.Missing;
            try
            {
                return Parse(File.ReadAllText(path), out data);
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning($"Could not read the save: {e.Message}");
                return SaveResult.Failed;
            }
        }

        /// <summary>Checks and reads a save from text (a file, or a world sent over the network).</summary>
        public static SaveResult Parse(string json, out SaveData data)
        {
            data = null;
            try
            {
                var read = JsonUtility.FromJson<SaveData>(json);
                if (read == null || read.format != SaveData.FormatId || read.version < 1) return SaveResult.Corrupt;
                if (read.version > SaveData.CurrentVersion) return SaveResult.Newer;
                if (read.seed == 0 || !IsFinite(read.totalHours) || read.totalHours < 0 || !IsFinite(read.player.position))
                    return SaveResult.Corrupt;
                // The one gift of older saves was set down beside whoever ran the world: everyone else still gets theirs.
                if (!read.giftPerPlayer) read.player.christmasGiftYear = read.christmasGiftYear;
                read.giftPerPlayer = true;
                data = read;
                return SaveResult.Ok;
            }
            catch (ArgumentException)
            {
                return SaveResult.Corrupt;
            }
        }

        /// <summary>The text a save is written as (stamped with format, version and time).</summary>
        public static string ToText(SaveData data)
        {
            data.format = SaveData.FormatId;
            data.version = SaveData.CurrentVersion;
            data.gameVersion = Application.version;
            data.savedAtUtc = DateTime.UtcNow.ToString("o");
            return JsonUtility.ToJson(data, true);
        }

        private SaveResult Replace(string json)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string temp = MainPath + ".tmp";
                WriteToDisk(temp, json);
                if (!File.Exists(MainPath)) File.Move(temp, MainPath);
                else File.Replace(temp, MainPath, ReadFile(MainPath, out _) == SaveResult.Ok ? BackupPath : null);
                return SaveResult.Ok;
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning($"Could not write the save: {e.Message}");
                return SaveResult.Failed;
            }
        }

        /// <summary>Does not return until the bytes are on the disk, not just in memory.</summary>
        private static void WriteToDisk(string path, string text)
        {
            var bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }

        private static bool IsFileError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is NotSupportedException ||
            e is System.Security.SecurityException;

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
    }
}
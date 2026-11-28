using System;
using System.IO;
using UnityEngine;

namespace LastEmber.Core
{
    public enum SaveResult { Ok, Missing, Corrupt, Newer, Failed }

    /// <summary>
    /// The save file on disk: one slot, written safely (a crash or power cut never leaves half a file), the previous
    /// one kept as a backup and used if the main file is damaged. Export copies it anywhere; import checks a file
    /// before it replaces the slot.
    /// </summary>
    public sealed class SaveStore
    {
        public const string Extension = "ember";

        private readonly string folder;

        public SaveStore(string folder) => this.folder = folder;

        public string MainPath => Path.Combine(folder, "world." + Extension);
        public string BackupPath => MainPath + ".bak";
        public bool HasSave => File.Exists(MainPath) || File.Exists(BackupPath);

        public SaveResult Write(SaveData data)
        {
            data.format = SaveData.FormatId;
            data.version = SaveData.CurrentVersion;
            data.gameVersion = Application.version;
            data.savedAtUtc = DateTime.UtcNow.ToString("o");
            return Replace(JsonUtility.ToJson(data, true));
        }

        /// <summary>The current save, or the one before it if the current file is gone or damaged.</summary>
        public SaveResult TryRead(out SaveData data)
        {
            var result = ReadFile(MainPath, out data);
            if (result != SaveResult.Missing && result != SaveResult.Corrupt) return result;
            return ReadFile(BackupPath, out data) == SaveResult.Ok ? SaveResult.Ok : result;
        }

        /// <summary>Copies the current save to a file the player chose.</summary>
        public SaveResult Export(string destination)
        {
            if (!File.Exists(MainPath)) return SaveResult.Missing;
            try
            {
                File.Copy(MainPath, destination, true);
                return SaveResult.Ok;
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning($"Export failed: {e.Message}");
                return SaveResult.Failed;
            }
        }

        /// <summary>Makes a file the player chose the current save. A bad file changes nothing.</summary>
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
                var read = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (read == null || read.format != SaveData.FormatId || read.version < 1) return SaveResult.Corrupt;
                if (read.version > SaveData.CurrentVersion) return SaveResult.Newer;
                if (read.seed == 0 || !IsFinite(read.totalHours) || read.totalHours < 0 || !IsFinite(read.player.position))
                    return SaveResult.Corrupt;
                data = read;
                return SaveResult.Ok;
            }
            catch (ArgumentException)
            {
                return SaveResult.Corrupt; // not JSON
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning($"Could not read the save: {e.Message}");
                return SaveResult.Failed;
            }
        }

        private SaveResult Replace(string json)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string temp = MainPath + ".tmp";
                WriteToDisk(temp, json);
                if (!File.Exists(MainPath)) File.Move(temp, MainPath);
                // A damaged file must not push the good backup out.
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
            e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is System.Security.SecurityException;

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
    }
}

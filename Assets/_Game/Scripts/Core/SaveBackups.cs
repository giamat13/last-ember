using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>Why a backup was made.</summary>
    public enum BackupKind { Manual, Session, Update, Restore }

    /// <summary>One dated copy of a world's save.</summary>
    public struct SaveBackup
    {
        public string path;
        public DateTime atUtc;
        public BackupKind kind;
        public int day;
    }

    /// <summary>
    /// Dated copies of one world's save, in a folder of their own. Of the automatic ones only the newest are kept;
    /// the ones the player made stay until the player deletes them.
    /// </summary>
    public static class SaveBackups
    {
        public const int KeptAutomatic = 10; // from starting to play and from going back
        public const int KeptUpdates = 3;    // counted apart, so playing a lot does not push them out
        private const string Stamp = "yyyyMMdd-HHmmss-fff";

        public static SaveResult Create(SaveStore store, string folder, BackupKind kind)
        {
            var result = store.ReadText(out var text);
            if (result != SaveResult.Ok) return result;
            try
            {
                Directory.CreateDirectory(folder);
                var all = List(folder);
                // opened and closed without playing on: the newest backup is this very save
                if (kind != BackupKind.Manual && all.Count > 0 && File.ReadAllText(all[0].path) == text) return SaveResult.Ok;
                var at = DateTime.UtcNow;
                string path;
                do
                {
                    path = Path.Combine(folder, at.ToString(Stamp, CultureInfo.InvariantCulture) + "-" + kind.ToString().ToLowerInvariant() + "." + SaveStore.Extension);
                    at = at.AddMilliseconds(1);
                } while (File.Exists(path));
                File.WriteAllText(path, text);
                all = List(folder);
                foreach (var old in all.Where(b => b.kind == BackupKind.Session || b.kind == BackupKind.Restore).Skip(KeptAutomatic)
                             .Concat(all.Where(b => b.kind == BackupKind.Update).Skip(KeptUpdates))) File.Delete(old.path);
                return SaveResult.Ok;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Backup failed: " + e.Message);
                return SaveResult.Failed;
            }
        }

        /// <summary>The readable backups, newest first.</summary>
        public static List<SaveBackup> List(string folder)
        {
            var found = new List<SaveBackup>();
            if (!Directory.Exists(folder)) return found;
            foreach (string path in Directory.GetFiles(folder, "*." + SaveStore.Extension))
            {
                var name = Regex.Match(Path.GetFileNameWithoutExtension(path), "^(.+)-([a-z]+)$");
                if (!name.Success || !Enum.TryParse(name.Groups[2].Value, true, out BackupKind kind) || !DateTime.TryParseExact(name.Groups[1].Value, Stamp, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)) continue;
                if (SaveStore.ReadFile(path, out var data) != SaveResult.Ok) continue;
                found.Add(new SaveBackup { path = path, atUtc = at, kind = kind, day = (int)(data.totalHours / 24.0) + 1 });
            }
            return found.OrderByDescending(b => b.atUtc).ToList();
        }

        public static bool Delete(string path)
        {
            try { File.Delete(path); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not delete the backup: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// Makes a backup the world's save again; the world as it is now is backed up first. The restored save counts as
        /// saved now, so the cloud copy does not undo it.
        /// </summary>
        public static SaveResult Restore(SaveStore store, string folder, string path)
        {
            var result = SaveStore.ReadFile(path, out _);
            if (result != SaveResult.Ok) return result;
            try
            {
                // read before backing up: the pruning there may throw this very file away
                string text = Regex.Replace(File.ReadAllText(path), "(\"savedAtUtc\"\\s*:\\s*\")[^\"]*",
                    "${1}" + DateTime.UtcNow.ToString("o"));
                var kept = Create(store, folder, BackupKind.Restore);
                return kept == SaveResult.Ok || kept == SaveResult.Missing ? store.WriteText(text) : kept;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Restore failed: " + e.Message);
                return SaveResult.Failed;
            }
        }
    }
}

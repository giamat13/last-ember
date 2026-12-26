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
    public enum BackupKind { Manual, Session, Update, Restore, Save, Hourly, Danger }

    /// <summary>One dated copy of a world's save.</summary>
    public struct SaveBackup
    {
        public string path;
        public DateTime atUtc;
        public BackupKind kind;
        public int day;
        public string name;  // given by the player, "" = none
        public Season season;
        public float health; // 0-100
        public List<(string item, int count)> bag;

        /// <summary>The place you were at; the file may not exist.</summary>
        public string PicturePath => Path.ChangeExtension(path, SaveBackups.PictureExtension);
    }

    /// <summary>
    /// Dated copies of one world's save, in a folder of their own, each with a small picture and maybe a name in files
    /// beside it. Of the automatic ones only the newest are kept;
    /// the ones the player made stay until the player deletes them.
    /// </summary>
    public static class SaveBackups
    {
        public const int KeptUpdates = 3;
        public const string PictureExtension = ".jpg", NameExtension = ".txt";
        public static readonly int[] KeepChoices = { 3, 5, 10, int.MaxValue }; // the last: never throw any away
        private const string KeepKey = "le.backup.keep";

        /// <summary>How many automatic backups of each kind a world keeps (apart, so saving a lot does not push out the older ones).</summary>
        public static int Kept
        {
            get => Mathf.Max(1, PlayerPrefs.GetInt(KeepKey, 10));
            set => PlayerPrefs.SetInt(KeepKey, value);
        }

        private const string EverySaveKey = "le.backup.everysave";

        /// <summary>Also back up each time the game saves (off: at the start, every hour, before danger, updates and going back).</summary>
        public static bool EverySave
        {
            get => PlayerPrefs.GetInt(EverySaveKey, 0) == 1;
            set => PlayerPrefs.SetInt(EverySaveKey, value ? 1 : 0);
        }

        private const string Stamp = "yyyyMMdd-HHmmss-fff";

        public static SaveResult Create(SaveStore store, string folder, BackupKind kind)
        {
            var result = store.ReadText(out var text);
            if (result != SaveResult.Ok) return result;
            try
            {
                Directory.CreateDirectory(folder);
                var all = Files(folder);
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
                string picture = WorldPictures.Eye(Path.GetDirectoryName(store.MainPath));
                if (File.Exists(picture)) File.Copy(picture, Path.ChangeExtension(path, PictureExtension), true);
                Prune(folder);
                return SaveResult.Ok;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Backup failed: " + e.Message);
                return SaveResult.Failed;
            }
        }

        /// <summary>Throws away the automatic backups over the limit. A named one counts as the player's and stays.</summary>
        public static void Prune(string folder)
        {
            foreach (var group in Files(folder).Where(b => b.kind != BackupKind.Manual && b.name == "").GroupBy(b => b.kind))
                foreach (var old in group.Skip(group.Key == BackupKind.Update ? KeptUpdates : Kept).ToList()) Delete(old.path);
        }

        /// <summary>The readable backups with all their details, newest first.</summary>
        public static List<SaveBackup> List(string folder)
        {
            var found = new List<SaveBackup>();
            foreach (var file in Files(folder))
            {
                if (SaveStore.ReadFile(file.path, out var data) != SaveResult.Ok) continue;
                var backup = file;
                backup.day = (int)(data.totalHours / 24.0) + 1;
                backup.season = GameClock.SeasonAt(data.totalHours, data.seasonShiftDays);
                backup.health = data.player.health;
                backup.bag = data.player.slots.Where(s => s.stack != null && s.stack.count > 0 && !string.IsNullOrEmpty(s.stack.item))
                    .GroupBy(s => s.stack.item).Select(g => (g.Key, g.Sum(s => s.stack.count))).ToList();
                found.Add(backup);
            }
            return found;
        }

        /// <summary>The backups by their file names alone (quick: no save is read), newest first.</summary>
        public static List<SaveBackup> Files(string folder)
        {
            var found = new List<SaveBackup>();
            if (!Directory.Exists(folder)) return found;
            foreach (string path in Directory.GetFiles(folder, "*." + SaveStore.Extension))
            {
                var name = Regex.Match(Path.GetFileNameWithoutExtension(path), "^(.+)-([a-z]+)$");
                if (!name.Success || !Enum.TryParse(name.Groups[2].Value, true, out BackupKind kind) || !DateTime.TryParseExact(name.Groups[1].Value, Stamp, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)) continue;
                string note = Path.ChangeExtension(path, NameExtension);
                found.Add(new SaveBackup { path = path, atUtc = at, kind = kind, name = File.Exists(note) ? File.ReadAllText(note) : "" });
            }
            return found.OrderByDescending(b => b.atUtc).ToList();
        }

        public static bool Delete(string path)
        {
            try
            {
                File.Delete(path);
                File.Delete(Path.ChangeExtension(path, PictureExtension));
                File.Delete(Path.ChangeExtension(path, NameExtension));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not delete the backup: " + e.Message);
                return false;
            }
        }

        /// <summary>Names a backup; an empty name takes the name off.</summary>
        public static bool Rename(string path, string name)
        {
            string note = Path.ChangeExtension(path, NameExtension);
            try
            {
                if (string.IsNullOrWhiteSpace(name)) File.Delete(note);
                else File.WriteAllText(note, name.Trim());
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not name the backup: " + e.Message);
                return false;
            }
        }

        /// <summary>Disk space the backups take, in bytes.</summary>
        public static long Size(string folder) =>
            Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles().Sum(f => f.Length) : 0;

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
                string source = Path.ChangeExtension(path, PictureExtension);
                byte[] picture = File.Exists(source) ? File.ReadAllBytes(source) : null;
                var kept = Create(store, folder, BackupKind.Restore);
                if (kept != SaveResult.Ok && kept != SaveResult.Missing) return kept;
                result = store.WriteText(text);
                if (result == SaveResult.Ok) WorldPictures.Replace(Path.GetDirectoryName(store.MainPath), picture);
                return result;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Restore failed: " + e.Message);
                return SaveResult.Failed;
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>
    /// Playing another version: each one is downloaded into a folder of its own next to the game that updates itself, which
    /// stays as it is. By default a version also has its own worlds and settings; that is done by giving the copy another
    /// product name, because Unity keeps saves and settings under that name, so it works for versions already published.
    /// </summary>
    public static class GameVersions
    {
        private const string OwnKey = "le.versions.own";
        private const string PinFile = "pinned.txt";      // in a version's folder: it stays that version. Holds the main game's exe
        private const string Company = "GIAMAT13", Product = "Last Ember", Exe = "Last Ember.exe";
        private const string UninstallKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{2C4E0B0D-7F0B-4B0C-9C57-3B1E6A0F15E4}_is1"; // AppId in LastEmber.iss

        private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string Root => Path.Combine(Local, "Last Ember Versions");
        private static string Game => Path.GetDirectoryName(Application.dataPath);
        private static string InstalledExe => Path.Combine(Local, "Programs", "Last Ember", Exe);

        /// <summary>This copy was put here to stay the version it is.</summary>
        public static bool Pinned => AutoUpdate.Supported && File.Exists(Path.Combine(Game, PinFile));

        /// <summary>The installed game was opened instead, and this one is closing.</summary>
        public static bool Leaving { get; private set; }

        public static bool OwnWorlds
        {
            get => PlayerPrefs.GetInt(OwnKey, 1) == 1;
            set { PlayerPrefs.SetInt(OwnKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // ---------- An old game folder, after the game was installed ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void OpenInstalled()
        {
            if (!AutoUpdate.Portable) return;
            string exe = FindInstalled(), chosen = Path.Combine(Game, "portable.txt");
            if (exe == null) return;
            // a portable copy chosen in the installer stays, unless the game was installed after it
            string uninstaller = Path.Combine(Path.GetDirectoryName(exe), "unins000.dat");
            if (File.Exists(chosen) && File.Exists(uninstaller) && File.GetLastWriteTimeUtc(uninstaller) <= File.GetLastWriteTimeUtc(chosen)) return;
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) }); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException) { return; } // play this one
            Leaving = true;
            Application.Quit();
        }

        private static string FindInstalled()
        {
            if (File.Exists(InstalledExe)) return InstalledExe;
            try
            {
                // shortcut: a folder picked by hand with letters outside the console's code page is not found; ask PowerShell if that happens to people
                using var ask = Process.Start(new ProcessStartInfo("reg.exe", $"query \"{UninstallKey}\" /v InstallLocation")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
                string answer = ask.StandardOutput.ReadToEnd();
                int at = answer.IndexOf("REG_SZ", StringComparison.Ordinal);
                if (at < 0) return null;
                string exe = Path.Combine(answer.Substring(at + 6).Trim(), Exe);
                return File.Exists(exe) ? exe : null;
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException || e is IOException || e is ArgumentException) { return null; }
        }

        // ---------- The versions on this computer ----------

        private static string Folder(string tag) => Path.Combine(Root, tag);
        public static bool IsHere(string tag) => File.Exists(Path.Combine(Folder(tag), PinFile));

        /// <summary>The game in an unpacked version: the exe with a data folder of its own (it was once named LastEmber.exe). Null: none.</summary>
        public static string GameIn(string folder) => Directory.GetFiles(folder, "*.exe").FirstOrDefault(exe => Directory.Exists(DataOf(exe)));
        private static string DataOf(string exe) => Path.ChangeExtension(exe, null) + "_Data";

        /// <summary>The name a version keeps its own worlds under. Exactly as long as the game's name, which it is written over; null: it does not fit.</summary>
        public static string OwnName(string tag)
        {
            string version = tag.TrimStart('v'), name = "LE " + version;
            if (name.Length > Product.Length) name = "LE" + version;
            return name.Length > Product.Length ? null : name.PadRight(Product.Length, '_');
        }

        /// <summary>Writes a product name into a build's settings file. False: this is not such a file.</summary>
        public static bool Rename(byte[] settings, string name)
        {
            // Unity writes a text as its length and its letters: the company, and right after it the product
            var mark = new byte[] { (byte)Company.Length, 0, 0, 0 }.Concat(Encoding.ASCII.GetBytes(Company)).Concat(new byte[] { (byte)Product.Length, 0, 0, 0 }).ToArray();
            var letters = Encoding.ASCII.GetBytes(name);
            if (letters.Length != Product.Length) return false;
            for (int i = 0; i + mark.Length + letters.Length <= settings.Length; i++)
            {
                int k = 0;
                while (k < mark.Length && settings[i + k] == mark[k]) k++;
                if (k < mark.Length) continue;
                Array.Copy(letters, 0, settings, i + mark.Length, letters.Length);
                return true;
            }
            return false;
        }

        /// <summary>Unpacks a downloaded version. The pin is written last: without it the folder does not count.</summary>
        public static void Unpack(string zip, string tag)
        {
            string folder = Folder(tag), part = folder + ".part";
            if (Directory.Exists(part)) Directory.Delete(part, true);
            ZipFile.ExtractToDirectory(zip, part);
            if (GameIn(part) == null)
            {
                Directory.Delete(part, true); // half a gigabyte of no use
                throw new InvalidDataException(Exe);
            }
            // Older versions do not know the pin: a folder with this name is what tells them they cannot update themselves.
            Directory.CreateDirectory(Path.Combine(part, ".write-test"));
            File.WriteAllText(Path.Combine(part, "portable.txt"), "Kept by Last Ember, Settings, Game version.");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.Move(part, folder);
            File.WriteAllText(Path.Combine(folder, PinFile), "");
            File.Delete(zip);
        }

        /// <summary>Closes this game and opens that version. False: it could not be made ready.</summary>
        private static bool Play(string tag, bool own)
        {
            string folder = Folder(tag), name = own ? OwnName(tag) : Product;
            try
            {
                string exe = GameIn(folder), settings = Path.Combine(DataOf(exe), "globalgamemanagers");
                var data = File.ReadAllBytes(settings);
                if (name == null || !Rename(data, name)) return false;
                File.WriteAllBytes(settings, data);
                if (!Pinned) File.WriteAllText(Path.Combine(folder, PinFile), Path.Combine(Game, Exe));
                AutoUpdate.QuietOldVersions();
                Open(exe, own ? name : "");
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception || e is InvalidOperationException)
            {
                UnityEngine.Debug.LogWarning("[LastEmber] Could not open version " + tag + ": " + e.Message);
                return false;
            }
        }

        // Waits for this game to close. The first time, a version with its own worlds starts from the settings here, signed
        // out: signed in, the cloud would bring everybody's worlds together again. Every time it is told again which update to
        // skip (it cannot update itself, and would say so at every start).
        private static void Open(string exe, string own)
        {
            var start = new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \"Wait-Process -Id $env:LE_PID -ErrorAction SilentlyContinue; " +
                "$k = 'HKCU:\\Software\\" + Company + "\\'; if ($env:LE_OWN -and !(Test-Path ($k + $env:LE_OWN))) { " +
                "Copy-Item ($k + $env:LE_HERE) ($k + $env:LE_OWN) -Recurse; " +
                "Remove-ItemProperty ($k + $env:LE_OWN) -Name 'cloud.refresh*' -ErrorAction SilentlyContinue }; " +
                "if ($env:LE_OWN) { (Get-Item ($k + $env:LE_HERE)).Property -like '" + AutoUpdate.SkipKey + "_h*' | % { Copy-ItemProperty ($k + $env:LE_HERE) $_ -Destination ($k + $env:LE_OWN) } }; " +
                "Start-Process -FilePath $env:LE_EXE\"")
            { UseShellExecute = false, CreateNoWindow = true };
            start.EnvironmentVariables["LE_PID"] = Process.GetCurrentProcess().Id.ToString();
            start.EnvironmentVariables["LE_OWN"] = own;
            start.EnvironmentVariables["LE_HERE"] = Application.productName;
            start.EnvironmentVariables["LE_EXE"] = exe;
            Process.Start(start);
            Application.Quit();
        }

        private static string MainExe()
        {
            string noted = File.ReadAllText(Path.Combine(Game, PinFile)).Trim();
            return File.Exists(noted) ? noted : FindInstalled();
        }

        // ---------- The window ----------

        private static string wanted; // going back for a world: that version has to open the same worlds as this one

        /// <summary>From the settings: every version there is, to download or to play.</summary>
        public static IEnumerator Choose(RectTransform root, string wantedTag = null)
        {
            wanted = wantedTag;
            var overlay = UIFactory.Rect("GameVersions", root).Stretch();
            UIStyle.ShadeFull(overlay);
            var stage = UIStyle.Stage(overlay);
            void Close() => UnityEngine.Object.Destroy(overlay.gameObject);
            UIStyle.Head(stage, Loc.Get("version.title"), Loc.Format("version.now", Application.version));
            UIStyle.Plain(stage, "Close", Loc.Get("menu.back"), Close, 140f).At(1396f, 48f, 140f, 44f);
            NewsGallery.Create(overlay, Array.Empty<NewsPicture>(), Close); // Esc
            var message = UIStyle.Words(stage, Loc.Get("update.checking"), 18f, UIStyle.Dim);
            message.At(64f, 150f, 720f, 30f);
            var list = UIStyle.Scroll(stage, 64f, 190f, 720f, 650f, 8f);
            UpdateOptions.Fill(UIStyle.Stack(UIStyle.Box("Options", stage, 900f, 180f, 600f, 660f), 6f), root, Close);

            AutoUpdate.Release[] all = null;
            yield return WhatsNew.Ask(found => all = found, true);
            if (!overlay) yield break;
            message.text = all == null ? Loc.Get("update.offline") : "";

            if (Pinned && MainExe() is string main)
                UIStyle.BarkButton(list, "Main", Loc.Get("version.main"), () => Open(main, ""), 420f);

            var tags = WhatsNew.UpTo(all, "9999.0").ToDictionary(r => r.tag_name, r => r);
            var here = Directory.Exists(Root) ? Directory.GetDirectories(Root).Select(Path.GetFileName).Where(IsHere) : Enumerable.Empty<string>();
            foreach (string tag in tags.Keys.Union(here).OrderByDescending(t => t == wanted).ThenByDescending(t => Version.TryParse(t.TrimStart('v'), out var v) ? v : new Version(0, 0)))
            {
                if (tag == "v" + Application.version) continue;
                tags.TryGetValue(tag, out var release);
                var zip = release != null ? AutoUpdate.ZipOf(release) : null;
                if (!IsHere(tag) && zip == null) continue;
                var row = UIStyle.Row(list, 700f, 52f);
                UIStyle.Words(row, Loc.Format("update.version", tag.TrimStart('v')), 21f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft).Size(420f, 52f);
                if (IsHere(tag)) UIStyle.Plain(row, "Play", Loc.Get("version.play"), () => { Close(); Ask(root, tag); }, 260f);
                else UIStyle.Plain(row, "Get", Loc.Format("version.get", zip.size / 1000000), () => { Close(); AutoUpdate.Get(root, release); }, 260f);
            }
        }

        /// <summary>Before another version opens: with one list of worlds for all, an older version may not manage a newer world.</summary>
        public static void Ask(RectTransform root, string tag)
        {
            bool own = OwnWorlds && tag != wanted && OwnName(tag) != null, older = AutoUpdate.IsNewer("v" + Application.version, tag.TrimStart('v'));
            string text = Loc.Format("version.ask", tag.TrimStart('v')) + "\n" + Loc.Get(own ? "version.ask.own" : older ? "version.ask.older" : "version.ask.shared");
            AutoUpdate.Say(root, text, ("version.play", () => { if (!Play(tag, own)) AutoUpdate.Say(root, Loc.Get("version.failed")); }));
        }
    }
}

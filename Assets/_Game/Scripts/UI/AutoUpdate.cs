using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>
    /// From the main menu: if GitHub has a newer release, brings down what changed (see UpdateDownload), closes the game,
    /// puts the new files in and starts it again. "Not now" lets the download go on behind a small button in the corner
    /// and installs it the next time the game opens, or as the game closes if the player chose that. Saves live outside
    /// the game folder.
    /// </summary>
    public class AutoUpdate : MonoBehaviour
    {
        private const string LatestUrl = "https://api.github.com/repos/GIAMAT13/last-ember/releases/latest";
        private const string AssetSuffix = "-windows.zip";
        private const string ListSuffix = "-windows.files.txt";  // what is in the zip, to fetch only what changed
        private const string TriedKey = "le.update.tried";
        private const string PendingKey = "le.update.pending";   // tag|digest|version of a downloaded, not yet installed update
        private const string AttemptsKey = "le.update.attempts";
        private const string SkipKey = "le.update.skip";
        private const string OnQuitKey = "le.update.onquit";
        private const int MaxAttempts = 3; // an update cut off this often is left to be done by hand

        [Serializable] public class Release { public string tag_name; public string body; public string published_at; public Asset[] assets; }
        [Serializable] public class Asset { public string name; public string browser_download_url; public string digest; public string label; public long size; }

        private static AutoUpdate instance;
        private RectTransform root;
        private RectTransform overlay;
        private RectTransform bar;       // the filled part of the progress bar, on the download screen
        private TextMeshProUGUI title;
        private TextMeshProUGUI status;
        private Button badge;            // the corner button, while the download screen is closed
        private readonly List<(Texture2D, string)> pictures = new List<(Texture2D, string)>();
        private Release offered;
        private UpdateDownload download; // not null while the files are coming down
        private string readyTag, readyDigest; // a downloaded update, not yet installed
        private bool busy, installing, skipped;
        private long measured;
        private float measuredAt, speed;

        private static string NewsFolder => Path.Combine(Application.temporaryCachePath, "news");   // also read by the update window
        private static string Zip => Path.Combine(Application.temporaryCachePath, "update.zip");
        private static string Game => Path.GetDirectoryName(Application.dataPath);
        private static string LockFile => Path.Combine(Application.temporaryCachePath, "update.lock");

        public static bool Supported => !Application.isEditor && Application.platform == RuntimePlatform.WindowsPlayer;

        public static bool InstallOnQuit
        {
            get => PlayerPrefs.GetInt(OnQuitKey) == 1;
            set { PlayerPrefs.SetInt(OnQuitKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Every time the menu opens; it looks for an update only the first time.</summary>
        public static void Run(RectTransform root)
        {
            if (!Supported) return;
            bool first = !instance;
            var update = Host(root);
            if (first) update.StartCoroutine(update.Check(false));
        }

        /// <summary>The button in the settings: says what it found, and offers a version that was skipped again.</summary>
        public static void CheckNow(RectTransform root)
        {
            if (!Supported) return;
            var update = Host(root);
            if (update.download != null || update.readyTag != null) update.Reopen();
            else if (!update.busy) update.StartCoroutine(update.Check(true));
        }

        private static AutoUpdate Host(RectTransform root)
        {
            if (!instance)
            {
                var host = new GameObject("AutoUpdate"); // its own object, so a download outlives the menu
                DontDestroyOnLoad(host);
                instance = host.AddComponent<AutoUpdate>();
            }
            instance.root = root;
            return instance;
        }

        /// <summary>True when a tag like "v0.3.0" is a later version than the running one.</summary>
        public static bool IsNewer(string tag, string current) =>
            Version.TryParse(tag?.TrimStart('v'), out var latest) && Version.TryParse(current, out var mine) && latest > mine;

        private IEnumerator Check(bool asked)
        {
            busy = true;
            yield return Look(asked);
            busy = false;
        }

        private IEnumerator Look(bool asked)
        {
            // an update from an earlier run is still waiting for the game to close: never start a second one
            if (UpdaterRunning())
            {
                Message(Loc.Get("update.waiting"), ("menu.quit", Application.Quit), ("menu.back", Hide));
                yield break;
            }

            // The zip is deleted only after a finished update. Still here: it was put off, or the computer went off in
            // the middle. Either way it goes in now, with or without a network. It may hold only the changed files, so it
            // fits only the version it was fetched for (or the new one, when the swap was cut off half way).
            var pending = PlayerPrefs.GetString(PendingKey).Split('|');
            bool gaveUp = File.Exists(Zip + ".failed") || PlayerPrefs.GetInt(AttemptsKey) >= MaxAttempts;
            if (!gaveUp && pending.Length == 3 && (pending[2] == Application.version || pending[0] == "v" + Application.version)
                && File.Exists(Zip) && Matches(Zip, pending[1]) && CanWrite(Game))
            {
                readyTag = pending[0];
                readyDigest = pending[1];
                Message("");
                yield return Apply();
                yield break;
            }
            if (gaveUp) { File.Delete(Zip); File.Delete(Zip + ".failed"); }
            PlayerPrefs.DeleteKey(PendingKey);
            PlayerPrefs.DeleteKey(AttemptsKey);

            if (asked) Message(Loc.Get("update.checking"), ("menu.back", Hide));
            Release release = null;
            using (var request = UnityWebRequest.Get(LatestUrl))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                    release = JsonUtility.FromJson<Release>(request.downloadHandler.text);
            }
            if (release == null) // offline: play as usual
            {
                if (asked) Message(Loc.Get("update.offline"), ("menu.back", Hide));
                yield break;
            }

            var asset = release.assets?.FirstOrDefault(a => a.name.EndsWith(AssetSuffix));
            if (!IsNewer(release.tag_name, Application.version) || asset == null || string.IsNullOrEmpty(asset.digest))
            {
                if (asked) Message(string.Format(Loc.Get("update.newest"), Application.version), ("menu.back", Hide));
                yield break;
            }
            if (!asked && PlayerPrefs.GetString(SkipKey) == release.tag_name) yield break;

            // Already tried this one and still old, or the folder is read-only: don't loop, ask to do it by hand.
            if (!CanWrite(Game) || !asked && PlayerPrefs.GetString(TriedKey) == release.tag_name)
            {
                Message(string.Format(Loc.Get("update.failed"), release.tag_name), ("menu.back", Hide));
                yield break;
            }

            // a connection paid by the amount: ask first
            var metered = Task.Run(Metered);
            while (!metered.IsCompleted) yield return null;
            if (metered.Result)
            {
                bool yes = false;
                Message(string.Format(Loc.Get("update.metered"), release.tag_name.TrimStart('v'), asset.size / 1000000),
                    ("update.download", () => { yes = true; Hide(); }), ("update.skip", Hide));
                while (overlay) yield return null;
                if (!yes) yield break;
            }
            else Hide();
            PlayerPrefs.DeleteKey(SkipKey);
            yield return Bring(release, asset, asked || !InstallOnQuit);
        }

        private IEnumerator Bring(Release release, Asset asset, bool show)
        {
            string zip = Zip, game = Game, url = asset.browser_download_url; // not to be asked for off the main thread
            string blocks = Path.Combine(Application.temporaryCachePath, "update-blocks", release.tag_name);
            UpdateDownload New() => new UpdateDownload((from, to) => UpdateDownload.Http(url, from, to), asset.size, blocks);

            offered = release;
            skipped = false;
            measured = 0;
            speed = 0f;
            measuredAt = Time.unscaledTime;
            download = New();
            pictures.Clear();
            if (show) ShowDownload();

            // the new version's pictures and notes, to look at here and in the update window after the game closes
            if (Directory.Exists(NewsFolder)) Directory.Delete(NewsFolder, true);
            Directory.CreateDirectory(NewsFolder);
            File.WriteAllText(Path.Combine(NewsFolder, "notes.txt"), WhatsNew.ToPlain(release.body).Replace("\n", "\r\n"));
            yield return WhatsNew.Fetch(WhatsNew.PictureAssets(release.assets), pictures, NewsFolder);
            if (overlay) ShowDownload(); // again, now with the pictures

            string list = null;
            var listed = release.assets.FirstOrDefault(a => a.name.EndsWith(ListSuffix));
            if (listed != null)
                using (var request = UnityWebRequest.Get(listed.browser_download_url))
                {
                    request.timeout = 30;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success && Matches(request.downloadHandler.data, listed.digest))
                        list = request.downloadHandler.text;
                }

            Task<string> task;
            Exception error;
            while (true)
            {
                var job = download;
                string files = list;
                task = Task.Run(() =>
                {
                    job.Run(zip, asset.digest, game, files);
                    return UpdateDownload.Sha256(zip);
                });
                while (!task.IsCompleted) yield return null;
                error = task.Exception?.GetBaseException();
                if (!(error is InvalidDataException) || list == null) break;
                list = null; // the list does not fit the zip: take all of it
                download = New();
            }
            download = null;

            if (skipped)
            {
                if (Directory.Exists(blocks)) Directory.Delete(blocks, true);
                File.Delete(zip);
                yield break;
            }
            if (error != null)
            {
                UnityEngine.Debug.LogWarning("[LastEmber] Update download failed: " + error.Message);
                if (error is NoRoomException full) Message(string.Format(Loc.Get("update.space"), full.Megabytes), ("menu.back", Hide));
                else if (!overlay) yield break;
                // what came down is kept: the next launch goes on from there
                else if (error is IOException || error is WebException) Message(Loc.Get("update.stopped"), ("menu.back", Hide));
                else Message(string.Format(Loc.Get("update.failed"), release.tag_name), ("menu.back", Hide));
                yield break;
            }

            readyTag = release.tag_name;
            readyDigest = "sha256:" + task.Result;
            File.Delete(zip + ".failed");
            PlayerPrefs.SetString(PendingKey, $"{readyTag}|{readyDigest}|{Application.version}");
            PlayerPrefs.Save();
            if (!overlay) yield break; // the corner button says it is ready
            if (InstallOnQuit) ShowReady();
            else yield return Apply();
        }

        private bool StartUpdater(bool reopen)
        {
            PlayerPrefs.SetString(TriedKey, readyTag);
            PlayerPrefs.SetString(PendingKey, $"{readyTag}|{readyDigest}|{Application.version}"); // kept until the zip is gone
            PlayerPrefs.SetInt(AttemptsKey, PlayerPrefs.GetInt(AttemptsKey) + 1);
            PlayerPrefs.Save();
            try { Install(Zip, Game, reopen); }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[LastEmber] Update failed: " + e.Message);
                return false;
            }
            installing = true;
            return true;
        }

        // needs a screen to be up: its choices go away and it says what happens
        private IEnumerator Apply()
        {
            if (!StartUpdater(true))
            {
                Message(string.Format(Loc.Get("update.failed"), readyTag), ("menu.back", Hide));
                readyTag = null;
                yield break;
            }
            // the update runs from here on: no way back, and the window with the bar is up before the game closes
            foreach (var button in overlay.GetComponentsInChildren<Button>())
                if (button.name == "Choice") Destroy(button.gameObject);
            var hint = overlay.Find("UpdateFrame/Hint");
            if (hint) Destroy(hint.gameObject);
            status.text = Loc.Get("update.installing");
            yield return new WaitForSecondsRealtime(2.5f);
            Application.Quit();
        }

        private void OnApplicationQuit()
        {
            if (download != null) download.Cancelled = true; // what came down is kept for the next launch
            if (readyTag != null && InstallOnQuit && !installing) StartUpdater(false);
        }

        private void Update()
        {
            if (download != null && Time.unscaledTime - measuredAt >= 1f)
            {
                long got = download.Received;
                float rate = Mathf.Max(0f, got - measured) / (Time.unscaledTime - measuredAt);
                speed = speed > 0f ? Mathf.Lerp(speed, rate, 0.3f) : rate;
                measured = got;
                measuredAt = Time.unscaledTime;
            }
            if (download != null && overlay && bar) Progress();

            bool wanted = root && !overlay && !installing && (download != null || readyTag != null);
            if (wanted && !badge)
            {
                badge = UIFactory.Button("UpdateBadge", root, "", Reopen, 260f, 46f, 20f);
                badge.GetComponent<RectTransform>().Anchor(Vector2.one, Vector2.one, Vector2.one, new Vector2(-30f, -30f), new Vector2(260f, 46f));
            }
            if (!badge) return;
            badge.gameObject.SetActive(wanted);
            if (wanted) badge.SetLabel(download != null
                ? string.Format(Loc.Get("update.badge"), Mathf.FloorToInt(download.Fraction * 100f))
                : Loc.Get("update.badge.ready"));
        }

        private void Progress()
        {
            float done = download.Fraction;
            title.text = string.Format(Loc.Get("update.downloading"), offered.tag_name.TrimStart('v'), Mathf.FloorToInt(done * 100f));
            bar.anchorMax = new Vector2(done, 1f);
            if (download.Size == 0) { status.text = Loc.Get("update.preparing"); return; }
            float total = download.Size / 1e6f;
            float left = speed > 0f ? download.Size * (1f - done) / speed : 0f;
            status.text = string.Format(Loc.Get("update.progress"), (done * total).ToString("0"), total.ToString("0"), (speed / 1e6f).ToString("0.0"),
                left < 90f ? string.Format(Loc.Get("update.seconds"), Mathf.CeilToInt(left)) : string.Format(Loc.Get("update.minutes"), Mathf.CeilToInt(left / 60f)));
        }

        private void Reopen()
        {
            if (download != null) ShowDownload();
            else if (readyTag != null) ShowReady();
        }

        private void Hide()
        {
            if (installing) return;
            if (overlay) Destroy(overlay.gameObject);
            overlay = null;
        }

        private void SkipVersion()
        {
            PlayerPrefs.SetString(SkipKey, readyTag ?? offered.tag_name);
            PlayerPrefs.DeleteKey(PendingKey);
            PlayerPrefs.Save();
            if (download != null) { skipped = true; download.Cancelled = true; }
            if (readyTag != null) File.Delete(Zip);
            readyTag = null;
            Hide();
        }

        private RectTransform Frame(Vector2 size, string heading)
        {
            if (overlay) Destroy(overlay.gameObject);
            overlay = UIFactory.Rect("UpdateOverlay", root).Stretch();
            var shade = UIFactory.Image("Shade", overlay, new Color(0f, 0f, 0f, 0.85f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            bar = null;
            return UIFactory.Panel("UpdateFrame", overlay, size, heading);
        }

        private static void Choice(RectTransform frame, string key, Action click, float x) =>
            WhatsNew.Place(UIFactory.Button("Choice", frame, Loc.Get(key), click, 250f, 56f, 22f), 0.5f, x, 30f, 250f);

        private void Message(string text, params (string key, Action click)[] choices)
        {
            var frame = Frame(new Vector2(850f, 360f), Loc.Get("update.title"));
            status = UIFactory.Text("Status", frame, text, 22f, UIFactory.Ink);
            status.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-80f, 140f));
            for (int i = 0; i < choices.Length; i++) Choice(frame, choices[i].key, choices[i].click, (i - (choices.Length - 1) / 2f) * 265f);
            NewsGallery.Create(frame, Array.Empty<(Texture2D, string)>(), Hide); // Esc
        }

        private void ShowReady() =>
            Message(string.Format(Loc.Get("update.ready"), readyTag.TrimStart('v')) + (InstallOnQuit ? "\n" + Loc.Get("update.hint.quit") : ""),
                ("update.install", () => StartCoroutine(Apply())), ("update.skip", Hide), ("update.skipversion", SkipVersion));

        /// <summary>The download screen: progress in the title and under the new version's pictures and notes.</summary>
        private void ShowDownload()
        {
            var frame = Frame(WhatsNew.PanelSize(pictures.Count), "");
            title = frame.Find("Title").GetComponent<TextMeshProUGUI>();
            WhatsNew.Fill(frame, new[] { offered }, pictures, Hide);

            var track = UIFactory.Image("Track", frame, UIFactory.SlotBg);
            track.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 148f), new Vector2(-80f, 10f));
            bar = UIFactory.Image("Fill", track.transform, UIFactory.Ember).rectTransform;
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(0f, 1f);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            status = UIFactory.Text("Status", frame, "", 19f, UIFactory.Ink);
            status.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(-60f, 24f));
            var hint = UIFactory.Text("Hint", frame, Loc.Get(InstallOnQuit ? "update.hint.quit" : "update.hint"), 18f, UIFactory.InkDim);
            hint.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(-60f, 24f));
            Choice(frame, "update.skip", Hide, -140f);
            Choice(frame, "update.skipversion", SkipVersion, 140f);
            Progress();
        }

        // the updater holds this file for as long as it works; a crash or a power cut lets go of it by itself
        private static bool UpdaterRunning()
        {
            try { using (File.Open(LockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) return false; }
            catch (IOException) { return true; }
        }

        private static bool Matches(string file, string digest) =>
            string.Equals("sha256:" + UpdateDownload.Sha256(file), digest, StringComparison.OrdinalIgnoreCase);

        private static bool Matches(byte[] data, string digest)
        {
            using var sha = SHA256.Create();
            return string.Equals("sha256:" + BitConverter.ToString(sha.ComputeHash(data)).Replace("-", ""), digest, StringComparison.OrdinalIgnoreCase);
        }

        private static bool Metered()
        {
            try
            {
                var start = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -Command \"[void][Windows.Networking.Connectivity.NetworkInformation,Windows,ContentType=WindowsRuntime]; " +
                    "$p = [Windows.Networking.Connectivity.NetworkInformation]::GetInternetConnectionProfile(); if ($p) { $p.GetConnectionCost().NetworkCostType }\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using var process = Process.Start(start);
                if (!process.WaitForExit(10000)) return false;
                string cost = process.StandardOutput.ReadToEnd().Trim();
                return cost == "Fixed" || cost == "Variable";
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is IOException || e is InvalidOperationException) { return false; }
        }

        /// <summary>
        /// A hidden PowerShell takes over: it shows a small window with a progress bar, waits for the game to close,
        /// unpacks aside, swaps the files by renaming (all or nothing), restarts (unless told not to), and keeps the window until the new game is on screen. Closing the
        /// window lets the update finish in the background and leaves the game closed.
        /// </summary>
        private static void Install(string zip, string game, bool reopen)
        {
            var start = new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; " +
                // one updater at a time
                "try { $lock = [IO.File]::Open($env:LE_LOCK, 'OpenOrCreate', 'ReadWrite', 'None') } catch { exit }; " +
                "$pics = @(Get-ChildItem $env:LE_NEWS -Filter 'news-*' -ErrorAction SilentlyContinue | Sort-Object Name); " +
                "$notes = Get-Content (Join-Path $env:LE_NEWS 'notes.txt') -Raw -Encoding UTF8 -ErrorAction SilentlyContinue; " +
                "$caps = @(Get-Content (Join-Path $env:LE_NEWS 'captions.txt') -Encoding UTF8 -ErrorAction SilentlyContinue); $v = @{ i = 0; tick = 0 }; " +
                "$w = 460; if ($pics -or $notes) { $w = 640 }; $script:y = 12; " +
                "$f = New-Object Windows.Forms.Form -Property @{Text='Last Ember'; TopMost=$true; MaximizeBox=$false; FormBorderStyle='FixedDialog'; Font='Segoe UI, 11'; BackColor='#17130f'; ForeColor='#ece0cc'}; " +
                "function Add-Part($part, $h) { $part.SetBounds(20, $script:y, $w - 40, $h); $f.Controls.Add($part); $script:y += $h + 10 }; " +
                // what is new, to look at while waiting
                "if ($pics) { $p = New-Object Windows.Forms.PictureBox -Property @{SizeMode='Zoom'}; Add-Part $p 300; " +
                // under the picture: its caption and a dot for each, between the arrows
                "$d = New-Object Windows.Forms.Label -Property @{TextAlign='MiddleCenter'}; $d.SetBounds(66, $script:y, $w - 132, 46); $f.Controls.Add($d); " +
                "function Show-Picture($step) { $v.i = ($v.i + $step + $pics.Count) % $pics.Count; $v.tick = 0; $p.ImageLocation = $pics[$v.i].FullName; " +
                "$dots = ''; if ($pics.Count -gt 1) { $dots = (0..($pics.Count - 1) | ForEach-Object { if ($_ -eq $v.i) { [char]0x25CF } else { [char]0x25CB } }) -join ' ' }; " +
                "$d.Text = [string]$caps[$v.i] + [char]10 + $dots }; " +
                "if ($pics.Count -gt 1) { $back = New-Object Windows.Forms.Button -Property @{Text='<'; FlatStyle='Flat'}; $back.SetBounds(20, $script:y, 40, 46); $back.Add_Click({ Show-Picture -1 }); " +
                "$next = New-Object Windows.Forms.Button -Property @{Text='>'; FlatStyle='Flat'}; $next.SetBounds($w - 60, $script:y, 40, 46); $next.Add_Click({ Show-Picture 1 }); $f.Controls.AddRange(@($back, $next)) }; " +
                "$script:y += 56; Show-Picture 0 }; " +
                "if ($notes) { $t = New-Object Windows.Forms.TextBox -Property @{Multiline=$true; ReadOnly=$true; ScrollBars='Vertical'; TabStop=$false; Text=$notes; BorderStyle='None'; BackColor='#221c16'; ForeColor='#ece0cc'}; Add-Part $t 100 }; " +
                "$l = New-Object Windows.Forms.Label -Property @{Text=$env:LE_TEXT; TextAlign='MiddleCenter'}; Add-Part $l 40; " +
                "$b = New-Object Windows.Forms.ProgressBar -Property @{Style='Continuous'; BackColor='#2d251d'; ForeColor='#ff9a47'}; Add-Part $b 24; " +
                "$c = New-Object Windows.Forms.Button -Property @{Text=$env:LE_CLOSE; FlatStyle='Flat'}; Add-Part $c 32; " +
                "$f.ClientSize = New-Object Drawing.Size $w, $script:y; $f.StartPosition = 'CenterScreen'; " +
                "$c.Add_Click({ $f.Close() }); $f.Show(); " +
                // the work runs aside, so the window always answers
                "$s = [hashtable]::Synchronized(@{ Percent = 0; Waiting = $false }); " +
                "$work = [PowerShell]::Create().AddScript({ param($s) " +
                "Wait-Process -Id $env:LE_PID -ErrorAction SilentlyContinue; $s.Percent = 5; " +
                "try { $new = Join-Path $env:LE_DIR '.update'; " +
                "if (Test-Path -LiteralPath $new) { Remove-Item -LiteralPath $new -Recurse -Force }; [void][IO.Directory]::CreateDirectory($new); " +
                // by full path: another tar on the PATH (Git's) cannot read a zip. One line comes out for each file
                "$tar = Join-Path $env:SystemRoot 'System32\\tar.exe'; " +
                "$n = [Math]::Max(1, @(& $tar -tf $env:LE_ZIP).Count); $i = 0; " +
                "& $tar -xvf $env:LE_ZIP -C $new 2>&1 | ForEach-Object { $i++; $s.Percent = [Math]::Min(60, [int](5 + 55 * $i / $n)) }; " +
                "if ($LASTEXITCODE -ne 0) { throw 'unpack' }; " +
                // really on the disk before they replace anything, so a power cut cannot leave empty files
                "$files = @(Get-ChildItem -LiteralPath $new -Recurse -File -Force); $i = 0; " +
                "foreach ($file in $files) { $h = [IO.File]::Open($file.FullName, 'Open', 'ReadWrite'); $h.Flush($true); $h.Close(); $i++; $s.Percent = [int](60 + 30 * $i / $files.Count) }; " +
                // the game may have been opened again meanwhile
                "while (Get-Process | Where-Object { $_.Path -eq $env:LE_EXE }) { $s.Waiting = $true; Start-Sleep -Milliseconds 500 }; $s.Waiting = $false; " +
                // renames on one disk take a moment; if any file is held, everything goes back
                "$done = New-Object Collections.ArrayList; " +
                "try { foreach ($file in $files) { $to = Join-Path $env:LE_DIR $file.FullName.Substring($new.Length + 1); " +
                "[void][IO.Directory]::CreateDirectory((Split-Path $to)); [IO.File]::Delete($to + '.old'); [void]$done.Add($to); " +
                "if ([IO.File]::Exists($to)) { [IO.File]::Move($to, $to + '.old') }; [IO.File]::Move($file.FullName, $to) } } " +
                "catch { foreach ($to in $done) { if ([IO.File]::Exists($to + '.old')) { [IO.File]::Delete($to); [IO.File]::Move($to + '.old', $to) } }; throw }; " +
                "foreach ($to in $done) { try { [IO.File]::Delete($to + '.old') } catch {} }; " +
                "Remove-Item -LiteralPath $new -Recurse -Force; " +
                // last: a zip that is still there means the update did not finish
                "[IO.File]::Delete($env:LE_ZIP) } " +
                "catch { [IO.File]::WriteAllText($env:LE_ZIP + '.failed', [string]$_); Remove-Item -LiteralPath (Join-Path $env:LE_DIR '.update') -Recurse -Force -ErrorAction SilentlyContinue } " +
                "}).AddArgument($s); $run = $work.BeginInvoke(); " +
                "while (!$run.IsCompleted) { if (!$f.IsDisposed) { $b.Value = $s.Percent; " +
                "if ($s.Waiting) { $l.Text = $env:LE_WAIT; $f.TopMost = $false } else { $l.Text = $env:LE_TEXT + '  ' + $s.Percent + '%' }; " +
                "if ($pics.Count -gt 1 -and ++$v.tick -ge 50) { Show-Picture 1 } }; " +
                "[Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 100 }; " +
                // let go before the new game starts, or it would think an update is still running
                "$lock.Close(); " +
                "if (!$f.IsDisposed) { if ($env:LE_OPEN) { $b.Value = 96; $g = Start-Process -FilePath $env:LE_EXE -PassThru; " +
                "for ($t = 0; $t -lt 300 -and !$g.HasExited -and $g.MainWindowHandle -eq 0; $t++) { Start-Sleep -Milliseconds 100; $g.Refresh(); [Windows.Forms.Application]::DoEvents() } }; " +
                "$b.Value = 100; $l.Text = $env:LE_TEXT; Start-Sleep 1; $f.Close() }\"")
            { UseShellExecute = false, CreateNoWindow = true };
            // Paths go in as variables so spaces, quotes or Hebrew user names can't break the command.
            start.EnvironmentVariables["LE_TEXT"] = Loc.Get("update.installing");
            start.EnvironmentVariables["LE_NEWS"] = NewsFolder;
            start.EnvironmentVariables["LE_CLOSE"] = Loc.Get("update.background");
            start.EnvironmentVariables["LE_PID"] = Process.GetCurrentProcess().Id.ToString();
            start.EnvironmentVariables["LE_ZIP"] = zip;
            start.EnvironmentVariables["LE_LOCK"] = LockFile;
            start.EnvironmentVariables["LE_WAIT"] = Loc.Get("update.waiting");
            start.EnvironmentVariables["LE_DIR"] = game;
            start.EnvironmentVariables["LE_EXE"] = Path.Combine(game, Application.productName + ".exe");
            start.EnvironmentVariables["LE_OPEN"] = reopen ? "1" : "";
            Process.Start(start);
        }

        private static bool CanWrite(string folder)
        {
            try
            {
                string probe = Path.Combine(folder, ".write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }
    }
}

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
        public const string SkipKey = "le.update.skip";
        private const string PreviousKey = "le.update.previous"; // the version before the last update
        private const string StayKey = "le.update.portable";    // chose to stay with a game folder, do not ask again
        private const string QuietKey = "le.update.quiet";     // SkipKey was set only for an older version, see QuietOldVersions
        private const string ReleaseUrl = "https://api.github.com/repos/GIAMAT13/last-ember/releases/tags/v";
        private const string SetupSuffix = "-windows-setup.exe";
        private const string Site = "https://lastember.giamat13.com/";
        private const float ReadyVolume = 0.5f;
        private const int MaxAttempts = 3; // an update cut off this often is left to be done by hand

        [Serializable] public class Release { public string tag_name; public string body; public string published_at; public Asset[] assets; }
        [Serializable] public class Asset { public string name; public string browser_download_url; public string digest; public string label; public long size; [NonSerialized] public string video; }

        private static AutoUpdate instance;
        private RectTransform root;
        private RectTransform overlay;
        private RectTransform bar;       // the filled part of the progress bar, on the download screen
        private TextMeshProUGUI title;
        private TextMeshProUGUI status;
        private Button badge;            // the corner button, while the download screen is closed
        private readonly List<NewsPicture> pictures = new List<NewsPicture>();
        private Release offered;
        private UpdateDownload download; // not null while the files are coming down
        private string readyTag, readyDigest; // a downloaded update, not yet installed
        private bool busy, installing, skipped;
        private bool goingBack, moving, keeping; // the download is an older version, the installer, or a version to keep next to this one
        private string waitingTag;       // a newer version that waits for the hours the player chose
        private bool goNow;
        private long measured;
        private float measuredAt, speed;

        private static string NewsFolder => Path.Combine(Application.temporaryCachePath, "news");   // also read by the update window
        private static string Zip => Path.Combine(Application.temporaryCachePath, "update.zip");
        private static string Game => Path.GetDirectoryName(Application.dataPath);
        private static string LockFile => Path.Combine(Application.temporaryCachePath, "update.lock");

        public static bool Supported => !Application.isEditor && Application.platform == RuntimePlatform.WindowsPlayer;

        /// <summary>A game folder that no installer put there. The itch app looks after its own.</summary>
        public static bool Portable => Supported && !GameVersions.Pinned && !File.Exists(Path.Combine(Game, "unins000.exe")) && !Directory.Exists(Path.Combine(Game, ".itch"));

        private static string Installed => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Last Ember");

        /// <summary>Every time the menu opens; it looks for an update only the first time.</summary>
        public static void Run(RectTransform root)
        {
            if (!Supported || GameVersions.Leaving) return;
            // set for an older version that ran in between; here updates are welcome again
            if (PlayerPrefs.HasKey(QuietKey) && !GameVersions.Pinned)
            {
                if (PlayerPrefs.GetString(SkipKey) == PlayerPrefs.GetString(QuietKey)) PlayerPrefs.DeleteKey(SkipKey);
                PlayerPrefs.DeleteKey(QuietKey);
            }
            if (GameVersions.Pinned) return;
            bool first = !instance;
            var update = Host(root);
            if (first) update.StartCoroutine(update.Check(false));
        }

        /// <summary>The button in the settings: says what it found, and offers a version that was skipped again.</summary>
        public static void CheckNow(RectTransform root)
        {
            if (!Supported) return;
            var update = Host(root);
            if (update.download != null || update.readyTag != null || update.waitingTag != null) update.Reopen();
            else if (!update.busy) update.StartCoroutine(update.Check(true));
        }

        /// <summary>Versions from before the version list would offer the update again at every start: they skip the newest one known now.</summary>
        public static void QuietOldVersions()
        {
            var newest = WhatsNew.UpTo(WhatsNew.Cached(), "9999.0").FirstOrDefault();
            if (newest == null || PlayerPrefs.GetString(SkipKey) == newest.tag_name) return;
            PlayerPrefs.SetString(SkipKey, newest.tag_name);
            PlayerPrefs.SetString(QuietKey, newest.tag_name);
            PlayerPrefs.Save();
        }

        /// <summary>From the settings: every version of the game, to download and play next to this one.</summary>
        public static void ChooseVersion(RectTransform root, string wanted = null)
        {
            var update = Host(root);
            if (update.download != null || update.readyTag != null) update.Reopen();
            else update.StartCoroutine(GameVersions.Choose(root, wanted));
        }

        public static void Close() { if (instance) instance.Hide(); }

        public static void Say(RectTransform root, string text, params (string key, Action click)[] choices)
        {
            var update = Host(root);
            update.Message("version.title", text, choices.Append(("menu.back", update.Hide)).ToArray());
        }

        /// <summary>Downloads a version into a folder of its own.</summary>
        public static void Get(RectTransform root, Release release)
        {
            var update = Host(root);
            if (update.download != null || update.readyTag != null) update.Reopen();
            else update.StartCoroutine(update.Keep(release, ZipOf(release)));
        }

        private IEnumerator Keep(Release release, Asset asset)
        {
            string file = Path.Combine(Application.temporaryCachePath, "version.zip"), game = Game, url = asset.browser_download_url, tag = release.tag_name;
            string blocks = Path.Combine(Application.temporaryCachePath, "update-blocks", "keep-" + tag);
            keeping = true;
            Begin(release, new UpdateDownload((from, to) => UpdateDownload.Http(url, from, to), asset.size, blocks));
            ShowDownload();
            var job = download;
            var task = Task.Run(() => { job.Run(file, asset.digest, game, null); GameVersions.Unpack(file, tag); });
            while (!task.IsCompleted) yield return null;
            download = null;
            keeping = false;
            if (skipped)
            {
                if (Directory.Exists(blocks)) Directory.Delete(blocks, true);
                yield break;
            }
            var error = task.Exception?.GetBaseException();
            if (error != null) UnityEngine.Debug.LogWarning("[LastEmber] Getting version " + tag + " failed: " + error.Message);
            if (!root) yield break; // in a world: it is in the list the next time
            if (error == null) GameVersions.Ask(root, tag);
            else Message(error is NoRoomException full ? Loc.Format("update.space", full.Megabytes) : Loc.Get(error is IOException || error is WebException ? "version.stopped" : "version.failed"), ("menu.back", Hide));
        }

        /// <summary>From the settings: brings the version before this one, after asking.</summary>
        public static void GoBack(RectTransform root)
        {
            if (!Supported) return;
            var update = Host(root);
            if (update.download != null || update.readyTag != null) update.Reopen();
            else if (!update.busy || update.waitingTag != null) update.StartCoroutine(update.Return());
        }

        /// <summary>From the settings: offers to turn this game folder into an installed game.</summary>
        public static void OfferInstalled(RectTransform root)
        {
            var update = Host(root);
            if (update.download != null || update.readyTag != null) update.Reopen();
            else update.StartCoroutine(update.Offer(true));
        }

        /// <summary>A friend's world runs in another version: says who has to update, with a button for it.</summary>
        public static void OtherVersion(RectTransform root, string theirs)
        {
            var update = Host(root);
            if (update.installing) return;
            if (!IsNewer(theirs, Application.version))
            {
                // a friend's older game: this one can go back to it
                if (Supported && IsNewer("v" + Application.version, theirs))
                    update.Message(Loc.Format("coop.version.older", Application.version, theirs),
                        ("coop.version.back", () => { update.Hide(); ChooseVersion(root, "v" + theirs); }), ("menu.back", update.Hide));
                else update.Message(Loc.Format("coop.version.older", Application.version, theirs), ("menu.back", update.Hide));
            }
            else
                update.Message(Loc.Format("coop.version.newer", theirs, Application.version),
                    ("update.now", () => { if (Supported) CheckNow(root); else { update.Hide(); Application.OpenURL(Site); } }), ("menu.back", update.Hide));
        }

        private static AutoUpdate Host(RectTransform root)
        {
            if (!instance)
            {
                var host = new GameObject("AutoUpdate"); // its own object, so a download outlives the menu
                DontDestroyOnLoad(host);
                UpdateDownload.Limit = UpdateOptions.Speed * 1000;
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
            if (!asked && !overlay && download == null && readyTag == null && !keeping && Portable && !PlayerPrefs.HasKey(StayKey)
                && !File.Exists(Path.Combine(Game, "portable.txt")) && !Directory.Exists(Installed)) // the installer's portable copy was a choice
                yield return Offer(false);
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
            if (File.Exists(Zip + ".failed")) UnityEngine.Debug.LogWarning("[LastEmber] Update install failed: " + File.ReadAllText(Zip + ".failed"));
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
            bool show = asked || !UpdateOptions.InstallOnQuit;
            if (!asked && !UpdateOptions.MayDownloadNow)
            {
                goNow = false;
                waitingTag = release.tag_name;
                while (!goNow && !UpdateOptions.MayDownloadNow) yield return null;
                waitingTag = null;
                if (download != null || readyTag != null) yield break; // went back to an older version meanwhile
                show = goNow; // by itself it stays in the corner: the player may be in the middle of something
            }
            yield return Bring(release, asset, show);
        }

        private IEnumerator Return()
        {
            Message(Loc.Get("update.checking"), ("menu.back", Hide));
            Release[] all = null;
            yield return WhatsNew.Ask(found => all = found, false);
            if (!overlay) yield break;
            var release = Previous(all, Application.version, PlayerPrefs.GetString(PreviousKey));
            if (release == null || !CanWrite(Game))
            {
                Message(Loc.Get("update.back.none"), ("menu.back", Hide));
                yield break;
            }
            Message(Loc.Format("update.back.ask", release.tag_name.TrimStart('v'), Application.version), ("update.back.yes", () =>
            {
                goingBack = true;
                PlayerPrefs.SetString(SkipKey, "v" + Application.version); // or it would come right back
                StartCoroutine(Bring(release, ZipOf(release), true));
            }), ("update.cancel", Hide));
        }

        public static Asset ZipOf(Release release) =>
            release.assets?.FirstOrDefault(a => a.name.EndsWith(AssetSuffix) && !string.IsNullOrEmpty(a.digest));

        /// <summary>The release to go back to: the version that was here before, or else the newest older one.</summary>
        public static Release Previous(Release[] all, string current, string before)
        {
            var older = WhatsNew.UpTo(all, current).Where(r => IsNewer("v" + current, r.tag_name.TrimStart('v')) && ZipOf(r) != null).ToList();
            return older.FirstOrDefault(r => r.tag_name == "v" + before) ?? older.FirstOrDefault();
        }

        private IEnumerator Offer(bool asked)
        {
            if (asked) Message(Loc.Get("update.checking"), ("menu.back", Hide));
            Release release = null;
            using (var request = UnityWebRequest.Get(ReleaseUrl + Application.version))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) release = JsonUtility.FromJson<Release>(request.downloadHandler.text);
            }
            var setup = release?.assets?.FirstOrDefault(a => a.name.EndsWith(SetupSuffix) && !string.IsNullOrEmpty(a.digest));
            if (asked && !overlay) yield break;
            if (setup == null)
            {
                if (asked) Message(Loc.Get("update.offline"), ("menu.back", Hide));
                yield break;
            }
            while (!asked && root && (overlay || WhatsNew.Busy || root.Find("NewsOverlay"))) yield return null; // what is new comes first
            if (!root) yield break;
            Message(Loc.Format("update.move.ask", setup.size / 1000000), ("update.move.yes", () => StartCoroutine(Move(release, setup))),
                ("update.move.no", () => { PlayerPrefs.SetInt(StayKey, 1); PlayerPrefs.Save(); Hide(); }));
        }

        private IEnumerator Move(Release release, Asset setup)
        {
            string file = Path.Combine(Application.temporaryCachePath, "setup.exe"), game = Game, url = setup.browser_download_url;
            string blocks = Path.Combine(Application.temporaryCachePath, "update-blocks", "setup-" + release.tag_name);
            moving = true;
            Begin(release, new UpdateDownload((from, to) => UpdateDownload.Http(url, from, to), setup.size, blocks));
            ShowDownload();
            var job = download;
            var task = Task.Run(() => job.Run(file, setup.digest, game, null));
            while (!task.IsCompleted) yield return null;
            download = null;
            moving = false;
            if (skipped)
            {
                if (Directory.Exists(blocks)) Directory.Delete(blocks, true);
                yield break;
            }
            var error = task.Exception?.GetBaseException();
            if (error == null)
                try { RunSetup(file); }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException) { error = e; }
            if (error != null)
            {
                UnityEngine.Debug.LogWarning("[LastEmber] Moving to an installed game failed: " + error.Message);
                if (root) Message(error is NoRoomException full ? Loc.Format("update.space", full.Megabytes) : Loc.Get("update.move.failed"), ("menu.back", Hide));
                yield break;
            }
            installing = true;
            Application.Quit();
        }

        // Setup shows its own progress. Then the installed game opens; if it failed, this one does.
        private static void RunSetup(string setup)
        {
            var start = new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \"Wait-Process -Id $env:LE_PID -ErrorAction SilentlyContinue; $open = $env:LE_OLD; " +
                "try { $p = Start-Process -FilePath $env:LE_SETUP -ArgumentList '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/TASKS=desktop' -PassThru -Wait; " +
                "if ($p.ExitCode -eq 0 -and (Test-Path -LiteralPath $env:LE_NEW)) { $open = $env:LE_NEW } } catch {}; " +
                "Remove-Item -LiteralPath $env:LE_SETUP -ErrorAction SilentlyContinue; Start-Process -FilePath $open\"")
            { UseShellExecute = false, CreateNoWindow = true };
            string exe = Application.productName + ".exe";
            start.EnvironmentVariables["LE_PID"] = Process.GetCurrentProcess().Id.ToString();
            start.EnvironmentVariables["LE_SETUP"] = setup;
            start.EnvironmentVariables["LE_OLD"] = Path.Combine(Game, exe);
            start.EnvironmentVariables["LE_NEW"] = Path.Combine(Installed, exe);
            Process.Start(start);
        }

        private void Begin(Release release, UpdateDownload job)
        {
            offered = release;
            skipped = false;
            measured = 0;
            speed = 0f;
            measuredAt = Time.unscaledTime;
            pictures.Clear();
            download = job;
        }

        private IEnumerator Bring(Release release, Asset asset, bool show)
        {
            string zip = Zip, game = Game, url = asset.browser_download_url; // not to be asked for off the main thread
            string blocks = Path.Combine(Application.temporaryCachePath, "update-blocks", release.tag_name);
            UpdateDownload New() => new UpdateDownload((from, to) => UpdateDownload.Http(url, from, to), asset.size, blocks);

            Begin(release, New());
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
                goingBack = false;
                yield break;
            }
            if (error != null)
            {
                UnityEngine.Debug.LogWarning("[LastEmber] Update download failed: " + error.Message);
                goingBack = false;
                if (!root) yield break; // in a world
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
            if (UpdateOptions.Sound)
                gameObject.AddComponent<AudioSource>().PlayOneShot(ProceduralAudio.GetRandom("ignite"), SoundSettings.Effects * ReadyVolume);
            if (!overlay) yield break; // the corner button says it is ready
            if (UpdateOptions.InstallOnQuit && !goingBack) ShowReady();
            else yield return Apply();
        }

        private bool StartUpdater(bool reopen)
        {
            PlayerPrefs.SetString(TriedKey, readyTag);
            if (IsNewer(readyTag, Application.version)) PlayerPrefs.SetString(PreviousKey, Application.version);
            else PlayerPrefs.DeleteKey(PreviousKey);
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
            if (readyTag != null && UpdateOptions.InstallOnQuit && !installing) StartUpdater(false);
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

            bool wanted = root && !overlay && !installing && (download != null || readyTag != null || waitingTag != null);
            if (wanted && !badge)
            {
                badge = UIFactory.Button("UpdateBadge", root, "", Reopen, 260f, 46f, 20f);
                badge.GetComponent<RectTransform>().Anchor(Vector2.one, Vector2.one, Vector2.one, new Vector2(-30f, -30f), new Vector2(260f, 46f));
            }
            if (!badge) return;
            badge.gameObject.SetActive(wanted);
            if (wanted) badge.SetLabel(download != null
                ? string.Format(Loc.Get("update.badge"), Mathf.FloorToInt(download.Fraction * 100f))
                : readyTag != null ? Loc.Get("update.badge.ready") : Loc.Format("update.badge.waiting", UpdateOptions.Clock(UpdateOptions.From)));
        }

        private void Progress()
        {
            float done = download.Fraction;
            title.text = string.Format(Loc.Get(moving ? "update.move.downloading" : "update.downloading"), offered.tag_name.TrimStart('v'), Mathf.FloorToInt(done * 100f));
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
            else goNow = true;
        }

        private void Hide()
        {
            if (installing) return;
            if (overlay) Destroy(overlay.gameObject);
            overlay = null;
        }

        private void SkipVersion()
        {
            if (goingBack) PlayerPrefs.DeleteKey(SkipKey);
            else if (!moving && !keeping) PlayerPrefs.SetString(SkipKey, readyTag ?? offered.tag_name);
            PlayerPrefs.DeleteKey(PendingKey);
            PlayerPrefs.Save();
            if (download != null) { skipped = true; download.Cancelled = true; }
            if (readyTag != null) File.Delete(Zip);
            readyTag = null;
            goingBack = false;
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

        private void Message(string text, params (string key, Action click)[] choices) => Message("update.title", text, choices);

        private void Message(string heading, string text, (string key, Action click)[] choices)
        {
            var frame = Frame(new Vector2(850f, 360f), Loc.Get(heading));
            status = UIFactory.Text("Status", frame, text, 22f, UIFactory.Ink);
            status.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-80f, 140f));
            for (int i = 0; i < choices.Length; i++) Choice(frame, choices[i].key, choices[i].click, (i - (choices.Length - 1) / 2f) * 265f);
            NewsGallery.Create(frame, Array.Empty<NewsPicture>(), Hide); // Esc
        }

        private void ShowReady() =>
            Message(string.Format(Loc.Get("update.ready"), readyTag.TrimStart('v')) + (UpdateOptions.InstallOnQuit ? "\n" + Loc.Get("update.hint.quit") : ""),
                ("update.install", () => StartCoroutine(Apply())), ("update.skip", Hide), (goingBack ? "update.cancel" : "update.skipversion", SkipVersion));

        /// <summary>The download screen: progress in the title and under the new version's pictures and notes.</summary>
        private void ShowDownload()
        {
            var frame = Frame(WhatsNew.PanelSize(pictures.Count), "");
            title = frame.Find("Title").GetComponent<TextMeshProUGUI>();
            WhatsNew.Fill(frame, new[] { offered }, pictures, moving ? (Action)SkipVersion : Hide);

            var track = UIFactory.Image("Track", frame, UIFactory.SlotBg);
            track.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 148f), new Vector2(-80f, 10f));
            bar = UIFactory.Image("Fill", track.transform, UIFactory.Ember).rectTransform;
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(0f, 1f);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            status = UIFactory.Text("Status", frame, "", 19f, UIFactory.Ink);
            status.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(-60f, 24f));
            var hint = UIFactory.Text("Hint", frame, Loc.Get(keeping ? "version.hint" : moving ? "update.hint.move" : UpdateOptions.InstallOnQuit ? "update.hint.quit" : "update.hint"), 18f, UIFactory.InkDim);
            hint.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(-60f, 24f));
            if (!moving) Choice(frame, "update.skip", Hide, -140f);
            Choice(frame, goingBack || moving || keeping ? "update.cancel" : "update.skipversion", SkipVersion, moving ? 0f : 140f);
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
                // not tar.exe: it cannot open a folder with letters outside the system code page (a Hebrew "Documents")
                "Add-Type -AssemblyName System.IO.Compression.FileSystem; $root = [IO.Path]::GetFullPath($new) + '\\'; $i = 0; " +
                "$zip = [IO.Compression.ZipFile]::OpenRead($env:LE_ZIP); try { foreach ($e in $zip.Entries) { " +
                "$to = [IO.Path]::GetFullPath($root + $e.FullName); if (!$to.StartsWith($root)) { throw 'unpack' }; " +
                "if ($e.Name) { [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to)); [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $to, $true) }; " +
                "$i++; $s.Percent = [int](5 + 55 * $i / $zip.Entries.Count) } } finally { $zip.Dispose() }; " +
                // really on the disk before they replace anything, so a power cut cannot leave empty files
                "$files = @(Get-ChildItem -LiteralPath $new -Recurse -File -Force); $i = 0; " +
                "foreach ($file in $files) { $h = [IO.File]::Open($file.FullName, 'Open', 'ReadWrite'); $h.Flush($true); $h.Close(); $i++; $s.Percent = [int](60 + 30 * $i / $files.Count) }; " +
                // the game may have been opened again meanwhile. A copy with no window after a minute is stuck: nobody can close it, so it is closed here
                "while ($g = @(Get-Process | Where-Object { $_.Path -eq $env:LE_EXE })) { $g | Where-Object { !$_.MainWindowHandle -and $_.StartTime -lt (Get-Date).AddMinutes(-1) } | Stop-Process -Force -ErrorAction SilentlyContinue; $s.Waiting = $true; Start-Sleep -Milliseconds 500 }; $s.Waiting = $false; " +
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

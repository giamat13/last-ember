using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>
    /// BETA. Once per run, from the main menu: if GitHub has a newer release, download it, check its SHA-256,
    /// close the game, copy the new files over it and start it again. Saves live outside the game folder.
    /// </summary>
    public class AutoUpdate : MonoBehaviour
    {
        private const string LatestUrl = "https://api.github.com/repos/GIAMAT13/last-ember/releases/latest";
        private const string AssetSuffix = "-windows.zip";
        private const string TriedKey = "le.update.tried";

        [Serializable] public class Release { public string tag_name; public Asset[] assets; }
        [Serializable] public class Asset { public string name; public string browser_download_url; public string digest; }

        private static bool checkedThisRun;
        private RectTransform root;
        private RectTransform overlay;
        private TextMeshProUGUI status;
        private UnityWebRequest request;

        // shortcut: off for this release (user, 2026-12-15); set to true to bring the automatic update back
        private const bool Enabled = false;

        public static void Run(GameObject host, RectTransform root)
        {
            if (!Enabled) return;
            if (checkedThisRun || Application.isEditor || Application.platform != RuntimePlatform.WindowsPlayer) return;
            checkedThisRun = true;
            var update = host.AddComponent<AutoUpdate>();
            update.root = root;
            update.StartCoroutine(update.Check());
        }

        /// <summary>True when a tag like "v0.3.0" is a later version than the running one.</summary>
        public static bool IsNewer(string tag, string current) =>
            Version.TryParse(tag?.TrimStart('v'), out var latest) && Version.TryParse(current, out var mine) && latest > mine;

        private IEnumerator Check()
        {
            Release release;
            using (request = UnityWebRequest.Get(LatestUrl))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) yield break;   // offline: play as usual
                release = JsonUtility.FromJson<Release>(request.downloadHandler.text);
            }

            if (release == null || !IsNewer(release.tag_name, Application.version)) yield break;
            var asset = release.assets?.FirstOrDefault(a => a.name.EndsWith(AssetSuffix));
            if (asset == null || string.IsNullOrEmpty(asset.digest)) yield break;

            string game = Path.GetDirectoryName(Application.dataPath);
            // Already tried this one and still old, or the folder is read-only: don't loop, ask to do it by hand.
            if (PlayerPrefs.GetString(TriedKey) == release.tag_name || !CanWrite(game))
            {
                ShowOverlay(string.Format(Loc.Get("update.failed"), release.tag_name), "menu.back");
                yield break;
            }

            string zip = Path.Combine(Application.temporaryCachePath, "update.zip");
            ShowOverlay("", "update.skip");
            using (request = new UnityWebRequest(asset.browser_download_url, UnityWebRequest.kHttpVerbGET))
            {
                request.downloadHandler = new DownloadHandlerFile(zip) { removeFileOnAbort = true };
                var sending = request.SendWebRequest();
                while (!sending.isDone)
                {
                    status.text = string.Format(Loc.Get("update.downloading"), release.tag_name, Mathf.RoundToInt(request.downloadProgress * 100f));
                    yield return null;
                }
                if (request.result != UnityWebRequest.Result.Success) { status.text = string.Format(Loc.Get("update.failed"), release.tag_name); yield break; }
            }

            if (!string.Equals("sha256:" + Sha256(zip), asset.digest, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(zip);
                status.text = string.Format(Loc.Get("update.failed"), release.tag_name);
                yield break;
            }

            PlayerPrefs.SetString(TriedKey, release.tag_name);
            PlayerPrefs.Save();
            try { Install(zip, game); }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[LastEmber] Update failed: " + e.Message);
                status.text = string.Format(Loc.Get("update.failed"), release.tag_name);
                yield break;
            }
            Application.Quit();
        }

        /// <summary>A hidden PowerShell waits for the game to close, unpacks aside, copies over, restarts.</summary>
        private static void Install(string zip, string game)
        {
            string stage = Path.Combine(Application.temporaryCachePath, "update");
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
            Directory.CreateDirectory(stage);

            var start = new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \"Wait-Process -Id $env:LE_PID -ErrorAction SilentlyContinue; " +
                "tar.exe -xf $env:LE_ZIP -C $env:LE_STAGE; " +
                "if ($LASTEXITCODE -eq 0) { robocopy $env:LE_STAGE $env:LE_DIR /E /R:10 /W:2 }; " +
                "Start-Process -FilePath $env:LE_EXE\"")
            { UseShellExecute = false, CreateNoWindow = true };
            // Paths go in as variables so spaces, quotes or Hebrew user names can't break the command.
            start.EnvironmentVariables["LE_PID"] = Process.GetCurrentProcess().Id.ToString();
            start.EnvironmentVariables["LE_ZIP"] = zip;
            start.EnvironmentVariables["LE_STAGE"] = stage;
            start.EnvironmentVariables["LE_DIR"] = game;
            start.EnvironmentVariables["LE_EXE"] = Path.Combine(game, Application.productName + ".exe");
            Process.Start(start);
        }

        private static string Sha256(string path)
        {
            using var sha = SHA256.Create();
            using var file = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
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

        private void ShowOverlay(string text, string buttonKey)
        {
            overlay = UIFactory.Rect("UpdateOverlay", root).Stretch();
            var shade = UIFactory.Image("Shade", overlay, new Color(0f, 0f, 0f, 0.8f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            var frame = UIFactory.Panel("UpdateFrame", overlay, new Vector2(820f, 320f), Loc.Get("update.title"));
            status = UIFactory.Text("Status", frame, text, 22f, UIFactory.Ink);
            status.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-80f, 90f));
            UIFactory.Button("Skip", frame, Loc.Get(buttonKey), Skip, 260f, 56f, 22f).GetComponent<RectTransform>().Anchor(
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(260f, 56f));
        }

        private void Skip()
        {
            StopAllCoroutines();
            request?.Abort();   // the using block is abandoned with the coroutine
            request?.Dispose();
            Destroy(overlay.gameObject);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>
    /// What is new: shown the first time a new version runs (with every version skipped on the way), and again from the
    /// menu button. The text and the news-*.jpg pictures come from the GitHub releases.
    /// </summary>
    public class WhatsNew : MonoBehaviour
    {
        private const string ReleasesUrl = "https://api.github.com/repos/GIAMAT13/last-ember/releases?per_page=30";
        private const string SeenKey = "le.news.seen";
        private const int MaxPictures = 12;
        private const int Browsed = 5; // releases the menu button goes back through

        [Serializable] private class Releases { public AutoUpdate.Release[] items; }

        private static bool checkedThisRun;
        public static bool Busy { get; private set; } // still finding out if there is something to show
        private readonly List<NewsPicture> pictures = new List<NewsPicture>();
        private RectTransform root;
        private RectTransform overlay;
        private bool loading;

        private static string CacheFile => Path.Combine(Application.persistentDataPath, "releases.json"); // for reading offline

        /// <summary>After an update: shows what is new, once.</summary>
        public static void Run(GameObject host, RectTransform root)
        {
            if (checkedThisRun || Application.isEditor) return;
            checkedThisRun = true;
            if (PlayerPrefs.GetString(SeenKey) == Application.version) return;
            var news = host.AddComponent<WhatsNew>();
            news.root = root;
            Busy = true;
            news.StartCoroutine(news.Load());
        }

        private void OnDestroy() => Busy = false;

        /// <summary>The menu button: the latest releases, any time.</summary>
        public static void Open(GameObject host, RectTransform root)
        {
            var news = host.GetComponent<WhatsNew>();
            if (!news) news = host.AddComponent<WhatsNew>();
            news.root = root;
            if (!news.loading && !news.overlay) news.StartCoroutine(news.Browse());
        }

        private static void Seen()
        {
            PlayerPrefs.SetString(SeenKey, Application.version);
            PlayerPrefs.Save();
        }

        private IEnumerator Load()
        {
            yield return null; // every Awake has run
            // a first install has nothing to compare with
            if (QualityManager.Instance != null && QualityManager.Instance.AutoPickedThisRun) { Seen(); Busy = false; yield break; }
            loading = true;
            AutoUpdate.Release[] all = null;
            yield return Ask(found => all = found, false);
            var missed = Missed(all, PlayerPrefs.GetString(SeenKey), Application.version);
            if (missed.Count > 0) yield return Fetch(missed.SelectMany(r => PictureAssets(r.assets)).Take(MaxPictures), pictures);
            loading = Busy = false;
            // nothing yet: try again next time. A newer version is being offered: its own news come after it.
            if (missed.Count == 0 || overlay || root.Find("UpdateOverlay") != null) yield break;
            Show(root, missed, pictures);
            Seen();
        }

        private IEnumerator Browse()
        {
            loading = true;
            AutoUpdate.Release[] all = null;
            yield return Ask(found => all = found, true);
            var list = UpTo(all, Application.version).Take(Browsed).ToList();
            pictures.Clear();
            if (list.Count > 0) yield return Fetch(PictureAssets(list[0].assets), pictures);
            loading = false;
            if (overlay) yield break;
            if (list.Count == 0) list.Add(new AutoUpdate.Release { tag_name = Application.version, body = Loc.Get("news.none") });
            Show(root, list, pictures);
        }

        public static IEnumerator Ask(Action<AutoUpdate.Release[]> done, bool orCache)
        {
            string json = null;
            using (var request = UnityWebRequest.Get(ReleasesUrl))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    json = request.downloadHandler.text;
                    File.WriteAllText(CacheFile, json);
                }
                else if (orCache && File.Exists(CacheFile)) json = File.ReadAllText(CacheFile);
            }
            if (json != null) done(JsonUtility.FromJson<Releases>("{\"items\":" + json + "}").items);
        }

        /// <summary>The releases as they were the last time they were asked for.</summary>
        public static AutoUpdate.Release[] Cached() => File.Exists(CacheFile) ? JsonUtility.FromJson<Releases>("{\"items\":" + File.ReadAllText(CacheFile) + "}").items : null;

        private static Version Number(AutoUpdate.Release release) =>
            Version.TryParse(release.tag_name?.TrimStart('v'), out var at) ? at : null;

        /// <summary>The releases up to the running version, newest first.</summary>
        public static IEnumerable<AutoUpdate.Release> UpTo(AutoUpdate.Release[] all, string current) =>
            !Version.TryParse(current, out var mine) ? Enumerable.Empty<AutoUpdate.Release>()
                : (all ?? Array.Empty<AutoUpdate.Release>()).Where(r => Number(r) != null && Number(r) <= mine).OrderByDescending(Number);

        /// <summary>
        /// The releases after the last one seen up to the running one, newest first. Nothing seen yet: only the running one.
        /// Empty until the running version's release is out.
        /// </summary>
        public static List<AutoUpdate.Release> Missed(AutoUpdate.Release[] all, string seen, string current)
        {
            var found = UpTo(all, current).ToList();
            if (found.Count == 0 || Number(found[0]) != Version.Parse(current)) return new List<AutoUpdate.Release>();
            return Version.TryParse(seen, out var last) ? found.Where(r => Number(r) > last).ToList() : found.Take(1).ToList();
        }

        /// <summary>Downloads pictures with their captions; with a folder, keeps the files there as well.</summary>
        public static IEnumerator Fetch(IEnumerable<AutoUpdate.Asset> assets, List<NewsPicture> into, string keep = null)
        {
            var captions = new List<string>();
            foreach (var asset in assets)
                using (var request = UnityWebRequest.Get(asset.browser_download_url))
                {
                    request.timeout = 30;
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success) continue;
                    var picture = new Texture2D(2, 2);
                    if (!picture.LoadImage(request.downloadHandler.data, true)) { Destroy(picture); continue; }
                    string caption = string.IsNullOrEmpty(asset.label) || asset.label == asset.name ? "" : asset.label;
                    into.Add(new NewsPicture { picture = picture, caption = caption, video = asset.video });
                    captions.Add(caption);
                    if (keep == null) continue;
                    File.WriteAllBytes(Path.Combine(keep, $"news-{into.Count:00}{Path.GetExtension(asset.name)}"), request.downloadHandler.data);
                    File.WriteAllLines(Path.Combine(keep, "captions.txt"), captions);
                }
        }

        /// <summary>The same text without any tags, for a window outside the game.</summary>
        public static string ToPlain(string markdown) =>
            Regex.Replace(ToRichText(markdown).Replace("<noparse><</noparse>", "\u2039"), "<[^>]+>", "");

        /// <summary>The release's news-1.jpg, news-2.png... in order. A news-1.mp4 next to one is its video.</summary>
        public static IEnumerable<AutoUpdate.Asset> PictureAssets(AutoUpdate.Asset[] assets) =>
            (assets ?? Array.Empty<AutoUpdate.Asset>()).Where(a => Regex.IsMatch(a.name, @"^news-\d+\.(jpg|png)$"))
                .OrderBy(a => a.name.Length).ThenBy(a => a.name, StringComparer.Ordinal).Take(MaxPictures)
                .Select(a => { a.video = assets.FirstOrDefault(v => v.name == Path.ChangeExtension(a.name, ".mp4"))?.browser_download_url; return a; });

        /// <summary>The notes in two parts: what is new, and the sections whose heading speaks of fixes.</summary>
        public static (string news, string fixes) Split(string markdown)
        {
            var news = new List<string>();
            var fixes = new List<string>();
            var into = news;
            foreach (var line in (markdown ?? "").Replace("\r", "").Split('\n'))
            {
                if (Regex.IsMatch(line, @"^#+\s")) into = line.IndexOf("fix", StringComparison.OrdinalIgnoreCase) >= 0 ? fixes : news;
                into.Add(line);
            }
            return (string.Join("\n", news).Trim(), string.Join("\n", fixes).Trim());
        }

        /// <summary>
        /// Release notes as rich text, without what only matters on the web page (downloads, links, issue numbers). With
        /// <paramref name="open"/>, a line "Try it: how to get there" becomes a button; it says how once its number is in open.
        /// </summary>
        public static string ToRichText(string markdown, ICollection<int> open = null)
        {
            var lines = new List<string>();
            int tries = 0;
            foreach (var raw in (markdown ?? "").Replace("\r", "").Split('\n'))
            {
                if (Regex.IsMatch(raw, @"^\s*(Everything added since|\*\*(Windows|Mac|Android|All commits)\b|!\[|<img)")) continue;
                var line = raw.TrimEnd().Replace("<", "<noparse><</noparse>").Replace("`", "");
                line = Regex.Replace(line, @"\[([^\]]*)\]\([^)]*\)", "$1");
                line = Regex.Replace(line, @"\s*\(#\d+(,\s*#\d+)*\)", "");
                line = Regex.Replace(line, @"\*\*(.+?)\*\*", "<b>$1</b>");
                var how = open == null ? Match.Empty : Regex.Match(line, @"^\s*(?:[-*]\s+)?Try it:\s*(.+)$");
                if (how.Success)
                {
                    int at = tries++;
                    lines.Add($"<link=\"{at}\"><mark=#FF9A4738 padding=\"14,14,6,6\"><color=#FF9A47><b>  {Loc.Get("news.try")}  </b></color></mark></link>"
                        + (open.Contains(at) ? "\n<color=#FFD9A8>" + how.Groups[1].Value + "</color>" : ""));
                    continue;
                }
                var heading = Regex.Match(line, @"^#+\s+(.*)");
                line = heading.Success ? "<size=125%><b>" + heading.Groups[1].Value + "</b></size>"
                    : Regex.Replace(line, @"^(\s*)[-*]\s+", "$1•  ");
                if (line.Length > 0 || lines.Count > 0 && lines[lines.Count - 1].Length > 0) lines.Add(line);
            }
            return string.Join("\n", lines).Trim();
        }

        /// <summary>The panel size that fits what Fill puts in it.</summary>
        public static Vector2 PanelSize(int pictureCount) => new Vector2(pictureCount > 0 ? 1760f : 900f, 940f);

        public void Show(RectTransform parent, IReadOnlyList<AutoUpdate.Release> releases, List<NewsPicture> images)
        {
            overlay = UIFactory.Rect("NewsOverlay", parent).Stretch();
            UIStyle.ShadeFull(overlay);
            UIStyle.Head(UIStyle.Stage(overlay), string.Format(Loc.Get("news.title"), releases[0].tag_name.TrimStart('v')));
            var frame = UIFactory.Rect("NewsFrame", overlay).Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), PanelSize(images.Count));
            var closing = overlay.gameObject;
            Fill(frame, releases, images, () => Destroy(closing));
            Place(UIStyle.Go(frame, "Close", Loc.Get("news.close"), () => Destroy(closing), 220f), 0.5f, 0f, 30f, 264f);
        }

        /// <summary>
        /// Pictures on the left, the scrolling notes on the right, inside a panel of PanelSize. Several releases get a
        /// line each with the date, the older ones folded; fixes are behind their own tab.
        /// </summary>
        public static void Fill(RectTransform frame, IReadOnlyList<AutoUpdate.Release> releases, List<NewsPicture> images, Action close)
        {
            NewsGallery.Create(frame, images, close);
            float width = images.Count > 0 ? 610f : 820f;

            var viewport = UIFactory.Rect("Notes", frame).Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-40f, 175f), new Vector2(width, 565f));
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear; // catches the wheel and drags
            var content = UIFactory.Rect("Content", viewport).Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var list = content.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 10f;
            list.childControlWidth = list.childControlHeight = list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;

            // a bar at the side says there is more to read; it hides when everything fits
            var track = UIFactory.Image("Bar", frame, new Color(1f, 1f, 1f, 0.08f));
            track.rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 175f), new Vector2(12f, 565f));
            track.raycastTarget = true;
            var handle = UIFactory.Image("Handle", track.transform, new Color(1f, 0.6f, 0.28f, 0.85f));
            handle.rectTransform.Stretch();
            handle.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform; bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var parts = releases.Select(r => Split(r.body)).ToList();
            var texts = new List<TextMeshProUGUI>();
            var open = releases.Select((_, i) => i == 0).ToList();
            var tried = releases.Select(_ => new[] { new HashSet<int>(), new HashSet<int>() }).ToList(); // new, fixes
            var headers = new List<Button>();
            var tabs = new List<TextMeshProUGUI>();
            bool fixes = false;

            void Refresh()
            {
                for (int i = 0; i < tabs.Count; i++) tabs[i].color = i == 1 == fixes ? UIFactory.Ember : UIFactory.Ink;
                for (int i = 0; i < releases.Count; i++)
                {
                    texts[i].text = ToRichText(fixes ? parts[i].fixes : parts[i].news, tried[i][fixes ? 1 : 0]);
                    bool any = texts[i].text.Length > 0;
                    texts[i].gameObject.SetActive(any && open[i]);
                    if (headers.Count == 0) continue;
                    headers[i].gameObject.SetActive(any);
                    headers[i].SetLabel((open[i] ? "-  " : "+  ") + Heading(releases[i]));
                }
            }

            for (int i = 0; i < releases.Count; i++)
            {
                int index = i;
                if (releases.Count > 1)
                {
                    var header = UIFactory.Button("Version", content, "", () => { open[index] = !open[index]; Refresh(); }, width, 46f, 22f);
                    header.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
                    headers.Add(header);
                }
                texts.Add(UIFactory.Text("Text", content, "", 22f, UIFactory.Ink, TextAlignmentOptions.TopLeft));
                TextLinks.On(texts[i], link =>
                {
                    var set = tried[index][fixes ? 1 : 0];
                    if (!set.Remove(int.Parse(link))) set.Add(int.Parse(link));
                    Refresh();
                });
            }

            if (parts.Any(p => p.fixes.Length > 0))
            {
                float tab = width / 2f - 6f;
                void Tab(string key, bool value, float x)
                {
                    var button = UIFactory.Button(key, frame, Loc.Get(key), () => { fixes = value; content.anchoredPosition = Vector2.zero; Refresh(); }, tab, 44f, 20f);
                    tabs.Add(button.GetComponentInChildren<TextMeshProUGUI>());
                    button.GetComponent<RectTransform>().Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(x, 750f), new Vector2(tab, 44f));
                }
                Tab("news.tab.new", false, -40f - tab - 12f);
                Tab("news.tab.fixes", true, -40f);
            }
            Refresh();
        }

        private static string Heading(AutoUpdate.Release release)
        {
            string name = release.tag_name.TrimStart('v');
            return DateTime.TryParse(release.published_at, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
                ? name + "  ·  " + at.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : name;
        }

        /// <summary>Puts a button on the panel's bottom edge: side is the anchor across (0 = left, 0.5 = middle).</summary>
        public static void Place(Button button, float side, float x, float y, float width) =>
            button.GetComponent<RectTransform>().Anchor(new Vector2(side, 0f), new Vector2(side, 0f), new Vector2(0.5f, 0f),
                new Vector2(x, y), new Vector2(width, 56f));
    }
}

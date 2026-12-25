using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;

namespace LastEmber.UI
{
    /// <summary>
    /// The pictures and short videos of a news screen: they turn by themselves, with arrows, captions and dots; the arrow
    /// keys turn them too, a click shows one over the whole screen, and Esc closes. Works with no pictures at all, for
    /// Esc alone.
    /// </summary>
    public class NewsGallery : MonoBehaviour
    {
        private const float Seconds = 5f;
        private static readonly Vector2 Place = new Vector2(40f, 20f), Size = new Vector2(1056f, 594f);

        private IReadOnlyList<NewsPicture> pictures;
        private Action close;
        private RectTransform frame;
        private RawImage screen;
        private Image band, big;         // big: the black behind a picture on the whole screen
        private TextMeshProUGUI caption, dots;
        private VideoPlayer player;
        private RenderTexture film;
        private Coroutine starting;
        private UnityWebRequest fetching;
        private int shown;
        private float waited;

        public static void Create(RectTransform frame, IReadOnlyList<NewsPicture> pictures, Action close)
        {
            var gallery = frame.gameObject.AddComponent<NewsGallery>();
            gallery.pictures = pictures;
            gallery.close = close;
            gallery.frame = frame;
            if (pictures.Count > 0) gallery.Build();
        }

        private void Build()
        {
            screen = UIFactory.Rect("Picture", frame).gameObject.AddComponent<RawImage>();
            Small();
            var enlarge = screen.gameObject.AddComponent<Button>();
            enlarge.transition = Selectable.Transition.None;
            enlarge.navigation = new Navigation { mode = Navigation.Mode.None };
            enlarge.onClick.AddListener(() => { if (big) Small(); else Big(); });
            band = UIFactory.Image("CaptionBand", screen.transform, new Color(0f, 0f, 0f, 0.6f));
            band.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 46f));
            caption = UIFactory.Text("Caption", band.transform, "", 22f, UIFactory.Ink);
            caption.rectTransform.Stretch();
            if (pictures.Count > 1)
            {
                dots = UIFactory.Text("Dots", frame, "", 26f, UIFactory.InkDim);
                dots.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f), new Vector2(568f, 162f), new Vector2(700f, 30f));
                Arrow("Back", "<", -1, 0f, 10f);
                Arrow("Forward", ">", 1, 1f, -10f);
            }
            Turn(0);
        }

        private void Arrow(string name, string label, int step, float side, float x) =>
            UIFactory.Button(name, screen.transform, label, () => Turn(step), 56f, 90f, 30f).GetComponent<RectTransform>()
                .Anchor(new Vector2(side, 0.5f), new Vector2(side, 0.5f), new Vector2(side, 0.5f), new Vector2(x, 0f), new Vector2(56f, 90f));

        private void Big()
        {
            big = UIFactory.Image("BigPicture", frame.parent, Color.black);
            big.rectTransform.Stretch();
            big.raycastTarget = true;
            var fit = UIFactory.Rect("Fit", big.transform);
            var ratio = fit.gameObject.AddComponent<AspectRatioFitter>();
            ratio.aspectRatio = Size.x / Size.y;
            ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            screen.transform.SetParent(fit, false);
            screen.rectTransform.Stretch();
        }

        private void Small()
        {
            screen.transform.SetParent(frame, false);
            var side = new Vector2(0f, 0.5f);
            screen.rectTransform.Anchor(side, side, side, Place, Size);
            if (big) Destroy(big.gameObject);
            big = null;
        }

        private void Turn(int step)
        {
            waited = 0f;
            shown = (shown + step + pictures.Count) % pictures.Count;
            screen.texture = pictures[shown].picture;
            caption.text = pictures[shown].caption;
            band.gameObject.SetActive(!string.IsNullOrEmpty(pictures[shown].caption));
            if (player) player.Stop();
            if (starting != null) StopCoroutine(starting);
            StopFetching();
            starting = string.IsNullOrEmpty(pictures[shown].video) ? null : StartCoroutine(Play(pictures[shown].video));
            if (!dots) return;
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < pictures.Count; i++) text.Append(i == shown ? "<color=#FF9A47>•</color>  " : "•  ");
            dots.text = text.ToString().TrimEnd();
        }

        /// <summary>Fetches a video once and plays it in place of its picture. If anything fails the picture just stays.</summary>
        private IEnumerator Play(string url)
        {
            string file = Path.Combine(Application.temporaryCachePath, "news-video", Hash128.Compute(url) + ".mp4");
            if (!File.Exists(file))
            {
                fetching = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(file + ".part") { removeFileOnAbort = true }, null);
                yield return fetching.SendWebRequest();
                bool came = fetching.result == UnityWebRequest.Result.Success;
                StopFetching();
                if (!came) yield break;
                File.Move(file + ".part", file);
            }
            if (!player)
            {
                film = new RenderTexture((int)Size.x, (int)Size.y, 0);
                player = gameObject.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.renderMode = VideoRenderMode.RenderTexture;
                player.targetTexture = film;
                player.audioOutputMode = VideoAudioOutputMode.None;
                player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                player.loopPointReached += _ => { if (pictures.Count > 1) Turn(1); else player.Play(); };
            }
            player.url = file;
            player.sendFrameReadyEvents = false;
            player.Play();
            while (player.frame < 1) yield return null;
            screen.texture = film;
        }

        private void StopFetching()
        {
            if (fetching == null) return;
            fetching.Abort();
            fetching.Dispose();
            fetching = null;
        }

        private void OnDestroy()
        {
            LastEmber.Core.MenuNavigation.KeepSideKeys = false;
            StopFetching();
            if (film) film.Release();
        }

        private void Update()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if ((keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                if (big) Small();
                else close?.Invoke();
                return;
            }
            if (!screen || pictures.Count < 2) return;
            LastEmber.Core.MenuNavigation.KeepSideKeys = true;
            if (keys != null && keys.leftArrowKey.wasPressedThisFrame) Turn(-1);
            else if (keys != null && keys.rightArrowKey.wasPressedThisFrame) Turn(1);
            else if (player && player.isPlaying) return; // a video turns when it ends
            else if ((waited += Time.unscaledDeltaTime) > Seconds) Turn(1);
        }
    }
}

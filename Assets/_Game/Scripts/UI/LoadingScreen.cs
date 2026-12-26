using System.Collections;
using LastEmber.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// Shown while joining a friend's game and while a world loads: an ember that grows into a fire as the loading goes on, over a picture of the game in
    /// the season and hour of that world, with cave paintings that paint themselves. Stays until the world can be played.
    /// The texts come from <see cref="LoadingInfo"/>, the art from Resources/Loading (Tools/make_loading_art.py).
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        private const string Art = "Loading/";
        private const int SortOrder = 5000; // over every other screen
        private const int FlameCells = 8; // the flame sheet is 8 x 8 frames
        private const float FlameFps = 26f;

        // how far the fire has grown (0..1)
        private const float GrowPerSecond = 0.7f, SceneShare = 0.7f, EnterAt = 0.6f;
        // the world is shown when it runs smoothly, but it is never hidden longer than this
        private const int SmoothFrames = 6;
        private const float SmoothFrame = 0.1f, LongestWait = 4f, FadeSeconds = 0.9f;

        private const float PaintSeconds = 4.5f, PaintStrength = 0.35f;
        private const float NewWorldHour = 9f; // a new world starts in the morning (TimeSettings)
        private const float ZoomPerSecond = 0.006f;
        private const float FireVolume = 0.8f, WindVolume = 0.35f;

        private static readonly string[] Paintings = { "Mammoth", "Hunters", "Reindeer", "Signs", "Hands" };
        // x, height, when it starts to burn (of the growth), first frame. Back flames first.
        private static readonly Vector4[] FlameSpots =
        {
            new Vector4(-62f, 330f, 0.38f, 11f), new Vector4(78f, 350f, 0.5f, 40f), new Vector4(8f, 500f, 0.28f, 17f),
            new Vector4(-22f, 400f, 0.62f, 52f), new Vector4(38f, 270f, 0.14f, 29f),
        };

        private struct Spark { public RectTransform rect; public Image image; public float age, life, x, drift, rise; }

        private CanvasGroup group;
        private RawImage picture, hot;
        private Image glow, ember;
        private readonly RawImage[] flames = new RawImage[FlameSpots.Length];
        private readonly Spark[] sparks = new Spark[18];
        private readonly RawImage[] paintings = new RawImage[2];
        private RectTransform hearth;
        private AudioSource fire, wind;
        private Texture2D pictureTexture;
        private float grown, target, shownFor, pictureAge;
        private const float JoiningShare = 0.25f, PictureFadeSeconds = 0.8f;
        private static LoadingScreen joining;
        private RectTransform texts, page;
        private TextMeshProUGUI status, stageLine;
        private RectTransform cord;

        /// <summary>While looking for a friend's game, before anything is known about the world. The world then loads on the same screen.</summary>
        public static void Join(string text, System.Action back)
        {
            StopJoining();
            joining = Create();
            joining.target = JoiningShare;
            joining.Fill(null, true);
            joining.status.text = text;
            UIStyle.Plain(joining.page, "StopJoining", Loc.Get("menu.back"), () => back(), 140f).At(1396f, 48f, 140f, 44f);
            NewsGallery.Create(joining.texts, System.Array.Empty<NewsPicture>(), back); // Esc
        }

        /// <summary>What is happening now, on the joining screen.</summary>
        public static void Say(string text) { if (joining != null) joining.status.text = text; }

        public static void StopJoining()
        {
            if (joining != null) Destroy(joining.gameObject);
            joining = null;
        }

        /// <summary>Loads the world scene behind the screen. <paramref name="data"/> is the save (null = a new world).</summary>
        public static void Show(SaveData data, string scene)
        {
            var screen = joining != null ? joining : Create();
            joining = null;
            screen.Fill(data, false);
            screen.StartCoroutine(screen.Load(scene));
        }

        private static LoadingScreen Create()
        {
            var canvas = UIFactory.CreateCanvas("LoadingScreen", SortOrder);
            DontDestroyOnLoad(canvas.gameObject);
            var screen = canvas.gameObject.AddComponent<LoadingScreen>();
            screen.Build((RectTransform)canvas.transform);
            return screen;
        }

        private IEnumerator Load(string scene)
        {
            yield return null; // the screen is seen before the work starts
            var work = SceneManager.LoadSceneAsync(scene);
            work.allowSceneActivation = false;
            while (work.progress < 0.9f || grown < EnterAt)
            {
                target = Mathf.Max(target, work.progress / 0.9f * SceneShare);
                yield return null;
            }
            work.allowSceneActivation = true;
            while (!work.isDone) yield return null;

            float since = Time.unscaledTime;
            int smooth = 0;
            target = 1f;
            while (Time.unscaledTime - since < LongestWait && !Skipped())
            {
                bool ready = GameManager.Instance == null || GameManager.Instance.WorldReady;
                smooth = ready && Time.unscaledDeltaTime < SmoothFrame ? smooth + 1 : 0;
                if (smooth >= SmoothFrames && grown >= 1f) break;
                yield return null;
            }
            group.blocksRaycasts = false;
            for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, SmoothFrame) / FadeSeconds)
            {
                group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            Destroy(gameObject);
        }

        private static bool Skipped() =>
            GameManager.Instance != null && GameManager.Instance.WorldReady && Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;

        private void OnDestroy()
        {
            if (pictureTexture != null) Destroy(pictureTexture);
            foreach (var p in paintings) if (p != null) Destroy(p.material);
        }

        // ---------- the picture ----------

        private void Build(RectTransform root)
        {
            group = root.gameObject.AddComponent<CanvasGroup>();
            UIFactory.Image("Black", root, Color.black).rectTransform.Stretch();
            root.GetChild(0).GetComponent<Image>().raycastTarget = true; // nothing behind can be clicked

            picture = Raw("Picture", root, null, Color.clear);
            picture.rectTransform.Stretch();
            picture.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            var shade = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.9f), UIFactory.Vignette);
            shade.rectTransform.Stretch();
            BuildPaintings(root);
            BuildFire(root);
            texts = UIFactory.Rect("Texts", root).Stretch();
            BuildSound();
        }

        /// <summary>The picture and the texts for this world (null = a new one), or for a game that is still being joined.</summary>
        private void Fill(SaveData data, bool joiningNow)
        {
            var season = data == null ? GameClock.SeasonAt(0.0, 0) : GameClock.SeasonAt(data.totalHours, data.seasonShiftDays);
            float hour = data == null ? NewWorldHour : (float)(data.totalHours % 24.0);
            if (joiningNow) { season = (Season)Random.Range(0, 4); hour = GameClock.SunsetHour; } // not known yet
            if (pictureTexture != null) Destroy(pictureTexture);
            pictureTexture = LoadingInfo.LoadPicture(season, hour);
            picture.texture = pictureTexture;
            if (pictureTexture != null) picture.GetComponent<AspectRatioFitter>().aspectRatio = (float)pictureTexture.width / pictureTexture.height;
            pictureAge = 0f;
            foreach (Transform old in texts) Destroy(old.gameObject);
            page = UIStyle.Stage(texts);
            status = BuildTexts(page, data, data == null && !joiningNow, joiningNow || (data?.here != null && data.here.Count > 0));
            var track = UIFactory.Image("Cord", page, new Color(1f, 1f, 1f, 0.15f));
            track.At(64f, 806f, 900f, 8f);
            var fill = UIFactory.Image("Fill", track.transform, UIFactory.Ember);
            cord = fill.rectTransform;
            cord.anchorMin = cord.offsetMin = cord.offsetMax = Vector2.zero;
            stageLine = UIStyle.Words(page, "", 19f, UIStyle.Dim);
            stageLine.At(64f, 830f, 900f, 30f);
            Update();
        }

        private void BuildPaintings(RectTransform root)
        {
            var shader = Resources.Load<Shader>(Art + "LoadingPaint");
            if (shader == null) return;
            int first = Random.Range(0, Paintings.Length);
            for (int i = 0; i < paintings.Length; i++)
            {
                var art = Resources.Load<Texture2D>(Art + "T_LoadPaint_" + Paintings[(first + i) % Paintings.Length]);
                var paint = Raw("Painting", root, art, new Color(1f, 1f, 1f, PaintStrength));
                float side = i == 0 ? 0.23f : 0.77f;
                paint.rectTransform.Anchor(new Vector2(side, 0.52f), new Vector2(side, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 600f));
                paint.material = new Material(shader);
                paintings[i] = paint;
            }
        }

        private void BuildFire(RectTransform root)
        {
            hearth = UIFactory.Rect("Hearth", root);
            hearth.Anchor(new Vector2(0.76f, 0f), new Vector2(0.76f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(760f, 380f));
            glow = UIFactory.Image("Glow", hearth, UIFactory.Ember, UIFactory.Glow);
            glow.rectTransform.Anchor(new Vector2(0.5f, 0.35f), new Vector2(0.5f, 0.35f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 1100f));
            var shadow = UIFactory.Image("Shadow", hearth, new Color(0f, 0f, 0f, 0.8f), UIFactory.Glow); // it stands on the ground
            shadow.rectTransform.Anchor(new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 330f));
            Raw("Cold", hearth, Resources.Load<Texture2D>(Art + "T_LoadFire_Cold"), Color.white).rectTransform.Stretch();
            hot = Raw("Hot", hearth, Resources.Load<Texture2D>(Art + "T_LoadFire_Hot"), Color.clear);
            hot.rectTransform.Stretch();
            ember = UIFactory.Image("Ember", hearth, UIFactory.Ember, UIFactory.Glow);
            ember.rectTransform.Anchor(new Vector2(0.52f, 0.31f), new Vector2(0.52f, 0.31f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 130f));
            var sheet = Resources.Load<Texture2D>(Art + "T_LoadFlames");
            for (int i = 0; i < flames.Length; i++)
            {
                flames[i] = Raw("Flame", hearth, sheet, Color.clear);
                flames[i].rectTransform.Anchor(new Vector2(0.52f, 0.29f), new Vector2(0.52f, 0.29f), new Vector2(0.5f, 0f), new Vector2(FlameSpots[i].x, 0f), Vector2.zero);
            }
            for (int i = 0; i < sparks.Length; i++)
            {
                var image = UIFactory.Image("Spark", hearth, Color.clear, UIFactory.Glow);
                image.rectTransform.Anchor(new Vector2(0.52f, 0.35f), new Vector2(0.52f, 0.35f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f));
                sparks[i] = new Spark { rect = image.rectTransform, image = image, life = Random.Range(0.5f, 3f) };
            }
        }

        private static TextMeshProUGUI BuildTexts(RectTransform root, SaveData data, bool isNew, bool guest)
        {
            string world = WorldLibrary.ActiveWorldName;
            string title = guest ? Loc.Get("load.joining") : string.IsNullOrEmpty(world) ? Loc.Get("world.loading") : world;
            var name = UIStyle.Heading(root, "", 56f);
            name.At(64f, 620f, 900f, 70f);
            name.richText = false; // the player typed it
            name.text = title;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            var where = UIStyle.Words(root, isNew ? Loc.Get("load.new") : data == null ? "" : LoadingInfo.WhereYouStopped(data), 22f, UIStyle.Ink);
            where.At(64f, 696f, 900f, 32f);
            if (guest && data != null)
                UIStyle.Words(root, Loc.Get("load.here") + "\n" + LoadingInfo.People(data), 20f, UIStyle.Ink, TextAlignmentOptions.TopRight)
                    .At(980f, 120f, 556f, 300f);
            UIStyle.Words(root, LoadingInfo.Tip(data, isNew), 21f, UIStyle.Ink).At(64f, 732f, 900f, 64f);
            return where;
        }

        private void BuildSound()
        {
            fire = Sound("fire");
            wind = Sound("wind");
        }

        private AudioSource Sound(string name)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = ProceduralAudio.GetRandom(name);
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.ignoreListenerPause = true;
            source.Play();
            return source;
        }

        private static RawImage Raw(string name, Transform parent, Texture texture, Color color)
        {
            var raw = UIFactory.Rect(name, parent).gameObject.AddComponent<RawImage>();
            raw.texture = texture;
            raw.color = texture != null ? color : Color.clear;
            raw.raycastTarget = false;
            return raw;
        }

        // ---------- every frame ----------

        private void Update()
        {
            // making the world takes one very long frame: nothing may jump over it
            float dt = Mathf.Min(Time.unscaledDeltaTime, SmoothFrame);
            shownFor += dt;
            grown = Mathf.MoveTowards(grown, target, GrowPerSecond * dt);
            float flicker = 0.85f + 0.3f * (Mathf.PerlinNoise(shownFor * 5f, 0.3f) - 0.5f);

            pictureAge += dt;
            float lit = pictureTexture != null ? 0.78f * Mathf.Clamp01(pictureAge / PictureFadeSeconds) : 0f;
            picture.color = new Color(lit, lit, lit, 1f);
            picture.rectTransform.localScale = Vector3.one * (1f + shownFor * ZoomPerSecond);
            for (int i = 0; i < paintings.Length; i++)
                if (paintings[i] != null) paintings[i].material.SetFloat("_Painted", Mathf.Clamp01(shownFor / PaintSeconds - i * 0.15f));

            var light = UIFactory.Ember;
            glow.color = new Color(light.r, light.g * 0.8f, light.b, Mathf.Lerp(0.04f, 0.42f, grown) * flicker);
            hot.color = new Color(1f, 1f, 1f, Mathf.Clamp01(grown * 1.4f) * flicker);
            ember.color = new Color(1f, 0.32f, 0.06f, Mathf.Lerp(0.35f, 0.8f, grown) * (0.75f + 0.25f * Mathf.Sin(shownFor * 3f)));
            for (int i = 0; i < flames.Length; i++) Burn(flames[i], FlameSpots[i]);
            for (int i = 0; i < sparks.Length; i++) Fly(ref sparks[i], dt);
            if (cord != null) cord.anchorMax = new Vector2(grown, 1f);
            if (stageLine != null) stageLine.text = Loc.Get(grown < 0.4f ? "load.land" : grown < 0.8f ? "load.animals" : "load.fire");

            fire.volume = Mathf.Lerp(0.15f, 1f, grown) * FireVolume * SoundSettings.Effects * group.alpha;
            wind.volume = WindVolume * SoundSettings.Ambience * Mathf.Clamp01(shownFor) * group.alpha;
        }

        private void Burn(RawImage flame, Vector4 spot)
        {
            float size = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(spot.z, spot.z + 0.38f, grown));
            int frame = (int)(shownFor * FlameFps + spot.w) % (FlameCells * FlameCells);
            const float cell = 1f / FlameCells;
            flame.uvRect = new Rect(frame % FlameCells * cell, 1f - (frame / FlameCells + 1) * cell, cell, cell);
            flame.rectTransform.sizeDelta = Vector2.one * (spot.y * Mathf.Lerp(0.35f, 1f, size));
            flame.color = new Color(1f, 1f, 1f, Mathf.Min(1f, size * 2f) * 0.9f);
        }

        private void Fly(ref Spark spark, float dt)
        {
            spark.age += dt;
            if (spark.age >= spark.life)
            {
                spark.age = 0f;
                spark.life = Random.Range(1f, 2.6f);
                spark.x = Random.Range(-70f, 70f);
                spark.drift = Random.Range(-40f, 40f);
                spark.rise = Random.Range(110f, 260f) * Mathf.Lerp(0.5f, 1f, grown);
                spark.image.enabled = Random.value < 0.15f + grown;
            }
            float t = spark.age / spark.life;
            spark.rect.anchoredPosition = new Vector2(spark.x + spark.drift * t + Mathf.Sin(spark.age * 5f + spark.drift) * 8f, spark.rise * spark.age);
            spark.image.color = new Color(1f, Mathf.Lerp(0.75f, 0.3f, t), 0.15f, (1f - t) * Mathf.Clamp01(t * 8f));
        }
    }
}

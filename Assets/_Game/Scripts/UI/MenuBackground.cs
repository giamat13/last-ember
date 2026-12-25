using LastEmber.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// Behind the main menu: the camp of the world played last, as it looked when the player stopped. A world from before
    /// the pictures gets a picture of its season and hour. With no world at all the menu's own campfire is seen.
    /// </summary>
    public class MenuBackground : MonoBehaviour
    {
        private const float FadeSeconds = 1.2f, ZoomSize = 0.05f, ZoomSeconds = 60f;
        private static readonly Color Light = new Color(0.8f, 0.8f, 0.8f, 1f);

        private RawImage picture;
        private AspectRatioFitter fit;
        private CanvasGroup group;
        private string shown;
        private float age;

        public static MenuBackground Create(RectTransform root)
        {
            var rect = UIFactory.Rect("CampBackground", root).Stretch();
            rect.SetAsFirstSibling();
            var back = rect.gameObject.AddComponent<MenuBackground>();
            back.group = rect.gameObject.AddComponent<CanvasGroup>();
            back.group.alpha = 0f;
            back.group.blocksRaycasts = false;
            back.picture = UIFactory.Rect("Picture", rect).Stretch().gameObject.AddComponent<RawImage>();
            back.picture.color = Light;
            back.fit = back.picture.gameObject.AddComponent<AspectRatioFitter>();
            back.fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            UIFactory.Image("Side", rect, new Color(0f, 0f, 0f, 0.85f), UIFactory.SideShade).rectTransform.Stretch(); // the buttons are on the left
            UIFactory.Image("Edges", rect, new Color(0f, 0f, 0f, 0.7f), UIFactory.Vignette).rectTransform.Stretch();
            rect.gameObject.SetActive(false); // no world yet: the fire of the menu stays in sight, not an empty picture
            return back;
        }

        /// <summary>Shows this world's camp (null = no world).</summary>
        public void Show(WorldRecord world)
        {
            string key = world == null ? null : world.id + world.savedAtUtc;
            if (key == shown) return;
            shown = key;
            if (picture.texture != null) Destroy(picture.texture);
            picture.texture = world == null || string.IsNullOrEmpty(world.savedAtUtc) ? null
                : WorldPictures.LoadFile(WorldPictures.Camp(WorldLibrary.FolderOf(world.id)))
                  ?? LoadingInfo.LoadPicture(GameClock.SeasonAt(world.totalHours, 0), (float)(world.totalHours % 24.0));
            picture.enabled = picture.texture != null;
            gameObject.SetActive(picture.enabled);
            if (picture.enabled) fit.aspectRatio = (float)picture.texture.width / picture.texture.height;
            age = 0f;
            group.alpha = 0f;
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(age / FadeSeconds);
            picture.rectTransform.localScale = Vector3.one * (1f + ZoomSize * (0.5f - 0.5f * Mathf.Cos(age / ZoomSeconds * Mathf.PI * 2f)));
        }

        private void OnDestroy()
        {
            if (picture != null && picture.texture != null) Destroy(picture.texture);
        }
    }
}

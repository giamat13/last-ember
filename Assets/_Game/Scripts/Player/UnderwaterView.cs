using UnityEngine;
using UnityEngine.UI;
using LastEmber.UI;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// What the player sees and hears with the head under water: a blue-green tint over the whole screen,
    /// murky fog and muffled sound. Its fog is set in LateUpdate, after TimeOfDay has set the day's fog.
    /// Added to the player at runtime by <see cref="PlayerContext"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerContext))]
    public class UnderwaterView : MonoBehaviour
    {
        private const int OverlaySortOrder = -5; // below the HUD and menus

        private PlayerContext ctx;
        private PlayerSettings settings;
        private Camera cam;
        private Canvas canvas;
        private Image tint;
        private AudioLowPassFilter muffle;
        private float amount; // 0 in air, 1 with the head under water
        private static readonly int MistId = Shader.PropertyToID("_LE_Mist");

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private void Start()
        {
            settings = ctx.Motor.Settings;
            cam = ctx.Camera;

            canvas = UIFactory.CreateCanvas("UnderwaterUI", OverlaySortOrder);
            var go = new GameObject("Tint", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            tint = go.GetComponent<Image>();
            tint.raycastTarget = false;
            tint.enabled = false;

            // The listener sits on the camera, so a filter there muffles every sound.
            if (cam != null)
            {
                muffle = cam.gameObject.AddComponent<AudioLowPassFilter>();
                muffle.cutoffFrequency = settings.underwaterMuffleCutoff;
                muffle.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (settings == null || cam == null) return;

            bool under = RiverWater.HasWater && cam.transform.position.y < RiverWater.Level;
            amount = Mathf.MoveTowards(amount, under ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, settings.underwaterFadeSeconds));
            Shader.SetGlobalVector(MistId, new Vector4(0f, 0f, amount));

            if (amount <= 0f)
            {
                tint.enabled = false;
                if (muffle != null) muffle.enabled = false;
                return;
            }

            // TimeOfDay has already set this frame's fog, so blending from it is stable.
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, settings.underwaterFogDensity, amount);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, settings.underwaterFogColor, amount);

            Color c = settings.underwaterTint;
            c.a *= amount;
            tint.color = c;
            tint.enabled = true;
            if (muffle != null) muffle.enabled = under;
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }
    }
}

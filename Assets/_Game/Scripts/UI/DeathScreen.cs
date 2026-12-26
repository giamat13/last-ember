using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Fades to black on death, says what killed you and how long you lasted, then lets you wake up.</summary>
    public class DeathScreen : MonoBehaviour
    {
        [SerializeField] private float fadeSeconds = 2.5f;

        private CanvasGroup group;
        private TextMeshProUGUI cause, days, sub;
        private Button wake, menu;
        private float diedAt = -1f;

        public bool Showing => diedAt >= 0f;

        public static DeathScreen Create(Transform parent)
        {
            var root = UIFactory.Rect("Death", parent).Stretch();
            var d = root.gameObject.AddComponent<DeathScreen>();
            d.group = root.gameObject.AddComponent<CanvasGroup>();
            d.group.alpha = 0f;
            d.group.blocksRaycasts = false;
            var bg = UIFactory.Image("Black", root, new Color(0f, 0f, 0f, 0.6f));
            bg.rectTransform.Stretch();
            bg.raycastTarget = true;
            UIStyle.ShadeFull(root);

            var stage = UIStyle.Stage(root);
            // the dead ash of a fire
            UIFactory.Image("Ash", stage, new Color(0.48f, 0.42f, 0.36f, 0.8f), UIFactory.Glow).At(710f, 200f, 180f, 90f);
            UIStyle.Heading(stage, Loc.Get("hud.dead"), 80f, TextAlignmentOptions.Center).At(100f, 300f, 1400f, 100f);
            d.cause = UIStyle.Words(stage, "", 24f, UIStyle.Ink, TextAlignmentOptions.Center);
            d.cause.At(100f, 420f, 1400f, 36f);
            d.days = UIStyle.Words(stage, "", 19f, UIStyle.Dim, TextAlignmentOptions.Center);
            d.days.At(100f, 466f, 1400f, 30f);
            d.sub = UIStyle.Words(stage, Loc.Get("hud.dead.sub"), 19f, UIStyle.Dim, TextAlignmentOptions.Center);
            d.sub.At(100f, 500f, 1400f, 30f);
            var row = UIStyle.Box("Buttons", stage, 100f, 590f, 1400f, 70f);
            UIFactory.HorizontalList(row, 20f * UIStyle.K, TextAnchor.MiddleCenter);
            d.wake = UIStyle.Go(row, "Wake", Loc.Get("hud.respawn"), () => GameManager.Instance?.Respawn(), 240f);
            d.menu = UIStyle.Plain(row, "Menu", Loc.Get("menu.mainmenu"), () => GameManager.Instance?.QuitToMenu(), 200f, 52f, 20f);
            root.gameObject.SetActive(true);
            return d;
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDied += OnDied;
            GameEvents.OnPlayerRespawned += OnRespawned;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDied -= OnDied;
            GameEvents.OnPlayerRespawned -= OnRespawned;
        }

        private void OnDied()
        {
            diedAt = Time.unscaledTime;
            var ctx = PlayerContext.Local;
            string key = ctx != null ? ctx.Vitals.LastDamageType.ToString() : "Generic";
            if (ctx != null && ctx.Vitals.LastDamageType == DamageType.Animal && !string.IsNullOrEmpty(ctx.Vitals.LastAttacker))
                key += "." + ctx.Vitals.LastAttacker;
            cause.text = Loc.Get("death." + key);
            int survived = GameManager.Instance != null ? GameManager.Instance.DaysSurvived : 0;
            days.text = Loc.Format("hud.days", survived);
            wake.gameObject.SetActive(false);
            menu.gameObject.SetActive(false);
            if (GameSession.Level.oneLife) sub.text = Loc.Get("hud.dead.sub.oneLife");
        }

        private void OnRespawned()
        {
            diedAt = -1f;
        }

        private void Update()
        {
            if (diedAt < 0f)
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 1.5f);
                group.blocksRaycasts = false;
                return;
            }
            float t = (Time.unscaledTime - diedAt) / fadeSeconds;
            group.alpha = Mathf.Clamp01(t);
            group.blocksRaycasts = true;
            if (t > 1.2f)
            {
                // one life: there is no waking up, only the menu
                if (!menu.gameObject.activeSelf) { wake.gameObject.SetActive(!GameSession.Level.oneLife); menu.gameObject.SetActive(true); }
            }
        }
    }
}

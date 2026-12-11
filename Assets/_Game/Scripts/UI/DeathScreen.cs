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
        private TextMeshProUGUI cause, days;
        private Button wake;
        private float diedAt = -1f;

        public bool Showing => diedAt >= 0f;

        public static DeathScreen Create(Transform parent)
        {
            var root = UIFactory.Rect("Death", parent).Stretch();
            var d = root.gameObject.AddComponent<DeathScreen>();
            d.group = root.gameObject.AddComponent<CanvasGroup>();
            d.group.alpha = 0f;
            d.group.blocksRaycasts = false;
            var bg = UIFactory.Image("Black", root, new Color(0f, 0f, 0f, 0.92f));
            bg.rectTransform.Stretch();
            bg.raycastTarget = true;

            var col = UIFactory.Rect("Column", root);
            col.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 420f));
            UIFactory.VerticalList(col, 16f);
            var title = UIFactory.Text("Title", col, Loc.Get("hud.dead"), 64f, new Color(0.85f, 0.3f, 0.25f));
            title.rectTransform.sizeDelta = new Vector2(900f, 90f);
            d.cause = UIFactory.Text("Cause", col, "", 28f, UIFactory.Ink);
            d.cause.rectTransform.sizeDelta = new Vector2(900f, 40f);
            d.days = UIFactory.Text("Days", col, "", 22f, UIFactory.InkDim);
            d.days.rectTransform.sizeDelta = new Vector2(900f, 34f);
            var sub = UIFactory.Text("Sub", col, Loc.Get("hud.dead.sub"), 22f, UIFactory.InkDim);
            sub.rectTransform.sizeDelta = new Vector2(900f, 34f);
            d.wake = UIFactory.Button("Wake", col, Loc.Get("hud.respawn"), () => GameManager.Instance?.Respawn());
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
            if (t > 1.2f && !wake.gameObject.activeSelf) wake.gameObject.SetActive(true);
        }
    }
}

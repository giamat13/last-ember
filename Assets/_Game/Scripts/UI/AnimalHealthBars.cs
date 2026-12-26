using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Player;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>A small health bar above every hurt animal or person you can see nearby (none while it is unhurt, user 2026-12-17).</summary>
    public class AnimalHealthBars : MonoBehaviour
    {
        [SerializeField] private float range = 30f;
        [Tooltip("Extra range (part of the base) at full Perception.")]
        [SerializeField] private float perceptionBonus = 0.5f;
        [SerializeField] private float above = 0.25f;
        [Tooltip("At or above this share of its health an animal counts as unhurt and shows no bar.")]
        [Range(0.9f, 1f)] [SerializeField] private float unhurtShare = 0.999f;

        private readonly List<(RectTransform back, RectTransform fill)> bars = new List<(RectTransform, RectTransform)>();

        private void LateUpdate()
        {
            int used = 0;
            var ctx = PlayerContext.Local;
            var cam = Camera.main;
            if (ctx != null && cam != null && !ctx.InputBlocked && !ctx.Asleep)
            {
                float reach = range * (1f + ctx.Skills.Model.Perception01 * perceptionBonus);
                Vector3 eye = cam.transform.position;
                foreach (var animal in AnimalBrain.All)
                    if (!animal.IsDead) Show(animal, animal.Health01);
                foreach (var person in PersonBrain.All)
                    if (!person.IsDead) Show(person, person.Data.health / TribeSettings.Instance.maxHealth);

                void Show(Component who, float health01)
                {
                    if (!who.gameObject.activeInHierarchy || health01 >= unhurtShare) return;
                    if ((who.transform.position - eye).sqrMagnitude > reach * reach) return;
                    var body = who.GetComponentInChildren<Collider>();
                    if (body == null) return;
                    var bounds = body.bounds;
                    var top = new Vector3(bounds.center.x, bounds.max.y + above, bounds.center.z);
                    var v = cam.WorldToViewportPoint(top);
                    if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return;
                    // Hidden behind a tree or a hill: the bar must not give it away.
                    if (Physics.Linecast(eye, top, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && !hit.transform.IsChildOf(who.transform) && !hit.transform.IsChildOf(ctx.transform)) return;

                    if (used == bars.Count) bars.Add(NewBar());
                    var (back, fill) = bars[used++];
                    back.gameObject.SetActive(true);
                    back.anchorMin = back.anchorMax = v;
                    fill.anchorMax = new Vector2(Mathf.Clamp01(health01), 1f);
                }
            }
            for (int i = used; i < bars.Count; i++) bars[i].back.gameObject.SetActive(false);
        }

        private (RectTransform, RectTransform) NewBar()
        {
            var back = UIFactory.Image("AnimalHealth", transform, new Color(0f, 0f, 0f, 0.55f)).rectTransform;
            back.sizeDelta = new Vector2(64f, 7f);
            Image fill = UIFactory.Image("Fill", back, UIFactory.Ember);
            var f = fill.rectTransform;
            f.anchorMin = Vector2.zero;
            f.offsetMin = f.offsetMax = Vector2.zero;
            return (back, f);
        }
    }
}

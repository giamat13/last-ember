using UnityEngine;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.Core
{
    /// <summary>
    /// A rare thing left in the world for good (the meteor crater, the eclipse handprint): it has a name and a
    /// rarity when looked at, and nothing to take. Far away it is hidden.
    /// </summary>
    public class RareMark : MonoBehaviour, IInteractable
    {
        [Tooltip("Loc key of its name.")]
        [SerializeField] private string nameKey = "rare.crater";
        [SerializeField] private Rarity rarity = Rarity.VeryRare;
        [Tooltip("Beyond this distance (m) from the player it is not drawn.")]
        [SerializeField] private float showDistance = 300f;
        [Tooltip("Smoke that rises from it for this many game hours after it was made (0 = none).")]
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private float smokeHours = 36f;

        private Renderer[] renderers;
        private bool shown = true;

        public double MadeAtHours { get; set; }
        public Rarity Rarity { get => rarity; set => rarity = value; }

        private void Awake() => renderers = GetComponentsInChildren<Renderer>(true);

        private void Update()
        {
            var p = PlayerContext.Local;
            bool near = p == null || (p.transform.position - transform.position).sqrMagnitude < showDistance * showDistance;
            if (near != shown)
            {
                shown = near;
                foreach (var r in renderers) if (r != null) r.enabled = near;
            }
            if (smoke == null) return;
            bool smoking = near && GameClock.TotalHours - MadeAtHours < smokeHours;
            if (smoking && !smoke.isPlaying) smoke.Play();
            else if (!smoking && smoke.isEmitting) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        public string GetDisplayName(PlayerContext player) => RarityText.Tagged(Loc.Get(nameKey), rarity);
        public string GetActionLabel(PlayerContext player) => null;
        public float GetHoldSeconds(PlayerContext player) => 0f;
        public void Interact(PlayerContext player) { }
    }
}

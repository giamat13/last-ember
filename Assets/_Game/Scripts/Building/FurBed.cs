using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.Building
{
    /// <summary>
    /// A bed of grass under a hide. Sleeping on it rests you fully, saves the game and makes it the place you wake
    /// after dying (#50, #55). The sleep itself is <see cref="PlayerSleep"/>.
    /// </summary>
    public class FurBed : MonoBehaviour, IInteractable
    {
        [Tooltip("Height (m) of the top of the bed above its origin: where the sleeper's feet go.")]
        [SerializeField] private float lieHeight = 0.12f;

        public string GetDisplayName(PlayerContext p) => Loc.Get("name.furbed");

        public string GetActionLabel(PlayerContext p) => p.Sleep != null && !p.Sleep.Asleep ? Loc.Get("hud.sleep") : null;

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p) =>
            p.Sleep.SleepInBed(transform.position + Vector3.up * lieHeight, transform.eulerAngles.y);
    }
}

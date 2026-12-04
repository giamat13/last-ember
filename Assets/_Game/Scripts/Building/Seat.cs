using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.Building
{
    /// <summary>A stone to sit on by the fire (#187). The sitting itself is <see cref="PlayerSeat"/>.</summary>
    public class Seat : MonoBehaviour, IInteractable
    {
        [Tooltip("Height (m) of the sitting surface above the origin.")]
        public float seatHeight = 0.42f;

        public string GetDisplayName(PlayerContext p) => Loc.Get("name.seat");

        public string GetActionLabel(PlayerContext p) =>
            p.Seat == null || p.Asleep ? null : Loc.Get(p.Seat.Seated ? "hud.standup" : "hud.sit");

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            if (p.Seat.Seated) p.Seat.StandUp();
            else p.Seat.SitOn(transform.position + Vector3.up * seatHeight);
        }
    }
}

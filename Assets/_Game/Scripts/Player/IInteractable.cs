namespace LastEmber.Player
{
    /// <summary>Something the player can look at and press E on.</summary>
    public interface IInteractable
    {
        /// <summary>Short name shown when looking at it up close (no floating markers).</summary>
        string GetDisplayName(PlayerContext player);
        /// <summary>Action label, e.g. "Take". Null = no action available.</summary>
        string GetActionLabel(PlayerContext player);
        /// <summary>Seconds E must be held. 0 = press.</summary>
        float GetHoldSeconds(PlayerContext player);
        void Interact(PlayerContext player);
    }
}

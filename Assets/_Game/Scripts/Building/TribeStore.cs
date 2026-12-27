using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.Building
{
    /// <summary>
    /// The tribe's store (#74): much more room than a basket. Beside a tribe fire only that tribe's members use it;
    /// the people of the camp bring to it and take from it like from a basket.
    /// </summary>
    public class TribeStore : Basket
    {
        public const string RecipeId = "tribe_store";
        [SerializeField] private int slots = 48;

        /// <summary>The one whose window was opened last (the window can move it).</summary>
        public static GameObject Opened { get; private set; }

        protected override int Slots => slots;
        protected override string Kind => RecipeId;

        // BuildMode registers it, and its goods stay inside: no heap to show
        protected override void Setup() { }
        protected override void ShowContents() { }

        public override string GetDisplayName(PlayerContext p) => Loc.Get("name.tribestore");

        public override string GetActionLabel(PlayerContext p) =>
            Loc.Get(TribeFire.Allows(transform.position, GameSession.MyKey()) ? "hud.store.open" : "hud.store.closed");

        public override void Interact(PlayerContext p)
        {
            if (!TribeFire.Allows(transform.position, GameSession.MyKey()))
            {
                GameEvents.Message(Loc.Get("msg.store.notyours"), MessageKind.Denied);
                return;
            }
            Opened = gameObject;
            GameEvents.StoreRequested(Contents);
        }
    }
}

using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using Unity.Netcode;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Pressing E on another player opens the swap window. From there you can also tell them all you know
    /// (each player's knowledge is their own): your ideas (recipes) and which foods you have learned.
    /// Lives next to CoopAvatar; only other players can be talked to.
    /// </summary>
    public class CoopTeaching : NetworkBehaviour, IInteractable
    {
        [SerializeField] private Vector3 colliderCenter = new Vector3(0f, 0.9f, 0f);
        [SerializeField, Min(0.1f)] private float colliderRadius = 0.35f;
        [SerializeField, Min(0.5f)] private float colliderHeight = 1.75f;

        private CoopAvatar avatar;

        public override void OnNetworkSpawn()
        {
            avatar = GetComponent<CoopAvatar>();
            if (IsOwner) return;
            // Something to aim at and hit (players can't walk through each other).
            var c = gameObject.AddComponent<CapsuleCollider>();
            c.center = colliderCenter;
            c.radius = colliderRadius;
            c.height = colliderHeight;
        }

        public string GetDisplayName(PlayerContext player) => avatar != null ? avatar.PlayerName : "";
        public string GetActionLabel(PlayerContext player) => IsOwner || avatar == null || avatar.Down || avatar.Sleeping ? null : Loc.Get("hud.person.talk");

        public float GetHoldSeconds(PlayerContext player) => 0f;

        public void Interact(PlayerContext player)
        {
            if (GetActionLabel(player) != null) CoopTrade.Open(avatar);
        }

        public void Tell()
        {
            if (IsOwner) return;
            string from = string.IsNullOrEmpty(Cloud.UserName) ? Loc.Get("coop.noname") : Cloud.UserName;
            HearRpc(from, Knowledge.Mine());
            GameEvents.Message(Loc.Format("coop.told", avatar.PlayerName));
        }

        // Runs on the computer of the player being told.
        [Rpc(SendTo.Owner)]
        private void HearRpc(string from, string knowledge)
        {
            if (PlayerContext.Local == null) return;
            int learned = Knowledge.HearMyself(knowledge);
            GameEvents.Message(learned > 0 ? Loc.Format("coop.heard", from, learned) : Loc.Format("coop.heard.none", from));
        }
    }
}

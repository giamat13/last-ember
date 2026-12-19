using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Digging anywhere on the ground with a digging stick in hand: hold E on bare terrain for a clump of earth (mud).
    /// Shared by every spot; PlayerInteractor offers it only when nothing else is looked at.
    /// </summary>
    public class GroundDig : IInteractable
    {
        public static readonly GroundDig Instance = new GroundDig();

        private const string ToolId = "digging_stick";
        private const string YieldId = "mud";
        private const float HoldSeconds = 4f;
        private const float StaminaCost = 6f;

        public static bool TryAim(PlayerContext p, Transform cam, float distance, LayerMask mask, out RaycastHit hit)
        {
            hit = default;
            var held = p.HeldItem;
            if (held == null || held.id != ToolId) return false;
            return Physics.Raycast(cam.position, cam.forward, out hit, distance, mask, QueryTriggerInteraction.Ignore)
                && hit.collider is TerrainCollider;
        }

        public string GetDisplayName(PlayerContext p) => Loc.Get("dig.ground");
        public string GetActionLabel(PlayerContext p) => Loc.Get("hud.dig");
        public float GetHoldSeconds(PlayerContext p) => HoldSeconds / p.Skills.Model.GatherSpeed;

        public void Interact(PlayerContext p)
        {
            if (!p.Vitals.Model.TrySpendStamina(StaminaCost)) return;
            var item = p.Bag.Database.Get(YieldId);
            if (item == null || p.Bag.Give(item, 1) <= 0) return;
            GameEvents.SkillPractice(Skill.Strength, "dig");
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, p.transform.position, 0.6f);
        }
    }
}

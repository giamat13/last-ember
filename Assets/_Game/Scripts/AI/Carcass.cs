using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>A dead animal. Butcher it with a sharp edge (hold E) for meat and other parts. Rots away after a while.</summary>
    public class Carcass : MonoBehaviour, IInteractable
    {
        [SerializeField] private float rotGameHours = 36f;

        private AnimalBrain animal;
        private double diedAt;

        public double DiedAtHour
        {
            get => diedAt;
            set => diedAt = value;
        }

        public void Init(AnimalBrain brain)
        {
            animal = brain;
            diedAt = GameClock.TotalHours;
        }

        private void Update()
        {
            if (animal != null && GameClock.TotalHours - diedAt > rotGameHours) animal.Despawn();
        }

        public static bool HasCuttingTool(PlayerContext p)
        {
            var inv = p.Bag.Inventory;
            foreach (var s in inv.Slots)
                if (s != null && s.item != null && (s.item.toolType == ToolType.SharpStone || s.item.toolType == ToolType.Knife))
                    return true;
            return false;
        }

        /// <summary>What butchering this kind gives; what does not fit the bag is left on the ground.</summary>
        public static void GiveDrops(PlayerContext p, AnimalDefinition kind, Vector3 at)
        {
            foreach (var d in kind.DropsFor(GameClock.Season))
                if (d.item != null && d.count > 0)
                {
                    int given = p.Bag.Give(d.item, d.count);
                    if (given < d.count)
                        WorldItem.Spawn(new ItemStack(d.item, d.count - given, GameClock.TotalHours), at + Vector3.up * 0.4f, Quaternion.identity);
                }
            PlayerAudio.Play(PlayerAudio.Sfx.HitFlesh, 0.5f);
        }

        public string GetDisplayName(PlayerContext p) => animal != null ? Loc.Format("name.dead", animal.Definition.displayName) : "Carcass";

        public string GetActionLabel(PlayerContext p) => Loc.Get("hud.butcher");

        public float GetHoldSeconds(PlayerContext p) =>
            animal != null && HasCuttingTool(p) ? animal.Definition.butcherSeconds / p.Skills.Model.GatherSpeed : 0f; // practised hands butcher faster

        public void Interact(PlayerContext p)
        {
            if (animal == null) return;
            if (!HasCuttingTool(p)) { GameEvents.Message(Loc.Get("msg.neededge"), MessageKind.Denied); return; }
            GiveDrops(p, animal.Definition, transform.position);
            GameEvents.Message(Loc.Format("msg.butchered", animal.Definition.displayName));
            animal.Despawn();
        }
    }
}

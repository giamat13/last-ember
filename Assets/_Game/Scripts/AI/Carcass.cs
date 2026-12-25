using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>A dead animal. Butcher it with a sharp edge (hold E) for meat and other parts. Rots away after a while.</summary>
    public class Carcass : MonoBehaviour, IInteractable, IKeepsProgress
    {
        [SerializeField] private float rotGameHours = 36f;

        private const string ArrowId = "arrow";

        /// <summary>Which of the drops: all at once (a trap), the skin first, or the rest once it is skinned (#53).</summary>
        public enum Part { All, SkinOnly, WithoutSkin }

        private AnimalBrain animal;
        private double diedAt;

        /// <summary>Skinned already: the next cut butchers the rest.</summary>
        public bool Skinned { get; set; }

        /// <summary>How far the current cut got before you stopped.</summary>
        public float Progress { get; set; }

        private bool HasSkin => animal != null && System.Linq.Enumerable.Any(animal.Definition.DropsFor(GameClock.Season), d => d.item != null && d.item.isSkin && d.count > 0);
        private bool SkinNext => !Skinned && HasSkin;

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

        public static bool HasCuttingTool(PlayerContext p) => HasEdge(p.Bag.Inventory);

        public static bool HasEdge(Inventory inv)
        {
            foreach (var s in inv.Slots)
                if (s != null && s.item != null && (s.item.toolType == ToolType.SharpStone || s.item.toolType == ToolType.Knife))
                    return true;
            return false;
        }

        private static bool HasKnife(Inventory bag) =>
            System.Linq.Enumerable.Any(bag.Slots, s => s != null && s.item != null && s.item.toolType == ToolType.Knife);

        // a plain sharp stone skins too, only slower than a knife
        private float SkinToolFactor(Inventory bag) => SkinNext && !HasKnife(bag) ? animal.Definition.stoneSkinFactor : 1f;

        /// <summary>What butchering this kind gives; what does not fit the bag is left on the ground.</summary>
        public static void GiveDrops(Taker p, AnimalDefinition kind, Vector3 at, Part part = Part.All)
        {
            foreach (var d in kind.DropsFor(GameClock.Season))
                if (d.item != null && d.count > 0 && (part == Part.All || (part == Part.SkinOnly) == d.item.isSkin))
                {
                    int given = p.Give(d.item, d.count);
                    if (given < d.count)
                        WorldItem.Spawn(new ItemStack(d.item, d.count - given, GameClock.TotalHours), at + Vector3.up * 0.4f, Quaternion.identity);
                }
            PlayerAudio.PlayAt(PlayerAudio.Sfx.HitFlesh, at, 0.5f);
        }

        public string GetDisplayName(PlayerContext p) => animal != null ? Loc.Format("name.dead", animal.Definition.Title) : Loc.Get("name.carcass");

        /// <summary>A dead pup is carried, not butchered.</summary>
        private bool DeadPup => animal is CompanionBrain c && !c.IsAdult;

        public string GetActionLabel(PlayerContext p) => Loc.Get(DeadPup ? "hud.pup.pickup" : SkinNext ? "hud.skin" : "hud.butcher");

        public float GetHoldSeconds(PlayerContext p) =>
            animal != null && !DeadPup && HasCuttingTool(p) ? CutSeconds(p.Bag.Inventory, p.Skills.Model) : 0f;

        /// <summary>One of your people can cut it up (a dead pup is yours to carry).</summary>
        public bool CanCut => animal != null && animal.IsDead && !DeadPup;

        /// <summary>Real seconds the next cut takes.</summary>
        public float CutSeconds(Inventory bag, SkillModel skills) =>
            animal.Definition.butcherSeconds * (SkinNext ? animal.Definition.skinShare : HasSkin ? 1f - animal.Definition.skinShare : 1f) * SkinToolFactor(bag) / skills.GatherSpeed; // practised hands cut faster

        public void Interact(PlayerContext p)
        {
            if (animal == null) return;
            if (DeadPup)
            {
                var spawner = FindAnyObjectByType<AnimalSpawner>();
                if (spawner != null) spawner.PickUp((CompanionBrain)animal, p);
                return;
            }
            if (!HasCuttingTool(p)) { GameEvents.Message(Loc.Get("msg.neededge"), MessageKind.Denied); return; }
            Cut(Taker.Of(p));
        }

        /// <summary>The skin first, then the rest. True while there is more to cut.</summary>
        public bool Cut(Taker p)
        {
            Progress = 0f;
            if (SkinNext)
            {
                GiveDrops(p, animal.Definition, transform.position, Part.SkinOnly);
                Skinned = true;
                if (p.You) GameEvents.Message(Loc.Format("msg.skinned", animal.Definition.Title));
                return true;
            }
            GiveDrops(p, animal.Definition, transform.position, HasSkin ? Part.WithoutSkin : Part.All);
            var arrow = animal.StuckArrows > 0 ? p.Items.Get(ArrowId) : null;
            if (arrow != null)
            {
                int given = p.Give(arrow, animal.StuckArrows);
                if (given < animal.StuckArrows)
                    WorldItem.Spawn(new ItemStack(arrow, animal.StuckArrows - given, GameClock.TotalHours), transform.position + Vector3.up * 0.4f, Quaternion.identity);
            }
            if (p.You) GameEvents.Message(arrow != null ? Loc.Format("msg.butchered.arrows", animal.Definition.Title, animal.StuckArrows) : Loc.Format("msg.butchered", animal.Definition.Title));
            animal.Despawn();
            return false;
        }
    }
}

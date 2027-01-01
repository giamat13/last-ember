using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.World
{
    /// <summary>
    /// Open water (rivers and lakes). All water in the world lies at one level, set by the world streamer.
    /// Each water surface carries this component so the player can drink by looking at it and pressing E.
    /// </summary>
    public class RiverWater : MonoBehaviour, IInteractable
    {
        [Tooltip("Message when drinking here (empty = river water, or ice in winter).")]
        [SerializeField] private string drinkMessageKey = "";
        [Tooltip("A warm spring: a cup filled here comes up warm (#28).")]
        [SerializeField] private bool warmSpring;

        /// <summary>Height of every river and lake (m). Negative infinity when the scene has no water.</summary>
        public static float Level { get; set; } = float.NegativeInfinity;

        public static bool HasWater => !float.IsNegativeInfinity(Level);

        /// <summary>Tells still water (lake) from flowing river at a point; set by the world. Unset = river.</summary>
        public static System.Func<Vector3, bool> LakeTest { get; set; }

        public static bool IsLakeAt(Vector3 p) => LakeTest != null && LakeTest(p);

        /// <summary>Still water inside a bog (set by the world).</summary>
        public static System.Func<Vector3, bool> BogTest;
        public static bool IsBogAt(Vector3 p) => BogTest != null && BogTest(p);

        /// <summary>The river current at a point (m/s, flat), set by the world. Unset = no current anywhere.</summary>
        public static System.Func<Vector3, Vector3> FlowTest { get; set; }

        /// <summary>The current carrying anything in the water here; nothing under the ice or on dry land.</summary>
        public static Vector3 FlowAt(Vector3 p) =>
            FlowTest == null || FrozenAt(p) || p.y > Level ? Vector3.zero : FlowTest(p);

        /// <summary>Debug: forces the ice on (true) or off (false); null = by season.</summary>
        public static bool? FreezeOverride { get; set; }

        /// <summary>All open water (rivers, lakes, bogs) is ice in winter. Hot springs are not part of it.</summary>
        public static bool Frozen => HasWater && (FreezeOverride ?? GameClock.Season == Season.Winter);

        /// <summary>Ice at this point (frozen, and no hole broken here).</summary>
        public static bool FrozenAt(Vector3 p) => Frozen && !IceHoles.InHole(p);

        /// <summary>Depth of liquid water above a point's feet (0 when dry or on the ice).</summary>
        public static float DepthAt(Vector3 feet) => FrozenAt(feet) ? 0f : BedDepthAt(feet);

        /// <summary>Depth below the water level, ice or not (for things that must not stand where water returns in spring).</summary>
        public static float BedDepthAt(Vector3 feet) => HasWater ? Mathf.Max(0f, Level - feet.y) : 0f;

        // --- Drinking ---
        private WaterSource SourceAt(Vector3 p) =>
            warmSpring ? WaterSource.Spring : IsBogAt(p) ? WaterSource.Bog : IsLakeAt(p) ? WaterSource.Lake : WaterSource.River;

        public string GetDisplayName(PlayerContext p)
        {
            var source = SourceAt(p.Interactor.CurrentPoint);
            return Loc.Get(source == WaterSource.Bog ? "name.water.bog" : source == WaterSource.Lake ? "name.water.lake" : "name.water");
        }
        public string GetActionLabel(PlayerContext p)
        {
            if (FishingSystem.IsRod(p.HeldItem)) return p.Fishing.CanCast ? Loc.Get("hud.cast") : null;
            if (EmptyCup(p)) return Loc.Get("hud.cup.fill");
            return p.Vitals.Model.Thirst < VitalsModel.Max - 1f ? Loc.Get("hud.drink") : null;
        }

        public float GetHoldSeconds(PlayerContext p) => FishingSystem.IsRod(p.HeldItem) || EmptyCup(p) ? 0f : p.Vitals.Settings.drinkHoldSeconds;

        private static bool EmptyCup(PlayerContext p)
        {
            var held = p.Equipment.HeldStack;
            return held != null && held.item != null && held.item.isCup && !held.cup.filled;
        }

        public void Interact(PlayerContext p)
        {
            if (FishingSystem.IsRod(p.HeldItem)) { p.Fishing.TryCast(p.Interactor.CurrentPoint); return; }
            var source = SourceAt(p.Interactor.CurrentPoint);
            if (EmptyCup(p))
            {
                var tea = p.Bag.Database.Tea;
                p.GetComponent<PlayerCups>().Fill(warmSpring ? tea.springWaterC : FrozenAt(p.transform.position) ? tea.iceWaterC : tea.riverWaterC, source);
                return;
            }
            p.Vitals.DrinkWater(source);
            PlayerAudio.Play(PlayerAudio.Sfx.Drink);
            string key = drinkMessageKey != "" ? drinkMessageKey : FrozenAt(p.transform.position) ? "msg.drink.ice"
                : source == WaterSource.Bog ? "msg.drink.bog" : source == WaterSource.Lake ? "msg.drink.lake" : "msg.drink";
            GameEvents.Message(Loc.Get(key));
        }
    }
}

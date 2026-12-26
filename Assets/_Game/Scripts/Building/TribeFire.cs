using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.Building
{
    /// <summary>
    /// The fire a tribe gathers at. A player who uses it joins its tribe (one tribe at a time); stores near it open
    /// only to that tribe. Otherwise it is a campfire like any other.
    /// </summary>
    public class TribeFire : Campfire
    {
        public const string RecipeId = "tribe_fire";
        public const float Reach = 30f; // m around the fire that are the tribe's ground

        public static readonly List<TribeFire> All = new List<TribeFire>();
        private readonly List<string> members = new List<string>(); // as GameSession.MyKey says it; "" = the world's runner

        protected override void OnEnable() { base.OnEnable(); All.Add(this); }
        protected override void OnDisable() { base.OnDisable(); All.Remove(this); }

        public static TribeFire Near(Vector3 at, float reach = Reach)
        {
            TribeFire best = null;
            float bestSq = reach * reach;
            foreach (var f in All)
            {
                float sq = (f.transform.position - at).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = f; }
            }
            return best;
        }

        /// <summary>May this player use what stands here? Ground of no tribe is open to all.</summary>
        public static bool Allows(Vector3 at, string player)
        {
            var fire = Near(at);
            return fire == null || fire.Has(player);
        }

        public bool Has(string player) => members.Contains(player ?? "");

        public void Join(string player)
        {
            player = player ?? "";
            foreach (var other in All)
                if (other != this && other.members.Remove(player)) other.Share();
            if (!members.Contains(player)) members.Add(player);
            Share();
        }

        public override void Capture(StructureSave s)
        {
            base.Capture(s);
            s.members = new List<string>(members);
        }

        public override void Restore(StructureSave s)
        {
            base.Restore(s);
            members.Clear();
            if (s.members != null) members.AddRange(s.members);
            // a fire just raised by another player: its builder is its first member
            if (members.Count == 0 && s.recipe == RecipeId) members.Add(s.by ?? "");
        }

        public override string GetDisplayName(PlayerContext p) => Loc.Format("name.tribefire", base.GetDisplayName(p));

        public override string GetActionLabel(PlayerContext p) =>
            Has(GameSession.MyKey()) ? base.GetActionLabel(p) : Loc.Get("hud.tribe.join");

        public override float GetHoldSeconds(PlayerContext p) => Has(GameSession.MyKey()) ? base.GetHoldSeconds(p) : 0f;

        public override void Interact(PlayerContext p)
        {
            if (Has(GameSession.MyKey())) { base.Interact(p); return; }
            Join(GameSession.MyKey());
            GameEvents.Message(Loc.Get("msg.tribe.joined"));
        }
    }
}

using UnityEngine;
using LastEmber.Core;
using LastEmber.Survival;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Digging anywhere on the ground with a digging stick in hand: hold E on bare terrain for a clump of earth (mud), now and then with an edible root (#106).
    /// Shared by every spot; PlayerInteractor offers it only when nothing else is looked at.
    /// Stony ground (rock or gravel) needs no tool: press E for a loose stone.
    /// </summary>
    public class GroundDig : IInteractable
    {
        public static readonly GroundDig Instance = new GroundDig();

        private const string ToolId = "digging_stick";
        private const string YieldId = "mud";
        private const string RootId = "wild_root";
        private const float HoldSeconds = 4f;
        private const float StaminaCost = 6f;
        private const string StoneId = "stone";
        private const float StoneStaminaCost = 2f;
        private const string FlintId = "flint";
        private bool stony; // what TryAim is looking at

        public static bool TryAim(PlayerContext p, Transform cam, float distance, LayerMask mask, out RaycastHit hit)
        {
            hit = default;
            if (!Physics.Raycast(cam.position, cam.forward, out hit, distance, mask, QueryTriggerInteraction.Ignore)
                || !(hit.collider is TerrainCollider)) return false;
            Instance.stony = TerrainSurface.IsRocky(hit.collider.GetComponent<Terrain>(), hit.point);
            return Instance.stony || p.HeldItem != null && p.HeldItem.id == ToolId;
        }

        public string GetDisplayName(PlayerContext p) => Loc.Get(stony ? "ground.stony" : "dig.ground");
        public string GetActionLabel(PlayerContext p) => Loc.Get(stony ? "hud.stones" : "hud.dig");
        public float GetHoldSeconds(PlayerContext p) => stony ? 0f : HoldSeconds / p.Skills.Model.GatherSpeed;

        public void Interact(PlayerContext p)
        {
            if (stony) { TakeStones(p); return; }
            if (!p.Vitals.Model.TrySpendStamina(StaminaCost)) return;
            var item = p.Bag.Database.Get(YieldId);
            if (item == null || p.Bag.Give(item, 1) <= 0) return;
            GameEvents.SkillPractice(Skill.Strength, "dig");
            FindRoot(p);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, p.transform.position, 0.6f);
        }

        private static void TakeStones(PlayerContext p)
        {
            if (!p.Vitals.Model.TrySpendStamina(StoneStaminaCost)) return;
            var stone = p.Bag.Database.Get(StoneId);
            // a good gatherer now and then comes up with two
            int count = Random.value < p.Skills.Model.ExtraYieldChance ? 2 : 1;
            if (stone == null || p.Bag.Give(stone, count) <= 0) return;
            GameEvents.SkillPractice(Skill.Gathering, StoneId);
            // now and then a flint lies among them
            var flint = p.Bag.Database.Get(FlintId);
            if (flint != null && Random.value < p.Vitals.Settings.stonyFlintChance + p.Skills.Model.ExtraYieldChance && p.Bag.Give(flint, 1) > 0)
                GameEvents.Message(Loc.Get("msg.ground.flint"));
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, p.transform.position, 0.6f);
        }

        private static void FindRoot(PlayerContext p)
        {
            var noise = WorldStreamer.Instance != null ? WorldStreamer.Instance.Noise : null;
            if (noise == null) return;
            var at = p.transform.position;
            float chance = RootChance(p.Vitals.Settings, noise.BiomeAt(at.x, at.z), GameClock.Season, p.Skills.Model.ExtraYieldChance);
            var root = p.Bag.Database.Get(RootId);
            if (root == null || Random.value >= chance || p.Bag.Give(root, 1) <= 0) return;
            GameEvents.SkillPractice(Skill.Gathering, RootId);
            GameEvents.Message(Loc.Get("msg.dig.root"));
        }

        /// <summary>Roots are thin on the cold high ground and hard to reach in frozen earth; a good gatherer finds more.</summary>
        public static float RootChance(SurvivalSettings s, Biome biome, Season season, float extraYield)
        {
            float chance = s.rootDigChance + extraYield;
            if (biome == Biome.Mountains) chance *= s.rootMountainFactor;
            else if (biome == Biome.Tundra) chance *= s.rootTundraFactor;
            return season == Season.Winter ? chance * s.rootWinterFactor : chance;
        }
    }
}

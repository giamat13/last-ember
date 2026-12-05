using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Lets the player break branches off the trees of one terrain chunk: look at a trunk and hold E for a stick.
    /// A tree has only a few branches within reach. Holding a sharp tool, E carves a drawing into the bark instead.
    /// </summary>
    public class TreeBranches : MonoBehaviour, IPointInteractable
    {
        private WorldGenSettings settings;
        private ChunkData data;
        private float[] radii;
        private BarkProfile[] barks;
        private int seed;
        private Dictionary<int, int> broken;
        private readonly Dictionary<int, Tree> trees = new Dictionary<int, Tree>();
        private Vector3 lastPoint;

        public void Init(WorldGenSettings worldSettings, int worldSeed, ChunkData chunk, float[] trunkRadii,
            BarkProfile[] barkProfiles, Dictionary<int, int> brokenPerTree)
        {
            barks = barkProfiles;
            settings = worldSettings; seed = worldSeed; data = chunk; radii = trunkRadii; broken = brokenPerTree;
        }

        public IInteractable At(Vector3 point)
        {
            if (data == null || point.y - data.HeightAt(point.x, point.z) < settings.trunkAimMinHeight) return null;
            int i = TreeTrunks.IndexAt(data.trees, data.origin, settings.chunkSize, radii, point, settings.trunkAimSlack);
            if (i < 0) return null;
            lastPoint = point;
            if (!trees.TryGetValue(i, out var tree)) trees[i] = tree = new Tree(this, i);
            return tree;
        }

        private int BranchesLeft(int tree)
        {
            broken.TryGetValue(tree, out int gone);
            var chunk = new Vector2Int(data.cx, data.cz);
            return TreeTrunks.BranchCount(seed, chunk, tree, settings.minBranchesPerTree, settings.maxBranchesPerTree) - gone;
        }

        /// <summary>Straight out from the trunk's axis through the point looked at.</summary>
        private Vector3 OutFromTrunk(int tree, Vector3 point)
        {
            var t = data.trees[tree];
            var axis = new Vector3(data.origin.x + t.position.x * settings.chunkSize, point.y, data.origin.z + t.position.z * settings.chunkSize);
            var dir = point - axis;
            return dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
        }

        private static bool CanCarve(PlayerContext p)
        {
            var tool = p.HeldItem != null ? p.HeldItem.toolType : ToolType.None;
            return (tool == ToolType.SharpStone || tool == ToolType.Knife) && p.TryGetComponent<TreeCarvings>(out _);
        }

        /// <summary>A branch comes with its leaves or needles; birch is bare in winter. Gathering skill: one more now and then.</summary>
        private static void GiveLeaves(PlayerContext p, WorldGenSettings s, int prototype)
        {
            var leaves = p.Bag.Database.Get(LeavesId);
            if (leaves == null) return;
            bool birch = IsBirch(prototype);
            if (birch && GameClock.Season == Season.Winter) return;
            int n = Random.Range(s.leavesPerBranch.x, s.leavesPerBranch.y + 1);
            if (Random.value < p.Skills.Model.ExtraYieldChance) n++;
            p.Bag.Give(leaves, n);
        }

        private static bool IsBirch(int prototype) => prototype % 3 == 2; // Spruce, Pine, Birch, ... (WorldGenSettings.treePrefabs)

        /// <summary>A birch also gives bark, now and then a tinder fungus off its trunk (ember carrier, #96). Gathering skill: one more bark now and then.</summary>
        private static void GiveBirchBark(PlayerContext p, WorldGenSettings s, int prototype)
        {
            if (!IsBirch(prototype)) return;
            var bark = p.Bag.Database.Get(BirchBarkId);
            if (bark != null)
            {
                int n = Random.Range(s.birchBarkPerBranch.x, s.birchBarkPerBranch.y + 1);
                if (Random.value < p.Skills.Model.ExtraYieldChance) n++;
                p.Bag.Give(bark, n);
            }
            var fungus = p.Bag.Database.Get(TinderFungusId);
            if (fungus != null && Random.value < s.tinderFungusChance) p.Bag.Give(fungus, 1);
        }

        private const string LeavesId = "leaves";
        private const string BirchBarkId = "birch_bark";
        private const string TinderFungusId = "tinder_fungus";

        private sealed class Tree : IInteractable
        {
            private readonly TreeBranches owner;
            private readonly int index;

            public Tree(TreeBranches owner, int index) { this.owner = owner; this.index = index; }

            public string GetDisplayName(PlayerContext p) => Loc.Get("world.tree");
            public string GetActionLabel(PlayerContext p) =>
                CanCarve(p) ? Loc.Get("hud.carve") : owner.BranchesLeft(index) > 0 ? Loc.Get("hud.break") : null;
            public float GetHoldSeconds(PlayerContext p) => CanCarve(p) ? 0f : owner.settings.branchHoldSeconds;

            public void Interact(PlayerContext p)
            {
                if (CanCarve(p))
                {
                    var point = owner.lastPoint;
                    var t = owner.data.trees[index];
                    var d = owner.data;
                    var treeBase = new Vector3(d.origin.x + t.position.x * owner.settings.chunkSize, 0f, d.origin.z + t.position.z * owner.settings.chunkSize);
                    treeBase.y = d.HeightAt(treeBase.x, treeBase.z);
                    p.GetComponent<TreeCarvings>().Begin(point, owner.OutFromTrunk(index, point), owner.radii[t.prototypeIndex] * t.widthScale,
                        owner.barks[t.prototypeIndex], treeBase, t.rotation, t.widthScale, t.heightScale);
                    return;
                }
                if (owner.BranchesLeft(index) <= 0) return;
                var stick = owner.settings.stickPrefab.GetComponent<WorldItem>();
                if (p.Bag.Give(stick.item, 1) <= 0) return;
                GiveLeaves(p, owner.settings, owner.data.trees[index].prototypeIndex);
                GiveBirchBark(p, owner.settings, owner.data.trees[index].prototypeIndex);
                owner.broken.TryGetValue(index, out int gone);
                owner.broken[index] = gone + 1;
                GameEvents.WorldChanged(new WorldChange { kind = "branch", chunkX = owner.data.cx, chunkY = owner.data.cz, id = index, a = gone + 1 });
                PlayerAudio.Play(PlayerAudio.Sfx.Pickup);
                GameEvents.SkillPractice(Skill.Gathering, stick.item.id);
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Lets the player break branches off the trees of one terrain chunk: look at a trunk and hold E for a stick.
    /// A tree has only a few branches within reach.
    /// </summary>
    public class TreeBranches : MonoBehaviour, IPointInteractable
    {
        private WorldGenSettings settings;
        private ChunkData data;
        private float[] radii;
        private int seed;
        private Dictionary<int, int> broken;
        private readonly Dictionary<int, Tree> trees = new Dictionary<int, Tree>();

        public void Init(WorldGenSettings worldSettings, int worldSeed, ChunkData chunk, float[] trunkRadii,
            Dictionary<int, int> brokenPerTree)
        {
            settings = worldSettings; seed = worldSeed; data = chunk; radii = trunkRadii; broken = brokenPerTree;
        }

        public IInteractable At(Vector3 point)
        {
            if (data == null || point.y - data.HeightAt(point.x, point.z) < settings.trunkAimMinHeight) return null;
            int i = TreeTrunks.IndexAt(data.trees, data.origin, settings.chunkSize, radii, point, settings.trunkAimSlack);
            if (i < 0) return null;
            if (!trees.TryGetValue(i, out var tree)) trees[i] = tree = new Tree(this, i);
            return tree;
        }

        private int BranchesLeft(int tree)
        {
            broken.TryGetValue(tree, out int gone);
            var chunk = new Vector2Int(data.cx, data.cz);
            return TreeTrunks.BranchCount(seed, chunk, tree, settings.minBranchesPerTree, settings.maxBranchesPerTree) - gone;
        }

        private sealed class Tree : IInteractable
        {
            private readonly TreeBranches owner;
            private readonly int index;

            public Tree(TreeBranches owner, int index) { this.owner = owner; this.index = index; }

            public string GetDisplayName(PlayerContext p) => Loc.Get("world.tree");
            public string GetActionLabel(PlayerContext p) => owner.BranchesLeft(index) > 0 ? Loc.Get("hud.break") : null;
            public float GetHoldSeconds(PlayerContext p) => owner.settings.branchHoldSeconds;

            public void Interact(PlayerContext p)
            {
                if (owner.BranchesLeft(index) <= 0) return;
                var stick = owner.settings.stickPrefab.GetComponent<WorldItem>();
                if (p.Bag.Give(stick.item, 1) <= 0) return;
                owner.broken.TryGetValue(index, out int gone);
                owner.broken[index] = gone + 1;
                PlayerAudio.Play(PlayerAudio.Sfx.Pickup);
                GameEvents.SkillPractice(Skill.Gathering, stick.item.id);
                // Now and then the break leaves a long straight shoot as well.
                var progress = p.Bag.Database.Progress;
                if (progress.straightStick != null && Random.value < progress.branchStraightChance)
                    p.Bag.Give(progress.straightStick, 1);
            }
        }
    }
}

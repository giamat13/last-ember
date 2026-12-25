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
        private HashSet<int> felled;
        private System.Action replant;
        private readonly Dictionary<int, float> chopped = new Dictionary<int, float>(); // shortcut: half-cut trunks heal on reload; save if players care

        public void Init(WorldGenSettings worldSettings, int worldSeed, ChunkData chunk, float[] trunkRadii,
            BarkProfile[] barkProfiles, Dictionary<int, int> brokenPerTree, HashSet<int> felledTrees, System.Action onFelled)
        {
            felled = felledTrees; replant = onFelled;
            barks = barkProfiles;
            settings = worldSettings; seed = worldSeed; data = chunk; radii = trunkRadii; broken = brokenPerTree;
        }

        public IInteractable At(Vector3 point)
        {
            if (data == null || point.y - data.HeightAt(point.x, point.z) < settings.trunkAimMinHeight) return null;
            int i = TreeTrunks.IndexAt(data.trees, data.origin, settings.chunkSize, radii, point, settings.trunkAimSlack, felled);
            if (i < 0) return null;
            lastPoint = point;
            if (!trees.TryGetValue(i, out var tree)) trees[i] = tree = new Tree(this, i);
            return tree;
        }

        /// <summary>Breaks a branch off the tree at a point of its trunk. False: no tree there, or no branch left in reach.</summary>
        public bool Break(Taker p, Vector3 point) => At(point) is Tree tree && tree.Break(p);

        /// <summary>One axe blow at a world point. False if no trunk is there.</summary>
        public bool Chop(Taker p, Vector3 point, float power)
        {
            if (data == null || point.y - data.HeightAt(point.x, point.z) < settings.trunkAimMinHeight) return false;
            int i = TreeTrunks.IndexAt(data.trees, data.origin, settings.chunkSize, radii, point, settings.trunkAimSlack, felled);
            if (i < 0) return false;
            var t = data.trees[i];
            float size = TreeTrunks.Size01(radii[t.prototypeIndex] * t.widthScale, settings.trunkRadiusRange);
            chopped.TryGetValue(i, out float done);
            done += power;
            if (done < Mathf.Lerp(settings.chopHits.x, settings.chopHits.y, size)) { chopped[i] = done; return true; }
            chopped.Remove(i);
            Fell(i, p.Body.position);
            GameEvents.WorldChanged(new WorldChange { kind = "fell", position = p.Body.position, chunkX = data.cx, chunkY = data.cz, id = i });

            var log = p.Items.Get(LogId);
            if (log != null)
            {
                int n = Mathf.RoundToInt(Mathf.Lerp(settings.logsPerTree.x, settings.logsPerTree.y, size));
                if (Random.value < p.Skills.ExtraYieldChance) n++;
                int left = n - p.Give(log, n);
                var side = p.Body.right;
                for (; left > 0; left--)
                    WorldItem.Spawn(new ItemStack(log, 1, GameClock.TotalHours),
                        p.Body.position + p.Body.forward + side * ((left % 3 - 1) * 0.3f) + Vector3.up * (0.5f + left * 0.2f), Quaternion.identity);
            }
            return true;
        }

        /// <summary>Takes a tree off the terrain and lets a copy of it topple away from the one at from.</summary>
        public void Fell(int i, Vector3 from)
        {
            if (!felled.Add(i)) return;
            var t = data.trees[i];
            var treeBase = new Vector3(data.origin.x + t.position.x * settings.chunkSize, 0f, data.origin.z + t.position.z * settings.chunkSize);
            treeBase.y = data.HeightAt(treeBase.x, treeBase.z);
            var away = Vector3.ProjectOnPlane(treeBase - from, Vector3.up);
            TreeFall.Spawn(GetComponent<Terrain>().terrainData.treePrototypes[t.prototypeIndex].prefab, treeBase,
                t.rotation * Mathf.Rad2Deg, new Vector3(t.widthScale, t.heightScale, t.widthScale), away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward);
            FindFirstObjectByType<TreeCarvings>()?.RemoveAround(treeBase, radii[t.prototypeIndex] * t.widthScale + 0.3f);
            WorldItem.LoosenAround(treeBase, radii[t.prototypeIndex] * t.widthScale + 0.6f);
            replant();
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

        /// <summary>A branch comes with its leaves or needles; birch and willow are bare in winter. Gathering skill: one more now and then.</summary>
        private static void GiveLeaves(Taker p, WorldGenSettings s, int prototype)
        {
            var leaves = p.Items.Get(LeavesId);
            if (leaves == null) return;
            if ((IsBirch(prototype) || IsWillow(prototype)) && GameClock.Season == Season.Winter) return;
            int n = Random.Range(s.leavesPerBranch.x, s.leavesPerBranch.y + 1);
            if (Random.value < p.Skills.ExtraYieldChance) n++;
            p.Give(leaves, n);
        }

        private static bool IsBirch(int prototype) => !IsWillow(prototype) && prototype % 3 == 2; // Spruce, Pine, Birch, ... (WorldGenSettings.treePrefabs)
        private static bool IsWillow(int prototype) => prototype >= WorldChunkGenerator.FirstWillow;

        /// <summary>A birch also gives bark, now and then a tinder fungus off its trunk (ember carrier, #96). Gathering skill: one more bark now and then.</summary>
        private static void GiveBirchBark(Taker p, WorldGenSettings s, int prototype)
        {
            if (!IsBirch(prototype)) return;
            GiveBark(p, BirchBarkId, s.birchBarkPerBranch);
            var fungus = p.Items.Get(TinderFungusId);
            if (fungus != null && Random.value < s.tinderFungusChance) p.Give(fungus, 1);
        }

        private static void GiveBark(Taker p, string id, Vector2Int amount)
        {
            var bark = p.Items.Get(id);
            if (bark == null) return;
            int n = Random.Range(amount.x, amount.y + 1);
            if (Random.value < p.Skills.ExtraYieldChance) n++;
            p.Give(bark, n);
        }

        private const string LogId = "log";
        private const string LeavesId = "leaves";
        private const string BirchBarkId = "birch_bark";
        private const string WillowBarkId = "willow_bark";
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
                Break(Taker.Of(p));
            }

            /// <summary>One branch off, if there is one left and room for it.</summary>
            public bool Break(Taker p)
            {
                if (owner.BranchesLeft(index) <= 0) return false;
                var stick = owner.settings.stickPrefab.GetComponent<WorldItem>();
                if (p.Give(stick.item, 1) <= 0) return false;
                GiveLeaves(p, owner.settings, owner.data.trees[index].prototypeIndex);
                GiveBirchBark(p, owner.settings, owner.data.trees[index].prototypeIndex);
                if (IsWillow(owner.data.trees[index].prototypeIndex)) GiveBark(p, WillowBarkId, owner.settings.willowBarkPerBranch);
                owner.broken.TryGetValue(index, out int gone);
                owner.broken[index] = gone + 1;
                GameEvents.WorldChanged(new WorldChange { kind = "branch", chunkX = owner.data.cx, chunkY = owner.data.cz, id = index, a = gone + 1 });
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, p.Body.position);
                p.Practice(Skill.Gathering, stick.item.id);
                return true;
            }
        }
    }
}

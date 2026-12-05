using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Keeps hints lying around the player (old fires, a scratched rock, a broken spear, pyrite, flakes) and drops
    /// sticks from nearby trees. One of each scenery hint exists and is moved when left far behind.
    /// Hints and their noticed state are saved, so a load does not move them or lay new ones.
    /// </summary>
    public class WorldHints : MonoBehaviour, ISaveParticipant
    {
        private const float CheckSeconds = 3f;

        private ProgressSettings settings;
        private GameObject[] prefabs;
        private GameObject[] scenery;
        private ItemDefinition[] loose;
        private Vector3?[] spawnedAt;
        private double nextFall = -1;
        private float timer;

        private void Awake()
        {
            settings = GetComponent<PlayerInventory>().Database.Progress;
            prefabs = new[] { settings.oldFirePrefab, settings.smoulderPrefab, settings.scratchedRockPrefab, settings.oldSpearPrefab };
            scenery = new GameObject[prefabs.Length];
            loose = new[] { settings.pyrite, settings.sharpStone };
            spawnedAt = new Vector3?[loose.Length];
        }

        private void OnEnable() => SaveService.Register(this);
        private void OnDisable() => SaveService.Unregister(this);

        private void OnDestroy()
        {
            if (scenery == null) return;
            foreach (var g in scenery) if (g != null) Destroy(g);
        }

        private void Update()
        {
            timer += Time.deltaTime;
            if (timer < CheckSeconds) return;
            timer = 0f;
            var world = WorldStreamer.Instance;
            if (world == null) return;

            // At most one new thing per check, to spread the cost.
            for (int i = 0; i < prefabs.Length; i++)
            {
                if (prefabs[i] == null || (scenery[i] != null && !Far(scenery[i].transform.position))) continue;
                if (!FindSpot(world, out var spot)) return;
                var turn = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                if (scenery[i] == null) scenery[i] = Instantiate(prefabs[i], spot, turn);
                else scenery[i].transform.SetPositionAndRotation(spot, turn);
                foreach (var clue in scenery[i].GetComponentsInChildren<IdeaClue>()) clue.Noticed = false;
                return;
            }
            for (int i = 0; i < loose.Length; i++)
            {
                // A new one only after travelling on, so picking one up does not make another appear.
                if (loose[i] == null || (spawnedAt[i].HasValue && !Far(spawnedAt[i].Value))) continue;
                if (!FindSpot(world, out var spot)) return;
                WorldItem.Quiet = true; // hints are each player's own, not shared
                WorldItem.Spawn(new ItemStack(loose[i], 1, GameClock.TotalHours), spot + Vector3.up * 0.2f, Random.rotation);
                WorldItem.Quiet = false;
                spawnedAt[i] = spot;
                return;
            }
            DropStick(world);
        }

        private void DropStick(WorldStreamer world)
        {
            if (settings.stick == null) return;
            if (nextFall < 0) nextFall = GameClock.TotalHours + settings.firstFallHours;
            if (GameClock.TotalHours < nextFall || !world.TreeWithin(transform.position, settings.treeRadius)) return;
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(2.5f, 6f);
            Vector3 p = transform.position + new Vector3(offset.x, 0f, offset.y);
            if (world.TerrainAt(p) == null) return;
            p.y = world.GroundHeight(p) + 3f;
            WorldItem.Quiet = true;
            var hint = WorldItem.Spawn(new ItemStack(settings.stick, 1, GameClock.TotalHours), p, Quaternion.Euler(0f, Random.Range(0f, 360f), 80f));
            WorldItem.Quiet = false;
            if (hint == null)
                return;
            nextFall = GameClock.TotalHours + settings.fallEveryHours;
            PlayerAudio.PlayAt(PlayerAudio.Sfx.HitHard, p, 0.8f);
        }

        public void Capture(SaveData save)
        {
            for (int i = 0; i < scenery.Length; i++)
            {
                if (scenery[i] == null) continue;
                bool noticed = true;
                foreach (var clue in scenery[i].GetComponentsInChildren<IdeaClue>()) noticed &= clue.Noticed;
                var t = scenery[i].transform;
                save.hints.Add(new HintSave { slot = i, position = t.position, yaw = t.eulerAngles.y, noticed = noticed });
            }
            for (int i = 0; i < spawnedAt.Length; i++)
                if (spawnedAt[i].HasValue) save.hints.Add(new HintSave { slot = i, loose = true, position = spawnedAt[i].Value });
        }

        public void Restore(SaveData save)
        {
            var world = WorldStreamer.Instance;
            if (world != null && world.GroundChangedOnLoad) return; // spots of the old land
            foreach (var h in save.hints)
            {
                if (h.loose)
                {
                    if (h.slot < spawnedAt.Length) spawnedAt[h.slot] = h.position;
                    continue;
                }
                if (h.slot >= prefabs.Length || prefabs[h.slot] == null) continue;
                var turn = Quaternion.Euler(0f, h.yaw, 0f);
                if (scenery[h.slot] == null) scenery[h.slot] = Instantiate(prefabs[h.slot], h.position, turn);
                else scenery[h.slot].transform.SetPositionAndRotation(h.position, turn);
                foreach (var clue in scenery[h.slot].GetComponentsInChildren<IdeaClue>()) clue.Noticed = h.noticed;
            }
        }

        private bool Far(Vector3 p) => (p - transform.position).sqrMagnitude > settings.hintForgetDistance * settings.hintForgetDistance;

        /// <summary>A dry spot on loaded ground near the player, outside the view when possible.</summary>
        private bool FindSpot(WorldStreamer world, out Vector3 spot)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle.normalized
                                 * Random.Range(settings.hintMinDistance, settings.hintMaxDistance);
                spot = transform.position + new Vector3(offset.x, 0f, offset.y);
                if (world.TerrainAt(spot) == null) continue;
                spot.y = world.GroundHeight(spot);
                if (RiverWater.BedDepthAt(spot) > 0f) continue;
                if (attempt < 4 && Vector3.Dot(transform.forward, spot - transform.position) > 0f) continue;
                return true;
            }
            spot = default;
            return false;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// The world's part of a save. Terrain and plants come back from the seed; only what the player changed
    /// (picked up, broke off, gathered, dropped) is written down.
    /// </summary>
    public partial class WorldStreamer : ISaveParticipant
    {
        /// <summary>Per chunk: bushes that were gathered from, kept while the chunk is away.</summary>
        private readonly Dictionary<Vector2Int, Dictionary<int, PlantSave>> gathered = new Dictionary<Vector2Int, Dictionary<int, PlantSave>>();

        private void AddPlant(Chunk chunk, int id, Harvestable plant)
        {
            if (gathered.TryGetValue(chunk.coord, out var perPlant) && perPlant.TryGetValue(id, out var s)) plant.Restore(s);
            chunk.harvests.Add((id, plant));
        }

        private void RememberPlants(Chunk chunk)
        {
            foreach (var (id, plant) in chunk.harvests)
            {
                if (plant == null) continue;
                gathered.TryGetValue(chunk.coord, out var perPlant);
                if (plant.IsUntouched) { perPlant?.Remove(id); continue; }
                if (perPlant == null) gathered[chunk.coord] = perPlant = new Dictionary<int, PlantSave>();
                perPlant[id] = plant.Capture(id);
            }
        }

        /// <summary>True when the loaded save was made by an older world generator: the ground under it has changed.</summary>
        public bool GroundChangedOnLoad { get; private set; }

        /// <summary>A saved point moved onto today's ground when the land changed since the save; otherwise as it was.</summary>
        public Vector3 OnNewGround(Vector3 p, float lift = 0.05f)
        {
            if (!GroundChangedOnLoad || Noise == null) return p;
            p.y = Mathf.Max(Noise.Height(p.x, p.z), settings.waterLevel) + lift;
            return p;
        }

        public void Capture(SaveData data)
        {
            data.world.generator = WorldNoise.Generator;
            data.valleysChecked = true;
            data.blockedValleys = Noise != null ? new List<long>(Noise.Valleys.Blocked) : data.blockedValleys;
            foreach (var chunk in chunks.Values)
            {
                if (chunk.stage == Stage.Done) RememberTaken(chunk);
                chunk.loose?.RememberTaken(TakenIn(chunk.coord));
                RememberPlants(chunk);
            }

            var saved = new Dictionary<Vector2Int, ChunkSave>();
            ChunkSave At(Vector2Int c)
            {
                if (!saved.TryGetValue(c, out var s))
                {
                    saved[c] = s = new ChunkSave { x = c.x, y = c.y };
                    data.world.chunks.Add(s);
                }
                return s;
            }
            foreach (var pair in taken)
                if (pair.Value.Count > 0) At(pair.Key).taken.AddRange(pair.Value);
            foreach (var pair in broken)
                foreach (var tree in pair.Value) At(pair.Key).branches.Add(new CountSave { id = tree.Key, count = tree.Value });
            foreach (var pair in felled)
                if (pair.Value.Count > 0) At(pair.Key).felled.AddRange(pair.Value);
            foreach (var pair in gathered)
                if (pair.Value.Count > 0) At(pair.Key).plants.AddRange(pair.Value.Values);

            CaptureDropped(data);
        }

        /// <summary>The part that must be in place before chunks are built (called from Awake).</summary>
        private void RestoreMemory(WorldSave world)
        {
            // Picked items and broken branches belong to the old land's objects, which are gone.
            GroundChangedOnLoad = world.generator < WorldNoise.Generator;
            if (GroundChangedOnLoad) return;
            foreach (var s in world.chunks)
            {
                var c = new Vector2Int(s.x, s.y);
                if (s.taken.Count > 0) TakenIn(c).UnionWith(s.taken);
                if (s.felled.Count > 0) FelledIn(c).UnionWith(s.felled);
                if (s.branches.Count > 0)
                {
                    var perTree = broken[c] = new Dictionary<int, int>();
                    foreach (var tree in s.branches) perTree[tree.id] = tree.count;
                }
                if (s.plants.Count > 0)
                {
                    var perPlant = gathered[c] = new Dictionary<int, PlantSave>();
                    foreach (var plant in s.plants) perPlant[plant.id] = plant;
                }
            }
        }

        /// <summary>Old camps keep their land: no hidden valley rises under them.</summary>
        private void RestoreValleys(SaveData data)
        {
            if (data.blockedValleys != null) foreach (long cell in data.blockedValleys) Noise.Valleys.Block(cell);
            if (data.valleysChecked) return;
            foreach (var b in data.structures) Noise.Valleys.BlockNear(b.position);
            if (data.player != null)
            {
                Noise.Valleys.BlockNear(data.player.position);
                if (data.player.hasSleepSpot) Noise.Valleys.BlockNear(data.player.sleepSpot);
            }
        }

        public void Restore(SaveData data)
        {
            var player = PlayerContext.Local;
            if (player == null) return;
            var database = player.Bag.Database;

            foreach (var s in data.droppedItems)
            {
                WorldItem.Quiet = true;
                var item = WorldItem.Spawn(s.stack.ToStack(database), OnNewGround(s.position, 0.3f), s.rotation);
                WorldItem.Quiet = false;
                if (item == null) continue;
                if (!string.IsNullOrEmpty(s.id)) item.netId = s.id;
                if (s.hasFoodScraps)
                {
                    var scraps = item.GetComponent<FoodScraps>();
                    if (scraps == null) scraps = item.gameObject.AddComponent<FoodScraps>();
                    scraps.RestoreExpiry(s.foodScrapsRotAtHour);
                }
                var body = item.GetComponent<Rigidbody>();
                item.stuckInGround = s.stuckInGround;
                if (s.prize) item.gameObject.AddComponent<PrizeGlint>();
                if (body == null) continue;
                if (s.stuckInGround) body.isKinematic = true;
                else item.gameObject.AddComponent<SettleOnGround>().Hold(body);
            }

            foreach (var s in data.bags)
            {
                var stacks = new List<ItemStack>();
                foreach (var saved in s.stacks)
                {
                    var stack = saved.ToStack(database);
                    if (stack != null) stacks.Add(stack);
                }
                var at = OnNewGround(s.position);
                if (stacks.Count > 0) DroppedBag.Spawn(at, stacks, s.id, false).transform.position = at;
            }
        }

        private static void CaptureDropped(SaveData data)
        {
            foreach (var w in WorldItem.Dropped)
            {
                if (w == null || w.item == null || w.count <= 0) continue;
                var scraps = w.GetComponent<FoodScraps>();
                data.droppedItems.Add(new DroppedItemSave
                {
                    stack = new StackSave { item = w.item.id, count = w.count, durabilityLeft = w.durabilityLeft, collectedAtHour = w.collectedAtHour, burnedMinutes = w.burnedMinutes, lit = w.lit, cup = w.cup.Clone(), year = w.year },
                    position = w.transform.position, rotation = w.transform.rotation, stuckInGround = w.stuckInGround, id = w.netId,
                    hasFoodScraps = scraps != null,
                    foodScrapsRotAtHour = scraps != null ? scraps.RotAtHour : 0d,
                    prize = w.GetComponent<PrizeGlint>() != null,
                });
            }
            // A spear in the air when the game is saved comes back where it was and falls.
            foreach (var p in ThrownProjectile.InFlight)
                if (p != null && p.Stack?.item != null)
                    data.droppedItems.Add(new DroppedItemSave { stack = p.Stack.ToSave(), position = p.transform.position, rotation = p.transform.rotation });

            foreach (var bag in DroppedBag.All)
            {
                if (bag == null) continue;
                var s = new BagSave { position = bag.transform.position, id = bag.NetId };
                foreach (var stack in bag.Stacks) s.stacks.Add(stack.ToSave());
                data.bags.Add(s);
            }
        }
    }
}

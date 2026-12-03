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

        public void Capture(SaveData data)
        {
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
            foreach (var pair in gathered)
                if (pair.Value.Count > 0) At(pair.Key).plants.AddRange(pair.Value.Values);

            CaptureDropped(data);
        }

        /// <summary>The part that must be in place before chunks are built (called from Awake).</summary>
        private void RestoreMemory(WorldSave world)
        {
            foreach (var s in world.chunks)
            {
                var c = new Vector2Int(s.x, s.y);
                if (s.taken.Count > 0) TakenIn(c).UnionWith(s.taken);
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

        public void Restore(SaveData data)
        {
            var player = PlayerContext.Local;
            if (player == null) return;
            var database = player.Bag.Database;

            foreach (var s in data.droppedItems)
            {
                var item = WorldItem.Spawn(s.stack.ToStack(database), s.position, s.rotation);
                if (item == null) continue;
                var body = item.GetComponent<Rigidbody>();
                item.stuckInGround = s.stuckInGround;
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
                if (stacks.Count > 0) DroppedBag.Spawn(s.position, stacks).transform.position = s.position;
            }
        }

        private static void CaptureDropped(SaveData data)
        {
            foreach (var w in WorldItem.Dropped)
            {
                if (w == null || w.item == null || w.count <= 0) continue;
                data.droppedItems.Add(new DroppedItemSave
                {
                    stack = new StackSave { item = w.item.id, count = w.count, durabilityLeft = w.durabilityLeft, collectedAtHour = w.collectedAtHour, burnedMinutes = w.burnedMinutes, lit = w.lit },
                    position = w.transform.position, rotation = w.transform.rotation, stuckInGround = w.stuckInGround,
                });
            }
            // A spear in the air when the game is saved comes back where it was and falls.
            foreach (var p in ThrownProjectile.InFlight)
                if (p != null && p.Stack?.item != null)
                    data.droppedItems.Add(new DroppedItemSave { stack = p.Stack.ToSave(), position = p.transform.position, rotation = p.transform.rotation });

            foreach (var bag in DroppedBag.All)
            {
                if (bag == null) continue;
                var s = new BagSave { position = bag.transform.position };
                foreach (var stack in bag.Stacks) s.stacks.Add(stack.ToSave());
                data.bags.Add(s);
            }
        }
    }
}

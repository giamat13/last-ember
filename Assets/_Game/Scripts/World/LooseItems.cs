using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// The sticks and stones of one chunk. There are hundreds per chunk, so they are kept as plain data and only
    /// those near the player exist as objects, borrowed from a <see cref="LooseItemPool"/>.
    /// </summary>
    public sealed class LooseItems
    {
        private readonly List<GroundObject> data = new List<GroundObject>();
        private GameObject[] live;
        private int liveCount;

        public bool AnyLive => liveCount > 0;

        public Vector2Int Coord { get; }
        public LooseItems(Vector2Int coord) { Coord = coord; }

        public void Add(GroundObject o) => data.Add(o);

        /// <summary>Another player picked this one up: off the ground here too.</summary>
        public void Remove(int id, LooseItemPool pool)
        {
            if (live == null) return;
            for (int i = 0; i < data.Count; i++)
            {
                if (data[i].id != id || ReferenceEquals(live[i], null)) continue;
                if (live[i] != null) pool.Release(data[i].kind, live[i]);
                live[i] = null; liveCount--;
                return;
            }
        }

        /// <summary>
        /// Shows items within <paramref name="showRadius"/> of the player (at most <paramref name="budget"/> new ones),
        /// returns those beyond <paramref name="hideRadius"/> to the pool and records the ones picked up.
        /// </summary>
        public void Sync(Vector3 player, float showRadius, float hideRadius, Transform parent, LooseItemPool pool,
            HashSet<int> taken, ref int budget)
        {
            if (live == null) live = new GameObject[data.Count];
            float show = showRadius * showRadius, hide = hideRadius * hideRadius;
            for (int i = 0; i < data.Count; i++)
            {
                var o = data[i];
                var go = live[i];
                bool had = !ReferenceEquals(go, null);
                if (had && go == null) // destroyed: the player picked it up
                {
                    taken.Add(o.id);
                    live[i] = null; liveCount--;
                    continue;
                }
                float dx = o.position.x - player.x, dz = o.position.z - player.z;
                float dsq = dx * dx + dz * dz;
                if (had)
                {
                    if (dsq <= hide) continue;
                    pool.Release(o.kind, go);
                    live[i] = null; liveCount--;
                }
                else if (budget > 0 && dsq <= show && !taken.Contains(o.id))
                {
                    live[i] = pool.Get(o, parent);
                    if (live[i] == null) continue;
                    var wi = live[i].GetComponent<WorldItem>();
                    if (wi != null) { wi.worldChunk = Coord; wi.worldId = o.id; }
                    liveCount++; budget--;
                }
            }
        }

        /// <summary>Records the ones picked up since the last sync (for saving).</summary>
        public void RememberTaken(HashSet<int> taken)
        {
            if (live == null) return;
            for (int i = 0; i < live.Length; i++)
                if (!ReferenceEquals(live[i], null) && live[i] == null) taken.Add(data[i].id);
        }

        /// <summary>Returns everything to the pool (the chunk is going away).</summary>
        public void ReleaseAll(LooseItemPool pool, HashSet<int> taken)
        {
            if (live == null) return;
            for (int i = 0; i < live.Length; i++)
            {
                var go = live[i];
                if (ReferenceEquals(go, null)) continue;
                if (go == null) taken.Add(data[i].id);
                else pool.Release(data[i].kind, go);
                live[i] = null;
            }
            liveCount = 0;
        }
    }
}

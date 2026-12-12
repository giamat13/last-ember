using System;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// One small change to the generated world (a stone picked up, a branch broken, a bush gathered),
    /// sent to the other players. kind: "take", "branch", "plant", "nettle", "fell".
    /// </summary>
    [Serializable]
    public class WorldChange
    {
        public string kind;
        public Vector3 position;
        public int chunkX, chunkY, id, a, b;
        public double hour;
    }
}

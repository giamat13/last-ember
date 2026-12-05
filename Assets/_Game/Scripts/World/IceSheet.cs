using System.Collections.Generic;
using UnityEngine;
using LastEmber.AI;

namespace LastEmber.World
{
    /// <summary>The winter ice over one chunk's water. Hitting it hard enough breaks a hole.</summary>
    [RequireComponent(typeof(Collider))]
    public class IceSheet : MonoBehaviour, IDamageable
    {
        /// <summary>Every ice collider, so a player in a hole can pass through them.</summary>
        public static readonly List<Collider> All = new List<Collider>();

        private Collider col;

        private void Awake() { col = GetComponent<Collider>(); All.Add(col); }
        private void OnDestroy() => All.Remove(col);

        public void TakeHit(HitInfo hit) => WorldStreamer.Instance?.HitIce(hit.Point, hit.Damage);
    }
}

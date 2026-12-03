using UnityEngine;

namespace LastEmber.AI
{
    public struct HitInfo
    {
        public float Damage;
        public Vector3 Point;
        public Vector3 Direction;
        public GameObject Source;
        /// <summary>Struck with something burning (a lit torch).</summary>
        public bool Fire;
    }

    public interface IDamageable
    {
        void TakeHit(HitInfo hit);
    }
}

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
        /// <summary>An arrow that stays in the wound (#68).</summary>
        public bool Arrow;
    }

    public interface IDamageable
    {
        void TakeHit(HitInfo hit);
    }
}

using UnityEngine;

namespace LastEmber.AI
{
    public struct HitInfo
    {
        public float Damage;
        public Vector3 Point;
        public Vector3 Direction;
        public GameObject Source;
    }

    public interface IDamageable
    {
        void TakeHit(HitInfo hit);
    }
}

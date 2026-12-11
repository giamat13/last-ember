using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Player;
using Unity.Netcode;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Hitting another player. The host decides: only when the world allows fighting between players (pvp on).
    /// The damage then lands on the hit player's own computer, where their health lives.
    /// </summary>
    public class CoopCombat : NetworkBehaviour, IDamageable
    {
        [Tooltip("A hit on a person counts for this share of its damage against animals.")]
        [SerializeField, Range(0f, 2f)] private float damageScale = 0.5f;
        [SerializeField, Min(0f)] private float maxDamage = 60f;

        public void TakeHit(HitInfo hit)
        {
            if (IsOwner) return;
            HitRpc(Mathf.Clamp(hit.Damage * damageScale, 0f, maxDamage));
        }

        [Rpc(SendTo.Server)]
        private void HitRpc(float damage)
        {
            if (!CoopPermissions.Pvp) return;
            HurtRpc(Mathf.Clamp(damage, 0f, maxDamage)); // a guest's number is not trusted beyond the cap
        }

        /// <summary>Host: an animal hit this player (their health lives on their own computer).</summary>
        public void AnimalHit(float damage, float shake, string attacker)
        {
            if (IsServer) AnimalHurtRpc(Mathf.Clamp(damage, 0f, maxDamage * 3f), shake, attacker);
        }

        [Rpc(SendTo.Owner)]
        private void AnimalHurtRpc(float damage, float shake, string attacker)
        {
            var me = PlayerContext.Local;
            if (me == null || me.Vitals.IsDead) return;
            me.Vitals.TakeDamage(damage, DamageType.Animal, attacker);
            me.Look.Shake(shake);
        }

        [Rpc(SendTo.Owner)]
        private void HurtRpc(float damage)
        {
            var me = PlayerContext.Local;
            if (me != null && !me.Vitals.IsDead) me.Vitals.TakeDamage(damage, DamageType.Human);
        }
    }
}

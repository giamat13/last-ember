using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Building
{
    /// <summary>The New Year meteorite lying by a fire: the fire gives more heat and eats its wood slower.</summary>
    public class FireStone : MonoBehaviour
    {
        private static readonly List<FireStone> all = new List<FireStone>();

        [Tooltip("A fire this close (m) feels the stone.")]
        [SerializeField] private float radius = 1.6f;
        [Tooltip("Heat of a fire next to the stone (x normal).")]
        [SerializeField] private float heatBoost = 1.15f;
        [Tooltip("Wood a fire next to the stone burns (x normal): lower = burns longer.")]
        [SerializeField] private float fuelUse = 0.85f;

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        /// <summary>The stone lying near this fire, or null.</summary>
        public static FireStone Near(Vector3 fire)
        {
            foreach (var s in all)
                if ((s.transform.position - fire).sqrMagnitude < s.radius * s.radius) return s;
            return null;
        }

        public float HeatBoost => heatBoost;
        public float FuelUse => fuelUse;
    }
}

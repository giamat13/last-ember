using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.World
{
    /// <summary>
    /// Bones with meat still on them left after a meal (#191). Until they rot or you pick them up, they smell:
    /// predators downwind smell you from further away. Clean camp, safer nights.
    /// </summary>
    public class FoodScraps : MonoBehaviour
    {
        [Tooltip("Game days until the scraps rot away (the bone stays).")]
        [SerializeField] private float rotDays = 3f;
        [Tooltip("Scraps this close to you (m) give your camp away.")]
        [SerializeField] private float smellRadius = 10f;
        [Tooltip("Predators' smell range is multiplied by this near scraps.")]
        [SerializeField] private float smellRangeMultiplier = 1.8f;

        private static readonly List<FoodScraps> all = new List<FoodScraps>();
        private double rotAtHour;
        private bool expiryInitialized;

        /// <summary>Absolute game hour when the scraps stop smelling and disappear.</summary>
        public double RotAtHour => rotAtHour;

        private void OnEnable()
        {
            all.Add(this);
            if (!expiryInitialized)
            {
                rotAtHour = GameClock.TotalHours + rotDays * 24f;
                expiryInitialized = true;
            }
        }

        /// <summary>Restores the original expiry instead of granting the scraps a fresh three days.</summary>
        public bool RestoreExpiry(double savedRotAtHour)
        {
            rotAtHour = savedRotAtHour;
            expiryInitialized = true;
            if (rotAtHour > GameClock.TotalHours) return true;

            all.Remove(this);
            enabled = false;
            Destroy(this);
            return false;
        }

        private void OnDisable() => all.Remove(this);

        private void Update()
        {
            if (GameClock.TotalHours >= rotAtHour) Destroy(this);
        }

        /// <summary>How much further a scent from this spot carries (1 = no scraps around).</summary>
        public static float SmellMultiplierAt(Vector3 pos)
        {
            for (int i = 0; i < all.Count; i++)
                if ((all[i].transform.position - pos).sqrMagnitude < all[i].smellRadius * all[i].smellRadius)
                    return all[i].smellRangeMultiplier;
            return 1f;
        }
    }
}

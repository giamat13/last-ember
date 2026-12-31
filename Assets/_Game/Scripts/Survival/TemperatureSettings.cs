using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Survival
{
    [CreateAssetMenu(menuName = "Last Ember/Temperature Settings", fileName = "TemperatureSettings")]
    public class TemperatureSettings : ScriptableObject
    {
        [Header("Season base (°C, daytime)")]
        public float spring = 6f;
        public float summer = 14f;
        public float autumn = 4f;
        public float winter = -15f;

        [Header("Offsets")]
        [Tooltip("Added at the coldest point of the night.")]
        public float nightOffset = -12f;
        [Tooltip("Added in direct sun around noon.")]
        public float sunOffset = 3f;
        [Tooltip("Wind chill at full wind strength.")]
        public float strongWindOffset = -5f;
        [Tooltip("Extra cold in a blizzard, out in the open (the wind it brings counts on its own).")]
        public float blizzardOffset = -6f;
        public float inWaterOffset = -8f;

        [Header("Height (#62)")]
        [Tooltip("°C lost with every metre climbed. Really 0.0065; the mountains here are about 15 times lower than real ones, so it is 15 times more.")]
        public float coolingPerMetre = 0.1f;
        [Tooltip("World y of the water, where the season temperatures hold.")]
        public float coolingFromY = 20f;

        [Header("Shelter")]
        [Tooltip("Under a branch shelter: this much warmer (°C), and no wind chill.")]
        public float shelterWarmthC = 5f;
        [Tooltip("Inside a hide tent: this much warmer (°C), and no wind chill (#72).")]
        public float hideTentWarmthC = 7f;
        [Tooltip("Inside a cave: this much warmer (°C), and no wind chill (#128).")]
        public float caveWarmthC = 8f;
        [Tooltip("Extra warmth (°C) at the top Hands skill: you stuff the gaps better.")]
        public float shelterHandsWarmthC = 2f;
        [Header("Sitting by the fire (#187)")]
        [Tooltip("Extra °C when seated by a fire, and the extra share at full Hands skill.")]
        public float seatedFireWarmthC = 4f;
        public float seatedHandsBonus = 0.5f;

        [Header("Heat sources")]
        public float fireMaxHeatC = 25f;
        public float fireRadius = 4f;

        public float SeasonBase(Season season)
        {
            switch (season)
            {
                case Season.Spring: return spring;
                case Season.Summer: return summer;
                case Season.Autumn: return autumn;
                default: return winter;
            }
        }
    }
}

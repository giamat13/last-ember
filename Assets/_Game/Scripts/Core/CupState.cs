using System;

namespace LastEmber.Core
{
    /// <summary>Where open water comes from: how likely it is to make you sick (#195). River is 0: old cups are river water.</summary>
    public enum WaterSource { River, Lake, Bog, Spring }

    /// <summary>
    /// What is in a cup (#28): water or tea, how hot, how frozen, how long the herbs have steeped.
    /// Also a wet clay cup's drying. Saved with the stack; old saves give an empty, dry cup.
    /// </summary>
    [Serializable]
    public class CupState
    {
        public bool filled;
        /// <summary>Ingredient item ids in the order they went in, comma-joined. Empty: plain water.</summary>
        public string contents = "";
        public float heatC;
        /// <summary>0 = liquid, 1 = frozen solid (ice grows from the rim inward).</summary>
        public float ice01;
        /// <summary>Game hour the herbs went in (steeping and bitterness).</summary>
        public double brewedAtHour;
        /// <summary>Heated with stones or on the fire: safe to drink.</summary>
        public bool boiled;
        /// <summary>Where the water was filled (matters until it is boiled).</summary>
        public WaterSource source;
        /// <summary>Unfired clay: game minutes it has held water (it softens and falls apart).</summary>
        public float softMinutes;
        /// <summary>Wet clay cup: game minutes it has dried.</summary>
        public float dryMinutes;

        public bool HasTea => filled && !string.IsNullOrEmpty(contents);
        public bool Frozen => filled && ice01 >= 1f;

        public void Empty() { filled = false; contents = ""; ice01 = 0f; boiled = false; source = WaterSource.River; softMinutes = 0f; brewedAtHour = 0; }

        public CupState Clone() => (CupState)MemberwiseClone();
    }
}

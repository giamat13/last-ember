namespace LastEmber.Core
{
    /// <summary>Something that happened or was noticed and can put an idea in the player's head.</summary>
    public enum CueType
    {
        HoldMaterials, Combine, StrikeStone, RubStick, Spark, Scratch,
        SeeFire, SeeScratch, SeeSharpStone, SeeHunter, SeeOldTool,
        ColdNight, Hunger, BrokenLeg
    }

    /// <summary>Something a flying spark can set alight.</summary>
    public interface ISparkTarget
    {
        /// <summary>Whether a spark here, with dry tinder, would catch.</summary>
        bool CanCatch { get; }
        void Catch();
    }
}

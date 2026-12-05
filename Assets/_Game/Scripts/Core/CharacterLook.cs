using System;

namespace LastEmber.Core
{
    /// <summary>
    /// How a player's character looks (chosen at the start of each world). Others in an online game see it.
    /// All sliders are 0..1; saved in the world save, so old saves (no look) ask for one once.
    /// </summary>
    [Serializable]
    public class CharacterLook
    {
        public bool female;
        public float weight = 0.5f;   // 0 thin, 0.5 average, 1 heavy
        public float muscle = 0.4f;
        public float age = 0.2f;      // 0 young adult, 1 old
        public float african;         // face and body shape
        public float asian;
        public float skin = 0.3f;     // 0 light, 1 dark
        public int hair = 1;          // 0 none, then the styles of that sex
        public float hairColor = 0.15f; // 0 black .. 1 grey

        public CharacterLook Clone() => (CharacterLook)MemberwiseClone();
    }
}

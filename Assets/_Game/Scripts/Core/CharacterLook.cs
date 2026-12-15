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
        // Added later; 0.5 is the middle, so old saves keep an average face.
        public float height = 0.5f;
        public float neck = 0.5f;
        public float noseSize = 0.5f, noseWidth = 0.5f, noseHump = 0.5f, noseTip = 0.5f;
        public float jaw = 0.5f, chin = 0.5f, mouthWidth = 0.5f, lips = 0.5f, cheeks = 0.5f;
        public float ears = 0.5f, earShape = 0.5f;
        public int eyes;              // eye colour, index into CharacterArt.eyeColours
        public float clothes = 0.5f;  // hide colour, light .. dark
        public float headSize = 0.5f;
        public string human;          // HumanSpecies name; empty (older saves) = the world's kind of person

        public CharacterLook Clone() => (CharacterLook)MemberwiseClone();
    }
}

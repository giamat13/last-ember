namespace LastEmber.World
{
    /// <summary>
    /// Wild fruit plants. The index is the GroundObject variant and the slot in WorldGenSettings.fruitPrefabs:
    /// it is part of the world seed layout, so only ever append.
    /// </summary>
    public static class FruitKinds
    {
        public const int Apple = 0, Pear = 1, Cherry = 2, Rowan = 3, Sloe = 4, Raspberry = 5, Blackberry = 6, Strawberry = 7, Juniper = 8;
        public const int Count = 9;

        /// <summary>Model names in Blender/tools/le_fruit.py (SM_FruitTree_X / SM_Shrub_X).</summary>
        public static readonly string[] Keys = { "Apple", "Pear", "Cherry", "Rowan", "Sloe", "Raspberry", "Blackberry", "Strawberry", "Juniper" };

        public static bool IsTree(int kind) => kind <= Rowan;

        public static float Biome(BiomeDefinition b, int kind)
        {
            switch (kind)
            {
                case Apple: return b.wildApple;
                case Pear: return b.wildPear;
                case Cherry: return b.wildCherry;
                case Rowan: return b.rowan;
                case Sloe: return b.sloe;
                case Raspberry: return b.raspberry;
                case Blackberry: return b.blackberry;
                case Strawberry: return b.wildStrawberry;
                case Juniper: return b.juniper;
                default: return 0f;
            }
        }
    }
}

using LastEmber.Crafting;

namespace LastEmber.World
{
    public static class NettleHandling
    {
        public static float GatherDamage(ItemDefinition nettle, ItemDefinition held)
        {
            if (nettle == null || held != null && held.protectsHands) return 0f;
            return nettle.handDamageOnGather;
        }
    }
}

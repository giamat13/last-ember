namespace LastEmber.Crafting
{
    /// <summary>Something standing in the world that holds items (a placed basket).</summary>
    public interface IItemContainer
    {
        Inventory Contents { get; }
    }
}

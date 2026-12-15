using UnityEditor;
using LastEmber.Crafting;
using LastEmber.EditorTools;

public static class TeaBuild
{
    public static string All()
    {
        AssetDatabase.Refresh();
        PrototypeBuilder.BuildTeaOnly();
        PrototypeBuilder.BuildCraftVisualsOnly();
        foreach (var id in new[] { "bark_cup", "mud_cup_wet" })
            ItemIconBaker.BakeRecipe(AssetDatabase.LoadAssetAtPath<RecipeDefinition>($"Assets/_Game/Data/Recipes/Recipe_{id}.asset"));
        AssetDatabase.SaveAssets();
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
        return "tea ingredients: " + db.Tea.ingredients.Count + ", blends: " + db.Tea.blends.Count;
    }
}

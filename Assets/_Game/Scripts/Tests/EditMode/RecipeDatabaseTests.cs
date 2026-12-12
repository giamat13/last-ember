using NUnit.Framework;
using UnityEditor;
using LastEmber.Crafting;

namespace LastEmber.Tests
{
    public class RecipeDatabaseTests
    {
        [Test]
        public void EveryRecipeAssetIsInTheDatabase()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            foreach (var guid in AssetDatabase.FindAssets("t:RecipeDefinition", new[] { "Assets/_Game/Data/Recipes" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                CollectionAssert.Contains(db.recipes, AssetDatabase.LoadAssetAtPath<RecipeDefinition>(path), path);
            }
        }
    }
}

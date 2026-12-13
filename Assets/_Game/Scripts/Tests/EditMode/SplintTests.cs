using NUnit.Framework;
using UnityEditor;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.Tests
{
    public class SplintTests
    {
        [Test]
        public void SplintHealsThreeTimesFasterAndSkillHelps()
        {
            float bare = PlayerVitals.LegHealRate(false, 1f, 1f, 1f / 3f, 0.25f);
            Assert.AreEqual(1f / 3f, bare, 1e-5f);
            Assert.AreEqual(1f, PlayerVitals.LegHealRate(true, 1f, 0f, 1f / 3f, 0.25f), 1e-5f);
            Assert.AreEqual(1.25f, PlayerVitals.LegHealRate(true, 1f, 1f, 1f / 3f, 0.25f), 1e-5f);
        }

        [Test]
        public void SplintItemAndRecipeAreInTheDatabase()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            var item = db.Get("splint");
            Assert.IsNotNull(item);
            Assert.IsTrue(item.splint);
            Assert.IsNotNull(item.worldPrefab);
            Assert.IsTrue(db.recipes.Exists(r => r.id == "splint" && r.output == item));
        }
    }
}

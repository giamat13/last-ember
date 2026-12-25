using System.IO;
using System.Linq;
using System.Text;
using LastEmber.Core;
using LastEmber.UI;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class GameVersionsTests
    {
        [Test]
        public void AVersionsOwnNameFitsOverTheGamesName()
        {
            foreach (string tag in new[] { "v0.3.0", "v0.4.1.3", "v0.4.1.12" }) Assert.AreEqual("Last Ember".Length, GameVersions.OwnName(tag).Length, tag);
            Assert.AreNotEqual(GameVersions.OwnName("v0.4.1.1"), GameVersions.OwnName("v0.4.1.2"));
            Assert.IsNull(GameVersions.OwnName("v0.14.11.12"), "does not fit");
        }

        [Test]
        public void OnlyTheProductNameChanges_AndItChangesBack()
        {
            var file = Encoding.ASCII.GetBytes("xxLast Ember\x08\0\0\0GIAMAT13\x0a\0\0\0Last Ember\0\0Last Ember");
            var before = (byte[])file.Clone();
            Assert.IsTrue(GameVersions.Rename(file, "LE 0.4.1.3"));
            Assert.AreEqual("xxLast Ember\x08\0\0\0GIAMAT13\x0a\0\0\0LE 0.4.1.3\0\0Last Ember", Encoding.ASCII.GetString(file));
            Assert.IsTrue(GameVersions.Rename(file, "Last Ember"));
            Assert.IsTrue(before.SequenceEqual(file));
            Assert.IsFalse(GameVersions.Rename(new byte[40], "LE 0.4.1.3"));
        }

        [Test]
        public void TheGameIsFoundUnderItsOldNameToo()
        {
            string folder = Path.Combine(Path.GetTempPath(), "le-version-test");
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "UnityCrashHandler64.exe"), "");
                Assert.IsNull(GameVersions.GameIn(folder));
                File.WriteAllText(Path.Combine(folder, "LastEmber.exe"), "");
                Directory.CreateDirectory(Path.Combine(folder, "LastEmber_Data"));
                Assert.AreEqual("LastEmber.exe", Path.GetFileName(GameVersions.GameIn(folder)));
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void ArrowsGoToTheNearestButtonThatWay()
        {
            var here = new Rect(100, 100, 50, 20);
            float below = MenuNavigation.Score(here, new Rect(100, 60, 50, 20), Vector2.down), belowAside = MenuNavigation.Score(here, new Rect(300, 60, 50, 20), Vector2.down);
            Assert.Less(below, belowAside);
            Assert.AreEqual(float.MaxValue, MenuNavigation.Score(here, new Rect(100, 140, 50, 20), Vector2.down), "behind");
            Assert.AreEqual(float.MaxValue, MenuNavigation.Score(here, new Rect(200, 60, 50, 20), Vector2.right), "another row");
        }
    }
}

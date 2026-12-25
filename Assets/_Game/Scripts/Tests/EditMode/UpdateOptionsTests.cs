using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using LastEmber.Crafting;
using LastEmber.UI;

namespace LastEmber.Tests
{
    public class UpdateOptionsTests
    {
        [TestCase(23, 22, 7, true)]
        [TestCase(6, 22, 7, true)]
        [TestCase(7, 22, 7, false)]
        [TestCase(12, 22, 7, false)]
        [TestCase(12, 9, 17, true)]
        [TestCase(17, 9, 17, false)]
        [TestCase(3, 5, 5, true)]
        public void HoursAlsoGoOverMidnight(int hour, int from, int until, bool expected) =>
            Assert.AreEqual(expected, UpdateOptions.InHours(hour, from, until));

        [Test]
        public void SpeedLimitWaitsOnlyWhenTooFast()
        {
            Assert.AreEqual(0, UpdateDownload.Wait(1000000, 0, 0));
            Assert.AreEqual(1500, UpdateDownload.Wait(1000000, 500000, 500));
            Assert.AreEqual(0, UpdateDownload.Wait(1000000, 500000, 3000));
        }

        private static AutoUpdate.Release Release(string tag, bool zip = true) => new AutoUpdate.Release
        {
            tag_name = tag,
            assets = zip ? new[] { new AutoUpdate.Asset { name = $"LastEmber-{tag}-windows.zip", digest = "sha256:0" } } : null
        };

        [Test]
        public void GoesBackToTheVersionThatWasHere()
        {
            var all = new[] { Release("v0.5.0.1"), Release("v0.5.0.0"), Release("v0.4.2.0", false), Release("v0.4.1.3"), Release("v0.4.1.2") };
            Assert.AreEqual("v0.4.1.2", AutoUpdate.Previous(all, "0.5.0.0", "0.4.1.2").tag_name);
            Assert.AreEqual("v0.4.1.3", AutoUpdate.Previous(all, "0.5.0.0", "").tag_name, "the newest older one with files");
            Assert.AreEqual("v0.4.1.3", AutoUpdate.Previous(all, "0.5.0.0", "0.5.0.1").tag_name, "never a newer one");
            Assert.IsNull(AutoUpdate.Previous(all, "0.4.1.2", ""));
            Assert.IsNull(AutoUpdate.Previous(null, "0.5.0.0", ""));
        }

        [Test]
        public void OnlyWhatAnUpdateAddedIsNew()
        {
            var first = NewThings.Compare(null, new[] { "item:stone" });
            Assert.IsEmpty(first.fresh, "a first install has nothing new");
            var second = NewThings.Compare(first, new[] { "item:stone", "item:pipe" });
            CollectionAssert.AreEqual(new[] { "item:pipe" }, second.fresh);
            var third = NewThings.Compare(second, new[] { "item:stone", "item:pipe", "recipe:pipe" });
            CollectionAssert.AreEqual(new[] { "item:pipe", "recipe:pipe" }, third.fresh, "not looked at yet stays new");
        }

        [Test]
        public void TryItLinesBecomeButtons()
        {
            const string notes = "- Fishing\n- Try it: stand by the river and press E\n- Tea";
            var open = new HashSet<int>();
            StringAssert.Contains("<link=\"0\">", WhatsNew.ToRichText(notes, open));
            StringAssert.DoesNotContain("river", WhatsNew.ToRichText(notes, open));
            open.Add(0);
            StringAssert.Contains("stand by the river", WhatsNew.ToRichText(notes, open));
            StringAssert.Contains("Try it: stand by the river", WhatsNew.ToPlain(notes), "outside the game it is plain text");
        }

        [Test]
        public void AVideoGoesWithThePictureOfTheSameNumber()
        {
            AutoUpdate.Asset A(string name) => new AutoUpdate.Asset { name = name, browser_download_url = "https://x/" + name };
            var found = WhatsNew.PictureAssets(new[] { A("news-1.jpg"), A("news-2.mp4"), A("news-2.jpg"), A("news-3.mp4") }).ToList();
            CollectionAssert.AreEqual(new[] { "news-1.jpg", "news-2.jpg" }, found.Select(a => a.name));
            Assert.IsNull(found[0].video);
            Assert.AreEqual("https://x/news-2.mp4", found[1].video);
        }
    }
}

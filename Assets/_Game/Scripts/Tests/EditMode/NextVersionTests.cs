using NUnit.Framework;
using LastEmber.Core;
using LastEmber.UI;

namespace LastEmber.Tests
{
    public class NextVersionTests
    {
        [TestCase("Intel(R) Graphics", 8000, 16000, true)]
        [TestCase("NVIDIA GeForce RTX 2060", 6000, 16000, true)]
        [TestCase("AMD Radeon RX Vega 64", 8000, 16000, true)]
        [TestCase("Intel(R) UHD Graphics 620", 8000, 16000, false)]
        [TestCase("NVIDIA GeForce RTX 2060", 6000, 4000, false)]
        public void AdvancedShadersFollowTheComputer(string gpu, int vram, int ram, bool on) =>
            Assert.AreEqual(on, QualityManager.ShadersFit(gpu, vram, ram));

        [Test]
        public void ReleaseNotesBecomeReadableText()
        {
            var text = WhatsNew.ToRichText("**Windows:** download x\n## Caves (new)\n- Paintings (#85)\n**All commits:** http://x");
            Assert.AreEqual("<size=125%><b>Caves (new)</b></size>\n\u2022  Paintings", text);
        }

        [Test]
        public void SkippedVersionsAreAllShownNewestFirst()
        {
            AutoUpdate.Release R(string tag) => new AutoUpdate.Release { tag_name = tag };
            var all = new[] { R("v0.4.3.0"), R("v0.4.1.2"), R("v0.4.2.0"), R("v0.4.1.0") };
            CollectionAssert.AreEqual(new[] { all[2], all[1] }, WhatsNew.Missed(all, "0.4.1.0", "0.4.2.0"));
            CollectionAssert.AreEqual(new[] { all[2] }, WhatsNew.Missed(all, "", "0.4.2.0"));
            Assert.IsEmpty(WhatsNew.Missed(all, "0.4.2.0", "0.4.4.0"));   // its release is not out yet
        }

        [Test]
        public void OnlyNewsPicturesAreShownInOrder()
        {
            AutoUpdate.Asset A(string name) => new AutoUpdate.Asset { name = name };
            var assets = new[] { A("news-10.jpg"), A("LastEmber-windows.zip"), A("news-2.png") };
            CollectionAssert.AreEqual(new[] { assets[2], assets[0] }, WhatsNew.PictureAssets(assets));
        }
    }
}

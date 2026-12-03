using NUnit.Framework;
using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class CarvingTests
    {
        [Test]
        public void DrawingSurvivesSaveText()
        {
            var pixels = new bool[64 * 64];
            pixels[0] = pixels[65] = pixels[4095] = true;
            var back = CarvingPixels.Unpack(CarvingPixels.Pack(pixels), 64);
            Assert.AreEqual(pixels, back);
        }

        [Test]
        public void BrokenOrWrongSizeTextGivesNothing()
        {
            var text = CarvingPixels.Pack(new bool[64 * 64]);
            Assert.IsNull(CarvingPixels.Unpack(text, 32));
            Assert.IsNull(CarvingPixels.Unpack("not base64!", 64));
            Assert.IsNull(CarvingPixels.Unpack(null, 64));
        }

        [Test]
        public void FastStrokeLeavesNoGap()
        {
            var pixels = new bool[16 * 16];
            CarvingPixels.Stroke(pixels, 16, new Vector2(1.5f, 8.5f), new Vector2(14.5f, 8.5f), 0.6f);
            for (int x = 1; x <= 14; x++) Assert.IsTrue(pixels[8 * 16 + x], "gap at " + x);
            Assert.IsFalse(pixels[2 * 16 + 8]);
            Assert.IsTrue(CarvingPixels.Any(pixels));
        }

        [Test]
        public void OldSaveWithoutCarvingsLoads()
        {
            var data = JsonUtility.FromJson<SaveData>("{\"seed\":5,\"scratches\":[]}");
            Assert.IsNotNull(data.carvings);
            Assert.AreEqual(0, data.carvings.Count);
        }
    }
}

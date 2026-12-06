using System.IO;
using NUnit.Framework;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Tests
{
    public class SaveStoreTests
    {
        private string folder;
        private SaveStore store;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "le-save-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            store = new SaveStore(Path.Combine(folder, "slot"));
        }

        [TearDown]
        public void TearDown() => Directory.Delete(folder, true);

        private static SaveData Sample(int seed)
        {
            var d = new SaveData { seed = seed, totalHours = 51.25 };
            d.player.position = new Vector3(12.5f, 3f, -400f);
            d.player.health = 63f;
            d.player.isCoveredWithHide = true;
            d.player.slots.Add(new SlotSave { slot = 2, stack = new StackSave { item = "stick", count = 4, collectedAtHour = 30.5 } });
            var chunk = new ChunkSave { x = -1, y = 7 };
            chunk.taken.Add(14);
            chunk.branches.Add(new CountSave { id = 3, count = 2 });
            d.world.chunks.Add(chunk);
            d.structures.Add(new StructureSave { recipe = "campfire", lit = true, fuelMinutes = 77f });
            d.droppedItems.Add(new DroppedItemSave
            {
                stack = new StackSave { item = "bone", count = 1, collectedAtHour = 48.5 },
                position = new Vector3(3f, 0.2f, 7f),
                hasFoodScraps = true,
                foodScrapsRotAtHour = 120.25
            });
            return d;
        }

        [Test]
        public void WrittenSaveReadsBack()
        {
            Assert.AreEqual(SaveResult.Ok, store.Write(Sample(99)));
            Assert.AreEqual(SaveResult.Ok, store.TryRead(out var d));
            Assert.AreEqual(99, d.seed);
            Assert.AreEqual(51.25, d.totalHours);
            Assert.AreEqual(new Vector3(12.5f, 3f, -400f), d.player.position);
            Assert.IsTrue(d.player.isCoveredWithHide);
            Assert.AreEqual("stick", d.player.slots[0].stack.item);
            Assert.AreEqual(14, d.world.chunks[0].taken[0]);
            Assert.AreEqual(2, d.world.chunks[0].branches[0].count);
            Assert.IsTrue(d.structures[0].lit);
            Assert.AreEqual("bone", d.droppedItems[0].stack.item);
            Assert.IsTrue(d.droppedItems[0].hasFoodScraps);
            Assert.AreEqual(120.25, d.droppedItems[0].foodScrapsRotAtHour);
        }

        [Test]
        public void LegacyDroppedItemsDoNotHaveFoodScrapsByDefault()
        {
            const string json = "{\"droppedItems\":[{\"stack\":{\"item\":\"bone\",\"count\":1}}]}";
            var data = JsonUtility.FromJson<SaveData>(json);
            Assert.IsNotNull(data.droppedItems);
            Assert.IsFalse(data.droppedItems[0].hasFoodScraps);
            Assert.AreEqual(0d, data.droppedItems[0].foodScrapsRotAtHour);
        }

        [Test]
        public void CheatFlagAndHistorySurviveSaveLoad()
        {
            var sample = Sample(123);
            sample.cheatsUsed = true;
            sample.cheatHistory.Add(new CheatHistoryEntrySave
            {
                realDateTime = "2026-12-02 21:35:12 +02:00",
                gameDay = 4,
                gameTime = "06:15",
                command = "give hide 2"
            });

            Assert.AreEqual(SaveResult.Ok, store.Write(sample));
            Assert.AreEqual(SaveResult.Ok, store.TryRead(out var loaded));
            Assert.IsTrue(loaded.cheatsUsed);
            Assert.AreEqual(1, loaded.cheatHistory.Count);
            Assert.AreEqual("2026-12-02 21:35:12 +02:00", loaded.cheatHistory[0].realDateTime);
            Assert.AreEqual(4, loaded.cheatHistory[0].gameDay);
            Assert.AreEqual("06:15", loaded.cheatHistory[0].gameTime);
            Assert.AreEqual("give hide 2", loaded.cheatHistory[0].command);
        }

        [Test]
        public void LegacySaveWithoutHideCoverDefaultsToUncovered()
        {
            const string json = "{\"format\":\"last-ember-save\",\"version\":1,\"player\":{\"health\":70}}";
            var data = JsonUtility.FromJson<SaveData>(json);
            Assert.IsNotNull(data.player);
            Assert.IsFalse(data.player.isCoveredWithHide);
        }

        [Test]
        public void LegacySaveWithoutSleepIsRestedWithNoSleepSpot()
        {
            const string json = "{\"format\":\"last-ember-save\",\"version\":1,\"player\":{\"health\":70}}";
            var data = JsonUtility.FromJson<SaveData>(json);
            Assert.AreEqual(100f, data.player.rest);
            Assert.IsFalse(data.player.hasSleepSpot);
        }

        [Test]
        public void NoSaveIsMissing()
        {
            Assert.IsFalse(store.HasSave);
            Assert.AreEqual(SaveResult.Missing, store.TryRead(out _));
            Assert.AreEqual(SaveResult.Missing, store.Export(Path.Combine(folder, "out.ember")));
        }

        [Test]
        public void ExportedFileCanBeImportedElsewhere()
        {
            store.Write(Sample(5));
            string file = Path.Combine(folder, "export.ember");
            Assert.AreEqual(SaveResult.Ok, store.Export(file));

            var other = new SaveStore(Path.Combine(folder, "other"));
            Assert.AreEqual(SaveResult.Ok, other.Import(file));
            other.TryRead(out var d);
            Assert.AreEqual(5, d.seed);
        }

        [Test]
        public void ExportFallsBackToBackupWhenMainSaveIsCorrupt()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            File.WriteAllText(store.MainPath, "damaged save");

            string exported = Path.Combine(folder, "backup-export.ember");
            Assert.AreEqual(SaveResult.Ok, store.Export(exported));
            Assert.AreEqual(SaveResult.Ok, SaveStore.ReadFile(exported, out var data));
            Assert.AreEqual(1, data.seed);
        }

        [TestCase("hello")]
        [TestCase("{}")]
        [TestCase("{\"format\":\"last-ember-save\",\"version\":1,\"seed\":0}")]
        public void BadFileIsRejectedAndTheSaveStays(string content)
        {
            store.Write(Sample(5));
            string file = Path.Combine(folder, "bad.ember");
            File.WriteAllText(file, content);

            Assert.AreEqual(SaveResult.Corrupt, store.Import(file));
            store.TryRead(out var d);
            Assert.AreEqual(5, d.seed);
        }

        [Test]
        public void SaveFromANewerGameIsRefused()
        {
            string file = Path.Combine(folder, "new.ember");
            File.WriteAllText(file, "{\"format\":\"last-ember-save\",\"version\":999,\"seed\":3}");
            Assert.AreEqual(SaveResult.Newer, store.Import(file));
        }

        [Test]
        public void DamagedSaveFallsBackToTheBackup()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            File.WriteAllText(store.MainPath, "half a fi");
            Assert.AreEqual(SaveResult.Ok, store.TryRead(out var d));
            Assert.AreEqual(1, d.seed);

            store.Write(Sample(3)); // the damaged file must not replace the good backup
            SaveStore.ReadFile(store.BackupPath, out var old);
            Assert.AreEqual(1, old.seed);
        }

        [Test]
        public void LostSaveFileStillContinuesFromTheBackup()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            File.Delete(store.MainPath);
            Assert.IsTrue(store.HasSave);
            Assert.AreEqual(SaveResult.Ok, store.TryRead(out var d));
            Assert.AreEqual(1, d.seed);
        }

        [Test]
        public void PreviousSaveIsKeptAsBackup()
        {
            store.Write(Sample(1));
            store.Write(Sample(2));
            Assert.AreEqual(SaveResult.Ok, SaveStore.ReadFile(store.BackupPath, out var old));
            Assert.AreEqual(1, old.seed);
        }
    }
}

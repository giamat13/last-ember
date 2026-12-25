using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using LastEmber.Core;
using LastEmber.UI;

namespace LastEmber.Tests
{
    public class UpdateDownloadTests
    {
        private string folder, game, output, work;
        private byte[] zip, big;
        private string digest, list;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "le-update-" + Guid.NewGuid().ToString("N"));
            game = Path.Combine(folder, "game");
            output = Path.Combine(folder, "update.zip");
            work = Path.Combine(folder, "blocks");
            Directory.CreateDirectory(Path.Combine(game, "data"));

            big = new byte[300000]; // does not compress, so it spans many blocks
            new Random(1).NextBytes(big);
            var memory = new MemoryStream();
            var lines = "";
            using (var release = new ZipArchive(memory, ZipArchiveMode.Create, true))
                foreach (var (path, bytes) in new[] { ("same.bin", new byte[] { 1, 2, 3 }), ("data/big.bin", big), ("new.txt", new byte[] { 9 }) })
                {
                    using (var entry = release.CreateEntry(path).Open()) entry.Write(bytes, 0, bytes.Length);
                    File.WriteAllBytes(Path.Combine(folder, "tmp"), bytes);
                    lines += UpdateDownload.Sha256(Path.Combine(folder, "tmp")) + "  " + path + "\n";
                }
            zip = memory.ToArray();
            list = lines;
            File.WriteAllBytes(Path.Combine(folder, "zip"), zip);
            digest = "sha256:" + UpdateDownload.Sha256(Path.Combine(folder, "zip"));
            File.WriteAllBytes(Path.Combine(game, "same.bin"), new byte[] { 1, 2, 3 });
            File.WriteAllBytes(Path.Combine(game, "data", "big.bin"), new byte[] { 0 });
        }

        [TearDown]
        public void TearDown() => Directory.Delete(folder, true);

        private byte[] Range(long from, long to) => zip.Skip((int)from).Take((int)(to - from + 1)).ToArray();

        private UpdateDownload New(Func<long, long, byte[]> fetch) => new UpdateDownload(fetch, zip.Length, work, 4096);

        [Test]
        public void TakesOnlyTheChangedFiles()
        {
            New(Range).Run(output, digest, game, list);
            using var made = ZipFile.OpenRead(output);
            CollectionAssert.AreEquivalent(new[] { "data/big.bin", "new.txt" }, made.Entries.Select(e => e.FullName));
            var read = new MemoryStream();
            using (var entry = made.GetEntry("data/big.bin").Open()) entry.CopyTo(read);
            CollectionAssert.AreEqual(big, read.ToArray());
            Assert.IsFalse(Directory.Exists(work));
        }

        [Test]
        public void TakesTheWholeZipWithoutAList()
        {
            New(Range).Run(output, digest, game, null);
            CollectionAssert.AreEqual(zip, File.ReadAllBytes(output));
        }

        [Test]
        public void GoesOnFromWhereItStopped()
        {
            int blocks = 0;
            Assert.Throws<OperationCanceledException>(() => New((a, b) =>
                ++blocks > 20 ? throw new OperationCanceledException() : Range(a, b)).Run(output, digest, game, null));
            long asked = 0;
            var again = New((a, b) => { asked += b - a + 1; return Range(a, b); });
            again.Run(output, digest, game, null);
            Assert.AreEqual(zip.Length - 20 * 4096, asked);
            CollectionAssert.AreEqual(zip, File.ReadAllBytes(output));
        }

        [Test]
        public void ABadDownloadIsThrownAway()
        {
            Assert.Throws<InvalidDataException>(() => New(Range).Run(output, "sha256:0", game, null));
            Assert.IsFalse(File.Exists(output));
            Assert.IsFalse(Directory.Exists(work));
        }

        [TestCase("../out.txt")]
        [TestCase("/root.txt")]
        [TestCase("C:/out.txt")]
        [TestCase("a\\b.txt")]
        public void PathsOutsideTheGameAreRefused(string path) =>
            Assert.Throws<InvalidDataException>(() => UpdateDownload.Parse(new string('a', 64) + "  " + path));
    }

    public class SaveBackupsTests
    {
        private string folder, copies;
        private SaveStore store;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "le-backup-" + Guid.NewGuid().ToString("N"));
            store = new SaveStore(Path.Combine(folder, "world"));
            copies = Path.Combine(folder, "world", "Backups");
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        private void Play(double hours) => Assert.AreEqual(SaveResult.Ok, store.Write(new SaveData { seed = 5, totalHours = hours }));

        [Test]
        public void RestoreGoesBackAndKeepsThePresent()
        {
            Play(10);
            Assert.AreEqual(SaveResult.Ok, SaveBackups.Create(store, copies, BackupKind.Manual));
            Play(80);
            var old = SaveBackups.List(copies).Single();
            Assert.AreEqual(1, old.day);

            Assert.AreEqual(SaveResult.Ok, SaveBackups.Restore(store, copies, old.path));

            store.TryRead(out var now);
            Assert.AreEqual(10, now.totalHours);
            var all = SaveBackups.List(copies);
            Assert.AreEqual(2, all.Count);
            Assert.AreEqual(4, all.Single(b => b.kind == BackupKind.Restore).day); // the world as it was before the restore
        }

        [Test]
        public void PictureAndNameGoWithTheBackup()
        {
            Play(10);
            string picture = WorldPictures.Eye(Path.Combine(folder, "world"));
            File.WriteAllBytes(picture, new byte[] { 1 });
            SaveBackups.Create(store, copies, BackupKind.Save);
            var first = SaveBackups.List(copies).Single();
            Assert.IsTrue(SaveBackups.Rename(first.path, "Before the hunt"));
            for (int i = 0; i < SaveBackups.Kept + 2; i++) { Play(20 + i); File.WriteAllBytes(picture, new byte[] { 2 }); SaveBackups.Create(store, copies, BackupKind.Save); }

            var named = SaveBackups.List(copies).Single(b => b.name == "Before the hunt"); // a name keeps it
            SaveBackups.Restore(store, copies, named.path);
            CollectionAssert.AreEqual(new byte[] { 1 }, File.ReadAllBytes(picture));
            SaveBackups.Delete(named.path);
            Assert.IsFalse(File.Exists(named.PicturePath));
        }

        [Test]
        public void TheCloudHoldsThePlayersOwnBackupsFirst()
        {
            SaveBackup Local(string file, string name = "") => new SaveBackup { path = file + ".ember", name = name };
            var cloud = new System.Collections.Generic.List<LastEmber.Net.CloudBackups.Entry>
                { new LastEmber.Net.CloudBackups.Entry { file = "1-manual", parts = 2 }, new LastEmber.Net.CloudBackups.Entry { file = "2-save", parts = 1 } };
            var kept = LastEmber.Net.CloudBackups.Choose(cloud, new System.Collections.Generic.List<SaveBackup> { Local("4-save"), Local("3-save"), Local("0-save", "mine") }, 3);
            CollectionAssert.AreEqual(new[] { "1-manual", "0-save", "4-save" }, kept.Select(e => e.file));
            Assert.AreEqual(2, kept[0].parts); // already there: not sent again
        }

        [Test]
        public void OnlyOldAutomaticBackupsAreDropped()
        {
            Play(10);
            SaveBackups.Create(store, copies, BackupKind.Manual);
            for (int i = 0; i < SaveBackups.Kept + 3; i++)
            {
                Play(20 + i);
                SaveBackups.Create(store, copies, BackupKind.Session);
                SaveBackups.Create(store, copies, BackupKind.Session); // not played since: no second copy
            }
            var all = SaveBackups.List(copies);
            Assert.AreEqual(SaveBackups.Kept, all.Count(b => b.kind == BackupKind.Session));
            Assert.AreEqual(1, all.Count(b => b.kind == BackupKind.Manual));
        }

        [Test]
        public void NothingToBackUpInAWorldNeverPlayed() =>
            Assert.AreEqual(SaveResult.Missing, SaveBackups.Create(store, copies, BackupKind.Manual));
    }

    public class NewsNotesTests
    {
        [Test]
        public void FixesAreSplitFromTheNews()
        {
            var (news, fixes) = WhatsNew.Split("Intro\n## Caves (new)\n- Paintings\n## Fixes\n- A crash\n## Sound\n- Wind");
            Assert.AreEqual("Intro\n## Caves (new)\n- Paintings\n## Sound\n- Wind", news);
            Assert.AreEqual("## Fixes\n- A crash", fixes);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace LastEmber.UI
{
    /// <summary>Thrown when a disk is too full for the update.</summary>
    public class NoRoomException : IOException
    {
        public readonly long Megabytes;
        public NoRoomException(long bytes) : base("Not enough room") => Megabytes = bytes / 1000000 + 1;
    }

    /// <summary>
    /// Brings a release down into one zip for the updater, off the main thread. With the release's list of files, only the
    /// files that differ from the installed ones are fetched out of the release zip; without it, the whole zip. Fetched
    /// blocks are kept on disk, so a download that was cut off goes on from where it stopped.
    /// </summary>
    public sealed class UpdateDownload
    {
        private const long Margin = 100 * 1000000L;
        private readonly Func<long, long, byte[]> fetch; // bytes from..to of the release zip
        private readonly long zipSize;
        private readonly string work;                    // the blocks of this release
        private readonly int block;
        private long copied, toCopy, received;

        public static volatile int Limit;                // most bytes a second, 0 = as fast as it goes
        public volatile bool Cancelled;
        public long Size { get; private set; }           // bytes to download, 0 until known
        public float Fraction => toCopy == 0 ? 0f : Math.Min(1f, (float)Interlocked.Read(ref copied) / toCopy);
        public long Received => Interlocked.Read(ref received); // over the network, for the speed

        public UpdateDownload(Func<long, long, byte[]> fetch, long zipSize, string work, int block = 1 << 20)
        {
            this.fetch = fetch;
            this.zipSize = zipSize;
            this.work = work;
            this.block = block;
        }

        /// <summary>
        /// Writes <paramref name="output"/>. <paramref name="list"/>: the release's "sha256  path" lines, or null to take the
        /// whole zip, which must then match <paramref name="digest"/> ("sha256:...").
        /// </summary>
        public void Run(string output, string digest, string game, string list)
        {
            Directory.CreateDirectory(work);
            string part = output + ".part";
            try
            {
                using var source = new RangeStream(zipSize, block, work, Get);
                if (list == null)
                {
                    Size = toCopy = zipSize;
                    CheckRoom(game, Size * 2, Size * 3); // the blocks and the zip; unpacked it is about three times as big
                    using (var file = File.Create(part)) Copy(source, file, null);
                    if (!string.Equals("sha256:" + Sha256(part), digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("digest");
                }
                else
                {
                    var wanted = Changed(Parse(list), game);
                    using var zip = new ZipArchive(source, ZipArchiveMode.Read);
                    var entries = wanted.Select(w => (entry: zip.GetEntry(w.path) ?? throw new InvalidDataException(w.path), w.sha)).ToList();
                    Size = entries.Sum(e => e.entry.CompressedLength);
                    long unpacked = entries.Sum(e => e.entry.Length);
                    toCopy = Math.Max(1, unpacked);
                    CheckRoom(game, Size + unpacked, unpacked);
                    using var stage = new ZipArchive(File.Create(part), ZipArchiveMode.Create);
                    foreach (var (entry, sha) in entries)
                    {
                        using var from = entry.Open();
                        using var to = stage.CreateEntry(entry.FullName, System.IO.Compression.CompressionLevel.NoCompression).Open();
                        using var hash = SHA256.Create();
                        Copy(from, to, hash);
                        hash.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                        if (Hex(hash.Hash) != sha) throw new InvalidDataException(entry.FullName);
                    }
                }
            }
            catch (InvalidDataException)
            {
                Directory.Delete(work, true); // a bad block must not stay for the next try
                File.Delete(part);
                throw;
            }
            File.Delete(output);
            File.Move(part, output);
            Directory.Delete(work, true);
        }

        private void Copy(Stream from, Stream to, HashAlgorithm hash)
        {
            var buffer = new byte[81920];
            int n;
            while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (Cancelled) throw new OperationCanceledException();
                to.Write(buffer, 0, n);
                hash?.TransformBlock(buffer, 0, n, null, 0);
                Interlocked.Add(ref copied, n);
            }
        }

        private void CheckRoom(string game, long temporary, long installed)
        {
            bool sameDisk = string.Equals(Path.GetPathRoot(Path.GetFullPath(work)), Path.GetPathRoot(Path.GetFullPath(game)), StringComparison.OrdinalIgnoreCase);
            Need(work, temporary + (sameDisk ? installed : 0));
            if (!sameDisk) Need(game, installed);
        }

        private static void Need(string folder, long bytes)
        {
            var disk = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder)));
            if (disk.AvailableFreeSpace < bytes + Margin) throw new NoRoomException(bytes + Margin);
        }

        private byte[] Get(long from, long to)
        {
            for (int attempt = 1; ; attempt++)
            {
                if (Cancelled) throw new OperationCanceledException();
                try
                {
                    var bytes = fetch(from, to);
                    Interlocked.Add(ref received, bytes.Length);
                    return bytes;
                }
                catch (Exception e) when (attempt < 4 && (e is IOException || e is WebException)) { Thread.Sleep(1000 * attempt); }
            }
        }

        /// <summary>One range of a file on the server.</summary>
        public static byte[] Http(string url, long from, long to)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "LastEmber";
            request.Timeout = request.ReadWriteTimeout = 20000;
            request.AddRange(from, to);
            using var response = (HttpWebResponse)request.GetResponse();
            if (response.StatusCode != HttpStatusCode.PartialContent) throw new IOException("The server ignored the range");
            using var body = response.GetResponseStream();
            var bytes = new MemoryStream();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var buffer = new byte[16384];
            int n;
            while ((n = body.Read(buffer, 0, buffer.Length)) > 0)
            {
                bytes.Write(buffer, 0, n);
                Thread.Sleep(Wait(bytes.Length, Limit, clock.ElapsedMilliseconds));
            }
            if (bytes.Length != to - from + 1) throw new IOException("Cut short");
            return bytes.ToArray();
        }

        /// <summary>Milliseconds to wait so that this many bytes did not come faster than the limit.</summary>
        public static int Wait(long bytes, int limit, long elapsed) => limit <= 0 ? 0 : (int)Math.Max(0, bytes * 1000 / limit - elapsed);

        /// <summary>The "sha256  path" lines of a release. Paths may only point inside the game folder.</summary>
        public static List<(string sha, string path)> Parse(string list)
        {
            var files = new List<(string, string)>();
            foreach (var line in (list ?? "").Split('\n'))
            {
                var match = Regex.Match(line.TrimEnd('\r'), "^([0-9a-f]{64})  (.+)$");
                if (!match.Success) continue;
                string path = match.Groups[2].Value;
                if (path.Contains(':') || path.Contains('\\') || path.StartsWith("/") || path.Split('/').Contains(".."))
                    throw new InvalidDataException("Bad path in the file list: " + path);
                files.Add((match.Groups[1].Value, path));
            }
            if (files.Count == 0) throw new InvalidDataException("Empty file list");
            return files;
        }

        /// <summary>The files of the list that are missing or different in the game folder.</summary>
        public static List<(string sha, string path)> Changed(List<(string sha, string path)> files, string game) =>
            files.Where(f =>
            {
                string local = Path.Combine(game, f.path);
                return !File.Exists(local) || Sha256(local) != f.sha;
            }).ToList();

        public static string Sha256(string path)
        {
            using var sha = SHA256.Create();
            using var file = File.OpenRead(path);
            return Hex(sha.ComputeHash(file));
        }

        private static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        /// <summary>A file on the server read like a local one, block by block; each block is kept on disk.</summary>
        private sealed class RangeStream : Stream
        {
            private readonly long length;
            private readonly int size;
            private readonly string folder;
            private readonly Func<long, long, byte[]> fetch;
            private byte[] current;
            private long at = -1;

            public RangeStream(long length, int size, string folder, Func<long, long, byte[]> fetch)
            {
                this.length = length;
                this.size = size;
                this.folder = folder;
                this.fetch = fetch;
            }

            public override long Position { get; set; }
            public override long Length => length;
            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => false;

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (Position >= length) return 0;
                long index = Position / size;
                if (index != at) { current = Load(index); at = index; }
                int start = (int)(Position - index * size);
                int n = Math.Min(count, current.Length - start);
                Buffer.BlockCopy(current, start, buffer, offset, n);
                Position += n;
                return n;
            }

            private byte[] Load(long index)
            {
                string file = Path.Combine(folder, index.ToString());
                long from = index * size, to = Math.Min(length, from + size) - 1;
                if (File.Exists(file) && new FileInfo(file).Length == to - from + 1) return File.ReadAllBytes(file);
                var bytes = fetch(from, to);
                File.WriteAllBytes(file + ".tmp", bytes);
                File.Delete(file);
                File.Move(file + ".tmp", file);
                return bytes;
            }

            public override long Seek(long offset, SeekOrigin origin) =>
                Position = origin == SeekOrigin.Begin ? offset : origin == SeekOrigin.Current ? Position + offset : length + offset;

            public override void Flush() { }
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}

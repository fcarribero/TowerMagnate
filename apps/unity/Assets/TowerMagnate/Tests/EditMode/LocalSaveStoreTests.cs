using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class LocalSaveStoreTests
    {
        string directory = "";

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "tm-local-save-" + Guid.NewGuid().ToString("N"), "towers", "42");
        }

        [TearDown]
        public void TearDown()
        {
            var root = Path.GetDirectoryName(Path.GetDirectoryName(directory))!;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        static byte[] Gzip(string text)
        {
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionMode.Compress))
                {
                    var bytes = Encoding.UTF8.GetBytes(text);
                    gzip.Write(bytes, 0, bytes.Length);
                }
                return output.ToArray();
            }
        }

        static LocalSaveMeta Meta(double step, bool uploaded = false, DateTimeOffset? basedOn = null) => new LocalSaveMeta
        {
            Step = step,
            SavedLocalAt = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero),
            BasedOnServerSavedAt = basedOn,
            Uploaded = uploaded,
        };

        static string LongText(int seed)
        {
            var builder = new StringBuilder();
            var random = new Random(seed);
            for (var i = 0; i < 4000; i++) builder.Append(random.Next()).Append(',');
            return builder.ToString();
        }

        [Test]
        public void WriteThenReadRoundTrips()
        {
            var store = new LocalSaveStore(directory);
            var bytes = Gzip(LongText(1));
            var basedOn = new DateTimeOffset(2026, 12, 1, 8, 30, 15, 250, TimeSpan.Zero);
            store.Write(bytes, Meta(1234, true, basedOn));

            Assert.IsTrue(store.TryRead(out var read, out var meta));
            CollectionAssert.AreEqual(bytes, read);
            Assert.AreEqual(1234, meta.Step);
            Assert.AreEqual(new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero), meta.SavedLocalAt);
            Assert.AreEqual(basedOn, meta.BasedOnServerSavedAt);
            Assert.IsTrue(meta.Uploaded);
            Assert.AreEqual(bytes.Length, meta.Bytes);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "latest.tmsave")));
            Assert.IsTrue(File.Exists(Path.Combine(directory, "latest.json")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "latest.tmsave.tmp")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "latest.json.tmp")));

            // A second write replaces the first pair.
            var second = Gzip(LongText(2));
            store.Write(second, Meta(2000));
            Assert.IsTrue(store.TryRead(out read, out meta));
            CollectionAssert.AreEqual(second, read);
            Assert.AreEqual(2000, meta.Step);
            Assert.IsFalse(meta.Uploaded);
            Assert.IsNull(meta.BasedOnServerSavedAt);
        }

        [Test]
        public void NothingWrittenReadsAsNoSave()
        {
            var store = new LocalSaveStore(directory);
            Assert.IsFalse(store.TryRead(out _, out _));
        }

        [Test]
        public void WriteThatFailsBeforeRenameKeepsThePreviousCopy()
        {
            var store = new LocalSaveStore(directory);
            var first = Gzip(LongText(1));
            store.Write(first, Meta(100, true));
            store.AfterTempFilesWritten = () => throw new IOException("crash after the temporary files");

            Assert.Throws<IOException>(() => store.Write(Gzip(LongText(2)), Meta(200)));

            Assert.IsTrue(store.TryRead(out var read, out var meta));
            CollectionAssert.AreEqual(first, read);
            Assert.AreEqual(100, meta.Step);
            Assert.IsTrue(meta.Uploaded);
        }

        [Test]
        public void CrashBetweenTheTwoRenamesKeepsAUsableSave()
        {
            var store = new LocalSaveStore(directory);
            store.Write(Gzip(LongText(1)), Meta(100, true, DateTimeOffset.UtcNow));
            var second = Gzip(LongText(2) + "longer");
            store.AfterSaveRenamed = () => throw new IOException("crash between the renames");

            Assert.Throws<IOException>(() => store.Write(second, Meta(200, true)));

            Assert.IsTrue(store.TryRead(out var read, out var meta));
            CollectionAssert.AreEqual(second, read);
            Assert.AreEqual(-1, meta.Step);
            Assert.IsFalse(meta.Uploaded);
            Assert.IsNull(meta.BasedOnServerSavedAt);
            Assert.AreEqual(second.Length, meta.Bytes);
        }

        [Test]
        public void CrashBetweenTheRenamesWithASaveOfTheSameLengthStillGetsTheConservativeMeta()
        {
            var store = new LocalSaveStore(directory);
            var first = Gzip(LongText(1));
            store.Write(first, Meta(100, true, DateTimeOffset.UtcNow));
            // Same length, other bytes: the old meta must not pass for the new save's.
            var second = (byte[])first.Clone();
            store.AfterSaveRenamed = () => throw new IOException("crash between the renames");

            Assert.Throws<IOException>(() => store.Write(second, Meta(200, true)));

            Assert.IsTrue(store.TryRead(out _, out var meta));
            Assert.AreEqual(-1, meta.Step);
            Assert.IsFalse(meta.Uploaded);
        }

        [Test]
        public void MetaWithWrongLengthIsRebuiltConservatively()
        {
            var store = new LocalSaveStore(directory);
            var bytes = Gzip(LongText(3));
            store.Write(bytes, Meta(500, true, DateTimeOffset.UtcNow));
            var metaPath = Path.Combine(directory, "latest.json");
            var text = File.ReadAllText(metaPath).Replace("\"bytes\":" + bytes.Length, "\"bytes\":" + (bytes.Length + 1));
            File.WriteAllText(metaPath, text);

            Assert.IsTrue(store.TryRead(out var read, out var meta));
            CollectionAssert.AreEqual(bytes, read);
            Assert.AreEqual(-1, meta.Step);
            Assert.IsFalse(meta.Uploaded);
            Assert.IsNull(meta.BasedOnServerSavedAt);
            Assert.AreEqual(bytes.Length, meta.Bytes);

            File.WriteAllText(metaPath, "{\"step\":5,\"uploaded\":true,\"bytes\":" + bytes.Length + "}");
            Assert.IsTrue(store.TryRead(out _, out meta));
            Assert.AreEqual(-1, meta.Step, "a meta without savedLocalAt");

            File.WriteAllText(metaPath, "{ not json");
            Assert.IsTrue(store.TryRead(out _, out meta));
            Assert.AreEqual(-1, meta.Step);

            File.Delete(metaPath);
            Assert.IsTrue(store.TryRead(out _, out meta));
            Assert.AreEqual(-1, meta.Step);
        }

        [Test]
        public void TruncatedSaveIsUnusable()
        {
            var store = new LocalSaveStore(directory);
            var bytes = Gzip(LongText(4));
            store.Write(bytes, Meta(10));
            var savePath = Path.Combine(directory, "latest.tmsave");

            foreach (var length in new[] { bytes.Length - 1, bytes.Length - 8, bytes.Length / 2, 10, 1, 0 })
            {
                File.WriteAllBytes(savePath, bytes.AsSpan(0, length).ToArray());
                Assert.IsFalse(store.TryRead(out _, out _), "truncated to " + length + " bytes");
            }

            var notGzip = Encoding.UTF8.GetBytes("{\"step\":1}");
            File.WriteAllBytes(savePath, notGzip);
            Assert.IsFalse(store.TryRead(out _, out _), "plain JSON");

            var corrupt = (byte[])bytes.Clone();
            corrupt[corrupt.Length / 2] ^= 0xff;
            File.WriteAllBytes(savePath, corrupt);
            Assert.IsFalse(store.TryRead(out _, out _), "a flipped byte");
        }

        [Test]
        public void KeepAsConflictRenamesWithTheTime()
        {
            var store = new LocalSaveStore(directory);
            var bytes = Gzip(LongText(5));
            store.Write(bytes, Meta(10));
            var now = new DateTimeOffset(2026, 12, 3, 14, 5, 9, TimeSpan.Zero);

            var path = store.KeepAsConflict(now);

            Assert.AreEqual(Path.Combine(directory, "conflict-20261203-140509.tmsave"), path);
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "latest.tmsave")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "latest.json")));
            Assert.IsFalse(store.TryRead(out _, out _));
        }

        [Test]
        public void UpdateMetaKeepsTheSaveAndDeleteRemovesBoth()
        {
            var store = new LocalSaveStore(directory);
            var bytes = Gzip(LongText(6));
            store.Write(bytes, Meta(10));
            var savedAt = new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
            var meta = Meta(10, true, savedAt);
            meta.Bytes = bytes.Length;
            store.UpdateMeta(meta);

            Assert.IsTrue(store.TryRead(out var read, out var readMeta));
            CollectionAssert.AreEqual(bytes, read);
            Assert.IsTrue(readMeta.Uploaded);
            Assert.AreEqual(savedAt, readMeta.BasedOnServerSavedAt);

            store.Delete();
            Assert.IsFalse(store.TryRead(out _, out _));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "latest.json")));
        }
    }
}

using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The local copy of the latest save, in persistentDataPath/towers/&lt;userId&gt;/: latest.tmsave
    /// and latest.json beside it. A write never leaves half a file: both go to temporary files first
    /// and are then renamed over the old pair, the save first. The old meta is deleted before the
    /// save rename, so a crash between the two renames leaves the new save with no meta, and
    /// TryRead gives it a conservative one. Called from the save worker, one call at a time.
    /// </summary>
    public sealed class LocalSaveStore
    {
        const string SaveName = "latest.tmsave";
        const string MetaName = "latest.json";
        const string TempSuffix = ".tmp";

        readonly string directory;

        /// <summary>Test hook: runs after both temporary files are written, before any rename.</summary>
        internal Action? AfterTempFilesWritten;

        /// <summary>Test hook: runs after the save rename, before the meta rename.</summary>
        internal Action? AfterSaveRenamed;

        public LocalSaveStore(string directory)
        {
            this.directory = directory ?? throw new ArgumentNullException(nameof(directory));
        }

        public string Directory => directory;

        string SavePath => Path.Combine(directory, SaveName);

        string MetaPath => Path.Combine(directory, MetaName);

        /// <summary>Writes the save and its meta. meta.Bytes is set to the save's length.</summary>
        public void Write(byte[] gzip, LocalSaveMeta meta)
        {
            if (gzip == null) throw new ArgumentNullException(nameof(gzip));
            if (meta == null) throw new ArgumentNullException(nameof(meta));
            var written = meta.Copy();
            written.Bytes = gzip.Length;
            System.IO.Directory.CreateDirectory(directory);
            var saveTemp = SavePath + TempSuffix;
            var metaTemp = MetaPath + TempSuffix;
            WriteDurably(saveTemp, gzip);
            WriteDurably(metaTemp, Encoding.UTF8.GetBytes(MetaJson(written)));
            AfterTempFilesWritten?.Invoke();
            // Without this, a crash after the save rename would pair the new save with the old meta
            // whenever the two saves have the same length.
            if (File.Exists(MetaPath)) File.Delete(MetaPath);
            MoveOver(saveTemp, SavePath);
            AfterSaveRenamed?.Invoke();
            MoveOver(metaTemp, MetaPath);
        }

        /// <summary>
        /// Reads the save when it is usable: it starts with the gzip magic 1f 8b, decompresses to the
        /// end without an error, and its trailer's CRC-32 and length match the data. A meta that is
        /// missing, unreadable or of another length is replaced by a conservative one (Step -1, not
        /// uploaded, no server savedAt). FromGzip on the simulation thread is the last check.
        /// </summary>
        public bool TryRead(out byte[] gzip, out LocalSaveMeta meta)
        {
            gzip = Array.Empty<byte>();
            meta = new LocalSaveMeta();
            byte[] bytes;
            try
            {
                if (!File.Exists(SavePath)) return false;
                bytes = File.ReadAllBytes(SavePath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
            if (!IsCompleteGzip(bytes)) return false;

            gzip = bytes;
            var read = ReadMeta();
            meta = read != null && read.Bytes == bytes.Length
                ? read
                : new LocalSaveMeta
                {
                    Step = -1,
                    SavedLocalAt = new DateTimeOffset(File.GetLastWriteTimeUtc(SavePath), TimeSpan.Zero),
                    BasedOnServerSavedAt = null,
                    Uploaded = false,
                    Bytes = bytes.Length,
                };
            return true;
        }

        /// <summary>Replaces latest.json, the same way Write does.</summary>
        public void UpdateMeta(LocalSaveMeta meta)
        {
            if (meta == null) throw new ArgumentNullException(nameof(meta));
            System.IO.Directory.CreateDirectory(directory);
            var metaTemp = MetaPath + TempSuffix;
            WriteDurably(metaTemp, Encoding.UTF8.GetBytes(MetaJson(meta)));
            MoveOver(metaTemp, MetaPath);
        }

        /// <summary>Whether latest.tmsave exists, usable or not.</summary>
        public bool HasSave => File.Exists(SavePath);

        /// <summary>A free conflict-&lt;yyyyMMdd-HHmmss&gt;.tmsave path in this folder. Creates nothing.</summary>
        public string ConflictPath(DateTimeOffset now)
        {
            var stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var path = Path.Combine(directory, "conflict-" + stamp + ".tmsave");
            for (var n = 2; File.Exists(path); n++) path = Path.Combine(directory, "conflict-" + stamp + "-" + n + ".tmsave");
            return path;
        }

        /// <summary>Writes a conflict file through a temporary file, replacing what is at path.</summary>
        public void WriteConflict(string path, byte[] gzip)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (gzip == null) throw new ArgumentNullException(nameof(gzip));
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + TempSuffix;
            WriteDurably(temp, gzip);
            MoveOver(temp, path);
        }

        /// <summary>Renames latest.tmsave to conflict-&lt;yyyyMMdd-HHmmss&gt;.tmsave, drops its meta and returns the new path.</summary>
        public string KeepAsConflict(DateTimeOffset now)
        {
            if (!File.Exists(SavePath)) throw new InvalidOperationException("There is no local save to keep");
            var path = ConflictPath(now);
            File.Move(SavePath, path);
            if (File.Exists(MetaPath)) File.Delete(MetaPath);
            return path;
        }

        /// <summary>Deletes the save, its meta and any temporary file left by a crash.</summary>
        public void Delete()
        {
            foreach (var path in new[] { SavePath, MetaPath, SavePath + TempSuffix, MetaPath + TempSuffix })
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        static void WriteDurably(string path, byte[] bytes)
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        static void MoveOver(string source, string target)
        {
            if (File.Exists(target)) File.Replace(source, target, null);
            else File.Move(source, target);
        }

        LocalSaveMeta? ReadMeta()
        {
            try
            {
                if (!File.Exists(MetaPath)) return null;
                using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(MetaPath))) { DateParseHandling = DateParseHandling.None })
                {
                    var json = JObject.Load(reader);
                    var step = Present(json, "step");
                    var savedLocalAt = Present(json, "savedLocalAt");
                    var uploaded = Present(json, "uploaded");
                    var bytes = Present(json, "bytes");
                    if (step == null || savedLocalAt == null || uploaded == null || bytes == null) return null;
                    var basedOn = Present(json, "basedOnServerSavedAt");
                    return new LocalSaveMeta
                    {
                        Step = (double)step,
                        SavedLocalAt = ParseTime((string)savedLocalAt!),
                        BasedOnServerSavedAt = basedOn == null ? (DateTimeOffset?)null : ParseTime((string)basedOn!),
                        Uploaded = (bool)uploaded,
                        Bytes = (long)bytes,
                    };
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException
                || e is FormatException || e is InvalidCastException || e is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>The value under the key, or null when it is missing or JSON null.</summary>
        static JToken? Present(JObject json, string key)
        {
            var token = json[key];
            return token == null || token.Type == JTokenType.Null ? null : token;
        }

        static string MetaJson(LocalSaveMeta meta)
        {
            var json = new JObject
            {
                ["step"] = meta.Step,
                ["savedLocalAt"] = meta.SavedLocalAt.ToString("o", CultureInfo.InvariantCulture),
                ["basedOnServerSavedAt"] = meta.BasedOnServerSavedAt?.ToString("o", CultureInfo.InvariantCulture),
                ["uploaded"] = meta.Uploaded,
                ["bytes"] = meta.Bytes,
            };
            return json.ToString(Formatting.None);
        }

        static DateTimeOffset ParseTime(string text) =>
            DateTimeOffset.ParseExact(text, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        /// <summary>One gzip member, read to the end, whose trailer matches the data.</summary>
        static bool IsCompleteGzip(byte[] bytes)
        {
            if (bytes.Length < 18 || bytes[0] != 0x1f || bytes[1] != 0x8b) return false;
            uint crc = 0xffffffff;
            long length = 0;
            try
            {
                using (var gzip = new GZipStream(new MemoryStream(bytes, false), CompressionMode.Decompress))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        crc = Crc32.Update(crc, buffer, read);
                        length += read;
                    }
                }
            }
            catch (Exception e) when (e is InvalidDataException || e is IOException || e is NotSupportedException || e is ArgumentException)
            {
                return false;
            }
            var end = bytes.Length;
            var trailerCrc = (uint)(bytes[end - 8] | bytes[end - 7] << 8 | bytes[end - 6] << 16 | bytes[end - 5] << 24);
            var trailerSize = (uint)(bytes[end - 4] | bytes[end - 3] << 8 | bytes[end - 2] << 16 | bytes[end - 1] << 24);
            return trailerCrc == ~crc && trailerSize == (uint)length;
        }

        static class Crc32
        {
            static readonly uint[] Table = MakeTable();

            static uint[] MakeTable()
            {
                var table = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    var c = n;
                    for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
                    table[n] = c;
                }
                return table;
            }

            public static uint Update(uint crc, byte[] buffer, int count)
            {
                for (var i = 0; i < count; i++) crc = Table[(crc ^ buffer[i]) & 0xff] ^ (crc >> 8);
                return crc;
            }
        }
    }
}

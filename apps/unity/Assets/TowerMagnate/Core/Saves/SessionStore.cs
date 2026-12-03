using System;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core
{
    /// <summary>A logged-in session. Username is null when only the token is known.</summary>
    public sealed class Session
    {
        public readonly string Token;
        public readonly long UserId;
        public readonly string? Username;

        public Session(string token, long userId, string? username)
        {
            Token = token;
            UserId = userId;
            Username = username;
        }
    }

    /// <summary>Keeps the session token between runs in persistentDataPath/session.json.</summary>
    public sealed class SessionStore
    {
        public const string TokenVariable = "TM_SESSION_TOKEN";
        public const string FileName = "session.json";

        readonly string path;
        readonly string tempPath;
        readonly Func<string, string?> env;

        public SessionStore(string persistentDataPath, Func<string, string?> env)
        {
            path = Path.Combine(persistentDataPath, FileName);
            tempPath = path + ".tmp";
            this.env = env ?? throw new ArgumentNullException(nameof(env));
        }

        /// <summary>
        /// TM_SESSION_TOKEN gives a session with that token, user id 0 and no username (the caller asks
        /// the server who it is). Otherwise the file, or null when it is missing or unreadable.
        /// Makes no request.
        /// </summary>
        public Session? Load()
        {
            var fromEnv = env(TokenVariable);
            if (!string.IsNullOrWhiteSpace(fromEnv)) return new Session(fromEnv!.Trim(), 0, null);

            try
            {
                if (!File.Exists(path)) return null;
                var json = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
                var token = (string?)json["token"];
                if (string.IsNullOrEmpty(token)) return null;
                return new Session(token!, (long?)json["userId"] ?? 0, (string?)json["username"]);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is Newtonsoft.Json.JsonException || e is InvalidCastException || e is FormatException || e is OverflowException || e is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// Writes a temporary file, flushes it to disk, then renames it over session.json, so a crash
        /// never leaves half a file. Returns false when the disk refuses (full, locked, read-only);
        /// the session then lasts only for this run.
        /// </summary>
        public bool Save(Session session)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var json = new JObject
                {
                    ["token"] = session.Token,
                    ["userId"] = session.UserId,
                    ["username"] = session.Username,
                };
                var bytes = new UTF8Encoding(false).GetBytes(json.ToString(Newtonsoft.Json.Formatting.None));
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tempPath, path, null);
                else File.Move(tempPath, path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Deletes the saved session. Returns false when a file could not be removed.</summary>
        public bool Clear()
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(tempPath)) File.Delete(tempPath);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}

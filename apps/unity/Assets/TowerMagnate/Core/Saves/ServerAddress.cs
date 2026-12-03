using System;
using System.IO;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core
{
    /// <summary>Finds the server to talk to. Takes the environment and the paths as parameters so Core needs no engine types.</summary>
    public static class ServerAddress
    {
        public const string EnvironmentVariable = "TM_SERVER_URL";
        public const string FileName = "server.json";
        /// <summary>Where `pnpm stack` maps the server (PORT_BASE + 1).</summary>
        public static readonly Uri DevelopmentDefault = new Uri("http://localhost:4101");

        /// <summary>
        /// TM_SERVER_URL, then StreamingAssets/server.json ({ "url": "..." }), then localhost:4101 in a
        /// development build, else null. A value that is not an absolute http or https URL is skipped.
        /// </summary>
        public static Uri? Resolve(Func<string, string?> env, string streamingAssetsPath, bool developmentBuild)
        {
            var fromEnv = Parse(env(EnvironmentVariable));
            if (fromEnv != null) return fromEnv;

            var fromFile = Parse(ReadFileUrl(Path.Combine(streamingAssetsPath, FileName)));
            if (fromFile != null) return fromFile;

            return developmentBuild ? DevelopmentDefault : null;
        }

        static Uri? Parse(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri)) return null;
            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps ? uri : null;
        }

        static string? ReadFileUrl(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return (string?)JObject.Parse(File.ReadAllText(path))["url"];
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is Newtonsoft.Json.JsonException || e is InvalidCastException || e is FormatException || e is ArgumentException)
            {
                return null;
            }
        }
    }
}

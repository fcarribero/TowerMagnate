using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core
{
    /// <summary>One entry of assets/music/manifest.json. File is relative to the manifest.</summary>
    public sealed class MusicTrack
    {
        public MusicTrack(string id, string title, string file, double durationSeconds)
        {
            Id = id;
            Title = title;
            File = file;
            DurationSeconds = durationSeconds;
        }

        public string Id { get; }
        public string Title { get; }
        public string File { get; }
        public double DurationSeconds { get; }
    }

    /// <summary>Reads the music manifest. Port of apps/web/src/audio/musicManifest.ts.</summary>
    public static class MusicManifest
    {
        /// <summary>Skips entries it cannot read. Throws FormatException when there is no "tracks" array.</summary>
        public static IReadOnlyList<MusicTrack> Parse(string json)
        {
            var root = ManifestJson.ParseRoot(json);
            if (root == null || !(root["tracks"] is JArray list))
                throw new FormatException("music manifest has no \"tracks\" array");
            var tracks = new List<MusicTrack>();
            foreach (var entry in list)
            {
                if (!(entry is JObject o)) continue;
                var id = ManifestJson.String(o, "id");
                var title = ManifestJson.String(o, "title");
                var file = ManifestJson.String(o, "file");
                var duration = ManifestJson.Number(o, "durationSeconds");
                if (id == null || title == null || file == null || duration == null) continue;
                tracks.Add(new MusicTrack(id, title, file, duration.Value));
            }
            return tracks;
        }
    }

    static class ManifestJson
    {
        /// <summary>The root object, or null when the text is valid JSON but not an object.</summary>
        public static JObject? ParseRoot(string json)
        {
            try
            {
                return JToken.Parse(json) as JObject;
            }
            catch (Newtonsoft.Json.JsonException e)
            {
                throw new FormatException("manifest is not valid JSON: " + e.Message, e);
            }
        }

        public static string? String(JObject o, string name) =>
            o[name] is JValue v && v.Type == JTokenType.String ? (string?)v.Value : null;

        public static double? Number(JObject o, string name) =>
            o[name] is JValue v && (v.Type == JTokenType.Integer || v.Type == JTokenType.Float)
                ? Convert.ToDouble(v.Value, System.Globalization.CultureInfo.InvariantCulture)
                : (double?)null;

        public static bool? Bool(JObject o, string name) =>
            o[name] is JValue v && v.Type == JTokenType.Boolean ? (bool?)(bool)v.Value! : null;
    }
}

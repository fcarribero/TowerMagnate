using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core
{
    /// <summary>One entry of assets/sfx/manifest.json. The clip is Resources "Sfx/" + Id.</summary>
    public sealed class SfxEffect
    {
        public SfxEffect(string id, float volume, bool loop, string trigger, string? stopTrigger, int minIntervalMs, float? duckOthers)
        {
            Id = id;
            Volume = volume;
            Loop = loop;
            Trigger = trigger;
            StopTrigger = stopTrigger;
            MinIntervalMs = minIntervalMs;
            DuckOthers = duckOthers;
        }

        public string Id { get; }
        public float Volume { get; }
        public bool Loop { get; }
        public string Trigger { get; }

        /// <summary>Stops a looping effect; null for one-shots.</summary>
        public string? StopTrigger { get; }

        /// <summary>Real milliseconds before the effect can start again; 0 means no limit.</summary>
        public int MinIntervalMs { get; }

        /// <summary>Gain for every other effect while this one plays; null means no ducking.</summary>
        public float? DuckOthers { get; }
    }

    /// <summary>Reads the sound effect manifest. Port of apps/web/src/audio/sfxManifest.ts.</summary>
    public static class SfxManifest
    {
        /// <summary>
        /// Skips entries the web parser would reject, and entries that repeat an earlier id. Throws
        /// FormatException when there is no "effects" array.
        /// </summary>
        public static IReadOnlyList<SfxEffect> Parse(string json)
        {
            var root = ManifestJson.ParseRoot(json);
            if (root == null || !(root["effects"] is JArray list))
                throw new FormatException("SFX manifest needs an \"effects\" list");
            var effects = new List<SfxEffect>();
            var seen = new HashSet<string>();
            foreach (var entry in list)
            {
                var effect = entry is JObject o ? ParseEffect(o) : null;
                if (effect == null || !seen.Add(effect.Id)) continue;
                effects.Add(effect);
            }
            return effects;
        }

        static SfxEffect? ParseEffect(JObject o)
        {
            var id = ManifestJson.String(o, "id");
            var trigger = ManifestJson.String(o, "trigger");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(trigger)) return null;
            var volume = ManifestJson.Number(o, "volume");
            if (volume == null || volume < 0 || volume > 1) return null;
            var loop = ManifestJson.Bool(o, "loop");
            if (loop == null) return null;
            if (!(o["files"] is JObject files) || ManifestJson.String(files, "ogg") == null || ManifestJson.String(files, "mp3") == null)
                return null;

            string? stop = null;
            var stopToken = o["stopTrigger"];
            if (stopToken == null) return null;
            if (stopToken.Type != JTokenType.Null)
            {
                stop = ManifestJson.String(o, "stopTrigger");
                if (string.IsNullOrEmpty(stop)) return null;
            }

            var interval = ManifestJson.Number(o, "minIntervalMs");
            if (interval == null || interval < 0) return null;

            float? duck = null;
            var duckToken = o["duckOthers"];
            if (duckToken == null) return null;
            if (duckToken.Type != JTokenType.Null)
            {
                var d = ManifestJson.Number(o, "duckOthers");
                if (d == null || d < 0 || d > 1) return null;
                duck = (float)d.Value;
            }

            return new SfxEffect(id!, (float)volume.Value, loop.Value, trigger!, stop, (int)interval.Value, duck);
        }
    }
}

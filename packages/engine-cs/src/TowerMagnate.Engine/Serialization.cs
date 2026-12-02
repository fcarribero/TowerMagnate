using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Thrown for saved text this engine cannot load.</summary>
    public sealed class SaveFormatException : Exception
    {
        public SaveFormatException(string message) : base(message) { }

        public SaveFormatException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Port of serialization.ts. The save is the JSON of the state, as JSON.stringify writes it.
    /// Unlike the TS engine it runs no migrations: it only reads `schemaVersion` 1.
    /// </summary>
    public static class Serialization
    {
        public const int SchemaVersion = 1;

        private static readonly IContractResolver Resolver = new StateContractResolver();

        /// <summary>
        /// Settings for reading and writing any state, command or event type: camelCase names, JS
        /// number text, no date parsing, unknown fields refused, required fields checked. Shared; do
        /// not change it.
        /// </summary>
        public static readonly JsonSerializerSettings Settings = CreateSettings(true);

        /// <summary>Writes numbers as JS does; used for text.</summary>
        private static readonly JsonSerializer TextSerializer = JsonSerializer.Create(Settings);

        /// <summary>Keeps numbers as doubles in a JToken tree; used for hashing and cloning.</summary>
        internal static readonly JsonSerializer TreeSerializer = JsonSerializer.Create(CreateSettings(false));

        public static string SerializeState(TowerState state)
        {
            var sb = new StringBuilder();
            using (var writer = new JsonTextWriter(new StringWriter(sb, CultureInfo.InvariantCulture)))
            {
                writer.Formatting = Formatting.None;
                TextSerializer.Serialize(writer, state, typeof(TowerState));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Reads saved text back into a state. Throws SaveFormatException for anything it cannot load.
        /// The numbers are read by ExactJson, so the state is the same on every runtime.
        /// </summary>
        public static TowerState DeserializeState(string text)
        {
            JObject obj;
            try
            {
                obj = ExactJson.Parse(text) as JObject
                    ?? throw new SaveFormatException("Saved state is not a JSON object");
            }
            catch (ExactJson.TrailingTextException e)
            {
                throw new SaveFormatException("Saved state has text after its JSON", e);
            }
            catch (FormatException e)
            {
                throw new SaveFormatException("Saved state is not valid JSON", e);
            }

            var version = obj["schemaVersion"];
            if (version == null)
                throw new SaveFormatException("Saved state has no schema version");
            if ((version.Type != JTokenType.Integer && version.Type != JTokenType.Float) || (double)version != SchemaVersion)
                throw new SaveFormatException($"Saved state has schema version {version.ToString(Formatting.None)}; this engine reads only version {SchemaVersion}");

            try
            {
                return obj.ToObject<TowerState>(TreeSerializer)!;
            }
            catch (JsonException e)
            {
                throw new SaveFormatException("Saved state does not match the state model: " + e.Message, e);
            }
        }

        /// <summary>The save as gzip-compressed UTF-8 JSON.</summary>
        public static byte[] ToGzip(TowerState state)
        {
            var bytes = new UTF8Encoding(false).GetBytes(SerializeState(state));
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, true))
            {
                gzip.Write(bytes, 0, bytes.Length);
            }
            return output.ToArray();
        }

        public static TowerState FromGzip(byte[] data)
        {
            string text;
            try
            {
                using var input = new MemoryStream(data);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                using var reader = new StreamReader(gzip, new UTF8Encoding(false, true));
                text = reader.ReadToEnd();
            }
            catch (Exception e) when (e is InvalidDataException || e is DecoderFallbackException)
            {
                throw new SaveFormatException("Saved state is not gzip-compressed UTF-8", e);
            }
            return DeserializeState(text);
        }

        /// <summary>A deep copy through the JSON tree, so it keeps exactly what a save keeps.</summary>
        internal static TowerState CloneState(TowerState state) =>
            JToken.FromObject(state, TreeSerializer).ToObject<TowerState>(TreeSerializer)!;

        private static JsonSerializerSettings CreateSettings(bool jsNumbers)
        {
            var settings = new JsonSerializerSettings
            {
                ContractResolver = Resolver,
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
                MissingMemberHandling = MissingMemberHandling.Error,
                NullValueHandling = NullValueHandling.Include,
                Formatting = Formatting.None,
                Culture = CultureInfo.InvariantCulture,
            };
            if (jsNumbers) settings.Converters.Add(new JsDoubleConverter());
            return settings;
        }

        /// <summary>
        /// camelCase names, and every property that TS does not mark optional must be present when
        /// read (it may still be null), so a missing field never turns into a written default.
        /// </summary>
        private sealed class StateContractResolver : DefaultContractResolver
        {
            public StateContractResolver()
            {
                NamingStrategy = new CamelCaseNamingStrategy();
            }

            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
            {
                var property = base.CreateProperty(member, memberSerialization);
                if (property.Writable && property.NullValueHandling != NullValueHandling.Ignore && property.GetIsSpecified == null)
                    property.Required = Required.AllowNull;
                return property;
            }
        }

        /// <summary>
        /// Writes a double as JSON.stringify does: `3`, not `3.0`; NaN and infinities as null. A null in
        /// a double field then fails to load (TS would load it as null); SerializationTests pins this.
        /// </summary>
        private sealed class JsDoubleConverter : JsonConverter
        {
            public override bool CanRead => false;

            public override bool CanConvert(Type objectType) => objectType == typeof(double) || objectType == typeof(double?);

            public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
            {
                if (value == null)
                {
                    writer.WriteNull();
                    return;
                }
                var number = (double)value;
                if (double.IsNaN(number) || double.IsInfinity(number)) writer.WriteNull();
                else writer.WriteRawValue(JsNumber.ToJsString(number));
            }

            public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) =>
                throw new NotSupportedException();
        }
    }
}

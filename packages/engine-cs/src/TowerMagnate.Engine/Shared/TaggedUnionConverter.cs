using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>
    /// Reads a TS tagged union: picks the case class by the tag property and fills it. Writing uses
    /// the case class's own contract, so the converter only reads.
    /// </summary>
    public abstract class TaggedUnionConverter<TBase> : JsonConverter where TBase : class
    {
        private readonly string _tag;
        private readonly Dictionary<string, Type> _cases;

        protected TaggedUnionConverter(string tag, Dictionary<string, Type> cases)
        {
            _tag = tag;
            _cases = cases;
        }

        public override bool CanWrite => false;

        public override bool CanConvert(Type objectType) => typeof(TBase).IsAssignableFrom(objectType);

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) =>
            throw new NotSupportedException();

        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            var obj = JObject.Load(reader);
            var tag = obj[_tag];
            if (tag == null || tag.Type != JTokenType.String)
                throw new JsonSerializationException($"{typeof(TBase).Name} has no '{_tag}' string");
            var name = (string)tag!;
            if (!_cases.TryGetValue(name, out var caseType))
                throw new JsonSerializationException($"Unknown {typeof(TBase).Name} {_tag} '{name}'");
            var value = Activator.CreateInstance(caseType)!;
            using (var caseReader = obj.CreateReader())
            {
                serializer.Populate(caseReader, value);
            }
            return value;
        }
    }
}

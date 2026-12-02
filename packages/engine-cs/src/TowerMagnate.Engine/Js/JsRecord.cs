using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// String-keyed map that enumerates like a JS object: array-index keys ("0" to "4294967294",
    /// canonical form) in ascending numeric order first, then the other keys in insertion order.
    /// </summary>
    [JsonConverter(typeof(JsRecordConverter))]
    public sealed class JsRecord<T>
    {
        private readonly Dictionary<string, T> _values = new Dictionary<string, T>(StringComparer.Ordinal);
        /// <summary>Integer-like keys in ascending order, each with its key text (canonical, so it is the key itself).</summary>
        private readonly SortedDictionary<uint, string> _indexKeys = new SortedDictionary<uint, string>();
        private readonly List<string> _otherKeys = new List<string>();

        public int Count => _values.Count;

        /// <summary>
        /// Told the key before each Set or Remove changes the record, while the key may still hold its old
        /// value. StepCopy uses it to know what a units record held when a step call began.
        /// </summary>
        internal Action<string>? BeforeChange { get; set; }

        public T this[string key]
        {
            get => _values[key];
            set => Set(key, value);
        }

        public bool TryGetValue(string key, out T value) => _values.TryGetValue(key, out value!);

        public bool ContainsKey(string key) => _values.ContainsKey(key);

        public void Set(string key, T value)
        {
            BeforeChange?.Invoke(key);
            if (_values.ContainsKey(key))
            {
                _values[key] = value;
                return;
            }
            _values[key] = value;
            if (TryParseIndex(key, out var index)) _indexKeys.Add(index, key);
            else _otherKeys.Add(key);
        }

        public bool Remove(string key)
        {
            BeforeChange?.Invoke(key);
            if (!_values.Remove(key)) return false;
            if (TryParseIndex(key, out var index)) _indexKeys.Remove(index);
            else _otherKeys.Remove(key);
            return true;
        }

        public IEnumerable<string> Keys
        {
            get
            {
                foreach (var key in _indexKeys.Values) yield return key;
                foreach (var key in _otherKeys) yield return key;
            }
        }

        public IEnumerable<T> Values
        {
            get
            {
                foreach (var key in Keys) yield return _values[key];
            }
        }

        public IEnumerable<KeyValuePair<string, T>> Entries
        {
            get
            {
                foreach (var key in Keys) yield return new KeyValuePair<string, T>(key, _values[key]);
            }
        }

        private static bool TryParseIndex(string key, out uint index)
        {
            index = 0;
            if (key.Length == 0 || key.Length > 10) return false;
            if (key.Length > 1 && key[0] == '0') return false;
            ulong result = 0;
            foreach (var c in key)
            {
                if (c < '0' || c > '9') return false;
                result = result * 10 + (ulong)(c - '0');
            }
            if (result >= 4294967295UL) return false;
            index = (uint)result;
            return true;
        }
    }

    /// <summary>Non-generic entry point so the attribute on JsRecord&lt;T&gt; works for any T.</summary>
    public sealed class JsRecordConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType) =>
            objectType.IsGenericType && objectType.GetGenericTypeDefinition() == typeof(JsRecord<>);

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }
            var write = typeof(JsRecordConverter).GetMethod(nameof(WriteTyped), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            write.MakeGenericMethod(value.GetType().GetGenericArguments()[0]).Invoke(null, new[] { writer, value, serializer });
        }

        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            var read = typeof(JsRecordConverter).GetMethod(nameof(ReadTyped), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            return read.MakeGenericMethod(objectType.GetGenericArguments()[0]).Invoke(null, new object[] { reader, serializer });
        }

        private static void WriteTyped<T>(JsonWriter writer, JsRecord<T> value, JsonSerializer serializer)
        {
            writer.WriteStartObject();
            foreach (var entry in value.Entries)
            {
                writer.WritePropertyName(entry.Key);
                serializer.Serialize(writer, entry.Value, typeof(T));
            }
            writer.WriteEndObject();
        }

        private static JsRecord<T> ReadTyped<T>(JsonReader reader, JsonSerializer serializer)
        {
            var obj = JObject.Load(reader);
            var record = new JsRecord<T>();
            foreach (var property in obj.Properties())
            {
                record.Set(property.Name, property.Value.ToObject<T>(serializer)!);
            }
            return record;
        }
    }
}

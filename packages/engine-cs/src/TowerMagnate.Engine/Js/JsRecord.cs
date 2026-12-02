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
        /// <summary>One entry. Its value is changed in place, so setting a key that exists leaves enumerations running, as in JS.</summary>
        private sealed class Slot
        {
            public Slot(string key, T value)
            {
                Key = key;
                Value = value;
            }

            public readonly string Key;
            public T Value;
        }

        private readonly Dictionary<string, Slot> _values;
        /// <summary>Entries with integer-like keys, in ascending numeric order. Made on the first such key.</summary>
        private SortedDictionary<uint, Slot>? _indexKeys;
        /// <summary>Entries with the other keys, in insertion order.</summary>
        private readonly List<Slot> _otherKeys;

        public JsRecord()
        {
            _values = new Dictionary<string, Slot>(StringComparer.Ordinal);
            _otherKeys = new List<Slot>();
        }

        private JsRecord(int values, int otherKeys)
        {
            _values = new Dictionary<string, Slot>(values, StringComparer.Ordinal);
            _otherKeys = new List<Slot>(otherKeys);
        }

        /// <summary>
        /// A new record with the same keys in the same order, each value passed through copy. Same as
        /// setting each entry in turn on an empty record, without parsing the keys again.
        /// </summary>
        internal JsRecord<T> Copy(Func<T, T> copy)
        {
            var record = new JsRecord<T>(_values.Count, _otherKeys.Count);
            if (_indexKeys != null && _indexKeys.Count > 0)
            {
                record._indexKeys = new SortedDictionary<uint, Slot>();
                foreach (var pair in _indexKeys)
                {
                    var slot = new Slot(pair.Value.Key, copy(pair.Value.Value));
                    record._values.Add(slot.Key, slot);
                    record._indexKeys.Add(pair.Key, slot);
                }
            }
            foreach (var other in _otherKeys)
            {
                var slot = new Slot(other.Key, copy(other.Value));
                record._values.Add(slot.Key, slot);
                record._otherKeys.Add(slot);
            }
            return record;
        }

        public int Count => _values.Count;

        /// <summary>
        /// Told the key before each Set or Remove changes the record, while the key may still hold its old
        /// value. StepCopy uses it to know what a units record held when a step call began.
        /// </summary>
        internal Action<string>? BeforeChange { get; set; }

        public T this[string key]
        {
            get => _values[key].Value;
            set => Set(key, value);
        }

        public bool TryGetValue(string key, out T value)
        {
            if (_values.TryGetValue(key, out var slot))
            {
                value = slot.Value;
                return true;
            }
            value = default!;
            return false;
        }

        public bool ContainsKey(string key) => _values.ContainsKey(key);

        public void Set(string key, T value)
        {
            BeforeChange?.Invoke(key);
            if (_values.TryGetValue(key, out var existing))
            {
                existing.Value = value;
                return;
            }
            var slot = new Slot(key, value);
            _values[key] = slot;
            if (TryParseIndex(key, out var index)) (_indexKeys ??= new SortedDictionary<uint, Slot>()).Add(index, slot);
            else _otherKeys.Add(slot);
        }

        public bool Remove(string key)
        {
            BeforeChange?.Invoke(key);
            if (!_values.TryGetValue(key, out var slot)) return false;
            _values.Remove(key);
            if (TryParseIndex(key, out var index)) _indexKeys!.Remove(index);
            else _otherKeys.Remove(slot);
            return true;
        }

        public IEnumerable<string> Keys
        {
            get
            {
                if (_indexKeys != null)
                {
                    foreach (var slot in _indexKeys.Values) yield return slot.Key;
                }
                foreach (var slot in _otherKeys) yield return slot.Key;
            }
        }

        public IEnumerable<T> Values
        {
            get
            {
                if (_indexKeys != null)
                {
                    foreach (var slot in _indexKeys.Values) yield return slot.Value;
                }
                foreach (var slot in _otherKeys) yield return slot.Value;
            }
        }

        public IEnumerable<KeyValuePair<string, T>> Entries
        {
            get
            {
                if (_indexKeys != null)
                {
                    foreach (var slot in _indexKeys.Values) yield return new KeyValuePair<string, T>(slot.Key, slot.Value);
                }
                foreach (var slot in _otherKeys) yield return new KeyValuePair<string, T>(slot.Key, slot.Value);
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

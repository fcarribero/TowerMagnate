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
        /// <summary>Goes up each time an index key is added or removed; see IndexOrder.</summary>
        private int _indexVersion;
        private List<Slot>? _indexOrder;
        private int _indexOrderVersion;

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
            if (_values.TryGetValue(key, out var existing))
            {
                existing.Value = value;
                return;
            }
            var slot = new Slot(key, value);
            _values[key] = slot;
            if (TryParseIndex(key, out var index))
            {
                (_indexKeys ??= new SortedDictionary<uint, Slot>()).Add(index, slot);
                _indexVersion++;
            }
            else _otherKeys.Add(slot);
        }

        public bool Remove(string key)
        {
            if (!_values.TryGetValue(key, out var slot)) return false;
            _values.Remove(key);
            if (TryParseIndex(key, out var index))
            {
                _indexKeys!.Remove(index);
                _indexVersion++;
            }
            else _otherKeys.Remove(slot);
            return true;
        }

        /// <summary>The keys in JS order. A struct, so a foreach over it allocates nothing.</summary>
        public KeyView Keys => new KeyView(this);

        /// <summary>The values in JS order. A struct, so a foreach over it allocates nothing.</summary>
        public ValueView Values => new ValueView(this);

        /// <summary>The entries in JS order. A struct, so a foreach over it allocates nothing.</summary>
        public EntryView Entries => new EntryView(this);

        /// <summary>
        /// The index-keyed slots in ascending order, kept in a list that is built again only after an
        /// index key was added or removed, so an enumeration does not walk the sorted dictionary.
        /// </summary>
        private List<Slot>? IndexOrder()
        {
            if (_indexKeys == null) return null;
            if (_indexOrder == null || _indexOrderVersion != _indexVersion)
            {
                _indexOrder ??= new List<Slot>(_indexKeys.Count);
                _indexOrder.Clear();
                foreach (var slot in _indexKeys.Values) _indexOrder.Add(slot);
                _indexOrderVersion = _indexVersion;
            }
            return _indexOrder;
        }

        /// <summary>
        /// Walks the index-keyed slots, then the other keys in insertion order. Like the sorted dictionary
        /// and the list it replaces, it throws when a key of the part it is in was added or removed meanwhile.
        /// </summary>
        private struct SlotEnumerator
        {
            private readonly JsRecord<T> _record;
            private readonly List<Slot>? _index;
            private readonly int _version;
            private int _position;
            private bool _inOthers;
            private List<Slot>.Enumerator _others;

            public SlotEnumerator(JsRecord<T> record)
            {
                _record = record;
                _index = record.IndexOrder();
                _version = record._indexVersion;
                _position = 0;
                _inOthers = false;
                _others = default;
                Current = null!;
            }

            public Slot Current { get; private set; }

            public bool MoveNext()
            {
                if (!_inOthers)
                {
                    if (_index != null)
                    {
                        if (_record._indexVersion != _version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                        if (_position < _index.Count)
                        {
                            Current = _index[_position++];
                            return true;
                        }
                    }
                    _inOthers = true;
                    _others = _record._otherKeys.GetEnumerator();
                }
                if (_others.MoveNext())
                {
                    Current = _others.Current;
                    return true;
                }
                return false;
            }
        }

        public readonly struct KeyView : IEnumerable<string>
        {
            private readonly JsRecord<T> _record;

            internal KeyView(JsRecord<T> record) => _record = record;

            public Enumerator GetEnumerator() => new Enumerator(_record);

            IEnumerator<string> IEnumerable<string>.GetEnumerator() => GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            public struct Enumerator : IEnumerator<string>
            {
                private SlotEnumerator _slots;

                internal Enumerator(JsRecord<T> record) => _slots = new SlotEnumerator(record);

                public string Current => _slots.Current.Key;

                object System.Collections.IEnumerator.Current => Current;

                public bool MoveNext() => _slots.MoveNext();

                public void Reset() => throw new NotSupportedException();

                public void Dispose() { }
            }
        }

        public readonly struct ValueView : IEnumerable<T>
        {
            private readonly JsRecord<T> _record;

            internal ValueView(JsRecord<T> record) => _record = record;

            public Enumerator GetEnumerator() => new Enumerator(_record);

            IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            public struct Enumerator : IEnumerator<T>
            {
                private SlotEnumerator _slots;

                internal Enumerator(JsRecord<T> record) => _slots = new SlotEnumerator(record);

                public T Current => _slots.Current.Value;

                object? System.Collections.IEnumerator.Current => Current;

                public bool MoveNext() => _slots.MoveNext();

                public void Reset() => throw new NotSupportedException();

                public void Dispose() { }
            }
        }

        public readonly struct EntryView : IEnumerable<KeyValuePair<string, T>>
        {
            private readonly JsRecord<T> _record;

            internal EntryView(JsRecord<T> record) => _record = record;

            public Enumerator GetEnumerator() => new Enumerator(_record);

            IEnumerator<KeyValuePair<string, T>> IEnumerable<KeyValuePair<string, T>>.GetEnumerator() => GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            public struct Enumerator : IEnumerator<KeyValuePair<string, T>>
            {
                private SlotEnumerator _slots;

                internal Enumerator(JsRecord<T> record) => _slots = new SlotEnumerator(record);

                public KeyValuePair<string, T> Current => new KeyValuePair<string, T>(_slots.Current.Key, _slots.Current.Value);

                object System.Collections.IEnumerator.Current => Current;

                public bool MoveNext() => _slots.MoveNext();

                public void Reset() => throw new NotSupportedException();

                public void Dispose() { }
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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Every visible text, keyed as the web's strings (ui/strings.ts over ui/spanishStrings.ts), read
    /// from Ui/Resources/Strings/es.json. Placeholders are written <c>{name}</c>; names are ASCII
    /// letters, digits and underscores, as in the web's <c>\{(\w+)\}</c>.
    /// </summary>
    public sealed class StringTable
    {
        const string ErrorPrefix = "error.";

        static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-AR");

        readonly Dictionary<string, string> texts;
        readonly List<string> keys;
        readonly Dictionary<string, string> upper = new Dictionary<string, string>(StringComparer.Ordinal);

        StringTable(Dictionary<string, string> texts, List<string> keys)
        {
            this.texts = texts;
            this.keys = keys;
        }

        /// <summary>Reads a JSON object of key to text. Every value must be a string.</summary>
        public static StringTable Parse(string json)
        {
            var root = JObject.Parse(json);
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            var keys = new List<string>();
            foreach (var property in root.Properties())
            {
                if (property.Value.Type != JTokenType.String)
                {
                    throw new FormatException("String table entry " + property.Name + " is not a string");
                }
                texts[property.Name] = (string)property.Value!;
                keys.Add(property.Name);
            }
            return new StringTable(texts, keys);
        }

        /// <summary>The keys in file order.</summary>
        public IEnumerable<string> Keys => keys;

        public bool Has(string key) => texts.ContainsKey(key);

        public string Get(string key)
        {
            if (texts.TryGetValue(key, out var text)) return text;
            throw new KeyNotFoundException("No string for key " + key);
        }

        /// <summary>
        /// The text with each <c>{name}</c> replaced by the value of that name. Placeholders with
        /// no value stay as written, as in the web's <c>t</c>.
        /// </summary>
        public string Format(string key, params (string Name, string Value)[] values)
        {
            var text = Get(key);
            if (text.IndexOf('{') < 0) return text;
            var output = new StringBuilder(text.Length + 16);
            var index = 0;
            while (index < text.Length)
            {
                var end = PlaceholderEnd(text, index);
                if (end < 0)
                {
                    output.Append(text[index]);
                    index += 1;
                    continue;
                }
                var replaced = false;
                foreach (var value in values)
                {
                    if (value.Name.Length == end - index - 1
                        && string.CompareOrdinal(text, index + 1, value.Name, 0, value.Name.Length) == 0)
                    {
                        output.Append(value.Value);
                        replaced = true;
                        break;
                    }
                }
                if (!replaced) output.Append(text, index, end - index + 1);
                index = end + 1;
            }
            return output.ToString();
        }

        /// <summary>The text in upper case with the es-AR culture, made once per key.</summary>
        public string Upper(string key)
        {
            if (upper.TryGetValue(key, out var cached)) return cached;
            var made = Get(key).ToUpper(Spanish);
            upper[key] = made;
            return made;
        }

        /// <summary>
        /// A text made from the table's strings (a filled template, a part of one) in upper case with
        /// the es-AR culture. A new string each call: callers keep the result.
        /// </summary>
        public string UpperOf(string text) => text.ToUpper(Spanish);

        /// <summary>A text in lower case with the es-AR culture (a unit name inside a sentence). A new string each call.</summary>
        public string LowerOf(string text) => text.ToLower(Spanish);

        /// <summary>The message for a rejected command; codes without a text get <c>error.unknown</c>.</summary>
        public string Error(string? code)
        {
            if (code != null && texts.TryGetValue(ErrorPrefix + code, out var text)) return text;
            return Get(StringKeys.ErrorUnknown);
        }

        /// <summary>The placeholder names in a text, each once, in the order they first appear.</summary>
        public static IReadOnlyList<string> Placeholders(string text)
        {
            var names = new List<string>();
            var index = 0;
            while (index < text.Length)
            {
                var end = PlaceholderEnd(text, index);
                if (end < 0)
                {
                    index += 1;
                    continue;
                }
                var name = text.Substring(index + 1, end - index - 1);
                if (!names.Contains(name)) names.Add(name);
                index = end + 1;
            }
            return names;
        }

        /// <summary>The index of the closing brace when a placeholder starts at <paramref name="start"/>, else -1.</summary>
        static int PlaceholderEnd(string text, int start)
        {
            if (text[start] != '{') return -1;
            var index = start + 1;
            while (index < text.Length && IsNameChar(text[index])) index += 1;
            return index > start + 1 && index < text.Length && text[index] == '}' ? index : -1;
        }

        static bool IsNameChar(char c) =>
            (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
    }
}

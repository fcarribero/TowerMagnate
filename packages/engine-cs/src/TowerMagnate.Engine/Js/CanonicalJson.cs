using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Engine
{
    /// <summary>Mirror of canonicalJson in packages/engine/src/hash.ts.</summary>
    public static class CanonicalJson
    {
        public static string Write(JToken token)
        {
            var sb = new StringBuilder();
            WriteToken(sb, token);
            return sb.ToString();
        }

        private static void WriteToken(StringBuilder sb, JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Object:
                    var keys = new List<string>();
                    foreach (var property in ((JObject)token).Properties()) keys.Add(property.Name);
                    JsArray.SortStrings(keys);
                    sb.Append('{');
                    for (var i = 0; i < keys.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteString(sb, keys[i]);
                        sb.Append(':');
                        WriteToken(sb, ((JObject)token)[keys[i]]!);
                    }
                    sb.Append('}');
                    break;
                case JTokenType.Array:
                    sb.Append('[');
                    var first = true;
                    foreach (var item in (JArray)token)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteToken(sb, item);
                    }
                    sb.Append(']');
                    break;
                case JTokenType.String:
                    WriteString(sb, (string)token!);
                    break;
                case JTokenType.Integer:
                case JTokenType.Float:
                    var number = Convert.ToDouble(((JValue)token).Value, CultureInfo.InvariantCulture);
                    sb.Append(double.IsNaN(number) || double.IsInfinity(number) ? "null" : JsNumber.ToJsString(number));
                    break;
                case JTokenType.Boolean:
                    sb.Append((bool)token ? "true" : "false");
                    break;
                case JTokenType.Null:
                    sb.Append("null");
                    break;
                default:
                    throw new NotSupportedException("Cannot write " + token.Type + " as canonical JSON");
            }
        }

        /// <summary>JSON.stringify for a string: control characters and lone surrogates are escaped.</summary>
        private static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                        {
                            sb.Append(c).Append(value[i + 1]);
                            i++;
                        }
                        else if (char.IsSurrogate(c))
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }
    }
}

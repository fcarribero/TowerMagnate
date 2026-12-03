using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Reads JSON text into a JToken tree, the way JSON.parse reads it, with numbers read by this class
    /// instead of the runtime's double.Parse. Mono and IL2CPP parse some texts one bit off, and every
    /// runtime truncates an integer too big for a long, so a save would load differently from one
    /// runtime to another. Here an integer that fits a long is a long token, and any other number is
    /// the nearest double, ties to even, as in JavaScript.
    /// </summary>
    public static class ExactJson
    {
        /// <summary>The deepest nesting of objects and arrays Parse reads; deeper text throws SaveFormatException.</summary>
        public const int MaxDepth = 64;

        /// <summary>Parses `text`; throws FormatException for text that is not one JSON value.</summary>
        public static JToken Parse(string text)
        {
            var reader = new Reader(text);
            reader.SkipSpace();
            var value = reader.ReadValue();
            reader.SkipSpace();
            if (!reader.AtEnd) throw new TrailingTextException(reader.Position);
            return value;
        }

        /// <summary>The JSON value ended before the end of the text.</summary>
        public sealed class TrailingTextException : FormatException
        {
            public TrailingTextException(int position) : base("Text after the JSON value at " + position) { }
        }

        /// <summary>The nearest double to the decimal number text (JSON number grammar), ties to even.</summary>
        public static double ParseDouble(string text)
        {
            var reader = new Reader(text);
            var token = reader.ReadNumber();
            if (!reader.AtEnd) throw new FormatException("Not a JSON number: " + text);
            return token.Type == JTokenType.Integer ? (long)token : (double)token;
        }

        /// <summary>Exact powers of ten as doubles: 10^22 is the last one a double holds exactly.</summary>
        private static readonly double[] ExactPowersOfTen =
        {
            1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11,
            1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22,
        };

        /// <summary>
        /// The nearest double to digits × 10^exponent, ties to even. With at most 15 digits and a power
        /// of ten a double holds exactly, one IEEE multiplication or division rounds correctly (Clinger's
        /// fast path); otherwise the quotient is worked out with big integers.
        /// </summary>
        private static double DecimalToDouble(string digits, int exponent, bool negative)
        {
            var trimmed = digits.TrimStart('0');
            if (trimmed.Length == 0) return negative ? -0.0 : 0.0;
            double result;
            if (trimmed.Length <= 15 && exponent >= -22 && exponent <= 22)
            {
                var mantissa = (double)long.Parse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture);
                result = exponent >= 0 ? mantissa * ExactPowersOfTen[exponent] : mantissa / ExactPowersOfTen[-exponent];
            }
            else
            {
                // Out of range either way: 10^-400 is below half the least subnormal, 10^310 above the largest double.
                var magnitude = trimmed.Length + exponent;
                if (magnitude < -400) result = 0.0;
                else if (magnitude > 310) result = double.PositiveInfinity;
                else
                {
                    var value = BigInteger.Parse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture);
                    result = exponent >= 0
                        ? Quotient(value * BigInteger.Pow(10, exponent), BigInteger.One)
                        : Quotient(value, BigInteger.Pow(10, -exponent));
                }
            }
            return negative ? -result : result;
        }

        private static int BitLength(BigInteger value)
        {
            var bytes = value.ToByteArray();
            var top = bytes.Length - 1;
            while (top > 0 && bytes[top] == 0) top--;
            var bits = top * 8;
            for (int b = bytes[top]; b != 0; b >>= 1) bits++;
            return bits;
        }

        /// <summary>The nearest double to num / den for positive num and den, ties to even.</summary>
        private static double Quotient(BigInteger num, BigInteger den)
        {
            const int MantissaBits = 53;
            const int LeastExponent = 1074;
            // value = q × 2^-shift with q of 53 bits, or fewer for a subnormal.
            var shift = MantissaBits + BitLength(den) - BitLength(num);
            BigInteger q, r;
            while (true)
            {
                if (shift > LeastExponent) shift = LeastExponent;
                var scaledNum = shift >= 0 ? num << shift : num;
                var scaledDen = shift >= 0 ? den : den << -shift;
                q = BigInteger.DivRem(scaledNum, scaledDen, out r);
                var length = BitLength(q);
                if (length > MantissaBits) { shift -= length - MantissaBits; continue; }
                if (length < MantissaBits && shift < LeastExponent) { shift += MantissaBits - length; continue; }
                var twice = r << 1;
                var compare = BigInteger.Compare(twice, scaledDen);
                if (compare > 0 || (compare == 0 && !q.IsEven)) q += 1;
                break;
            }
            // q is at most 2^53 here; q × 2^-shift is the value.
            var exponent = -shift;
            var mantissa = (long)q;
            if (mantissa == 1L << MantissaBits)
            {
                mantissa >>= 1;
                exponent += 1;
            }
            if (mantissa < 1L << (MantissaBits - 1))
            {
                // A subnormal (shift is 1074), or the least normal once rounding carried into bit 52.
                return BitConverter.Int64BitsToDouble(mantissa);
            }
            var biased = exponent + (MantissaBits - 1) + 1023;
            if (biased >= 2047) return double.PositiveInfinity;
            return BitConverter.Int64BitsToDouble(((long)biased << 52) | (mantissa - (1L << (MantissaBits - 1))));
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _at;
            private int _depth;

            public Reader(string text)
            {
                _text = text;
            }

            public int Position => _at;

            public bool AtEnd => _at >= _text.Length;

            private FormatException Error(string what) => new FormatException(what + " at " + _at);

            private char Peek() => _at < _text.Length ? _text[_at] : '\0';

            public void SkipSpace()
            {
                while (_at < _text.Length)
                {
                    var c = _text[_at];
                    if (c != ' ' && c != '\t' && c != '\n' && c != '\r') return;
                    _at++;
                }
            }

            public JToken ReadValue()
            {
                switch (Peek())
                {
                    case '{':
                        return ReadObject();
                    case '[':
                        return ReadArray();
                    case '"':
                        return new JValue(ReadString());
                    case 't':
                        Expect("true");
                        return new JValue(true);
                    case 'f':
                        Expect("false");
                        return new JValue(false);
                    case 'n':
                        Expect("null");
                        return JValue.CreateNull();
                    default:
                        return ReadNumber();
                }
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0) throw Error("Unexpected text");
                _at += word.Length;
            }

            private void Enter()
            {
                if (++_depth > MaxDepth) throw new SaveFormatException("JSON nesting deeper than " + MaxDepth);
            }

            private JObject ReadObject()
            {
                var obj = new JObject();
                Enter();
                _at++;
                SkipSpace();
                if (Peek() == '}')
                {
                    _at++;
                    _depth--;
                    return obj;
                }
                while (true)
                {
                    SkipSpace();
                    if (Peek() != '"') throw Error("Expected a property name");
                    var name = ReadString();
                    SkipSpace();
                    if (Peek() != ':') throw Error("Expected ':'");
                    _at++;
                    SkipSpace();
                    // A repeated name keeps its first place and takes the last value, as in JSON.parse.
                    obj[name] = ReadValue();
                    SkipSpace();
                    var next = Peek();
                    _at++;
                    if (next == '}')
                    {
                        _depth--;
                        return obj;
                    }
                    if (next != ',') throw Error("Expected ',' or '}'");
                }
            }

            private JArray ReadArray()
            {
                var array = new JArray();
                Enter();
                _at++;
                SkipSpace();
                if (Peek() == ']')
                {
                    _at++;
                    _depth--;
                    return array;
                }
                while (true)
                {
                    SkipSpace();
                    array.Add(ReadValue());
                    SkipSpace();
                    var next = Peek();
                    _at++;
                    if (next == ']')
                    {
                        _depth--;
                        return array;
                    }
                    if (next != ',') throw Error("Expected ',' or ']'");
                }
            }

            private string ReadString()
            {
                _at++;
                var start = _at;
                StringBuilder? built = null;
                while (true)
                {
                    if (_at >= _text.Length) throw Error("Unterminated string");
                    var c = _text[_at];
                    if (c == '"')
                    {
                        var tail = _text.Substring(start, _at - start);
                        _at++;
                        return built == null ? tail : built.Append(tail).ToString();
                    }
                    if (c < ' ') throw Error("Control character in a string");
                    if (c != '\\')
                    {
                        _at++;
                        continue;
                    }
                    built ??= new StringBuilder();
                    built.Append(_text, start, _at - start);
                    _at++;
                    if (_at >= _text.Length) throw Error("Unterminated string");
                    var escaped = _text[_at++];
                    switch (escaped)
                    {
                        case '"': built.Append('"'); break;
                        case '\\': built.Append('\\'); break;
                        case '/': built.Append('/'); break;
                        case 'b': built.Append('\b'); break;
                        case 'f': built.Append('\f'); break;
                        case 'n': built.Append('\n'); break;
                        case 'r': built.Append('\r'); break;
                        case 't': built.Append('\t'); break;
                        case 'u':
                            if (_at + 4 > _text.Length ||
                                !int.TryParse(_text.Substring(_at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                            {
                                throw Error("Bad \\u escape");
                            }
                            built.Append((char)code);
                            _at += 4;
                            break;
                        default:
                            throw Error("Bad escape");
                    }
                    start = _at;
                }
            }

            private bool IsDigit() => _at < _text.Length && _text[_at] >= '0' && _text[_at] <= '9';

            /// <summary>A JSON number: a long token for an integer that fits a long, else a double token.</summary>
            public JValue ReadNumber()
            {
                var start = _at;
                var negative = Peek() == '-';
                if (negative) _at++;
                var intStart = _at;
                if (!IsDigit()) throw Error("Expected a value");
                if (Peek() == '0') _at++;
                else while (IsDigit()) _at++;
                var intDigits = _text.Substring(intStart, _at - intStart);
                var fraction = "";
                if (Peek() == '.')
                {
                    _at++;
                    var fracStart = _at;
                    if (!IsDigit()) throw Error("Expected a digit");
                    while (IsDigit()) _at++;
                    fraction = _text.Substring(fracStart, _at - fracStart);
                }
                var exponent = 0;
                var hasExponent = false;
                if (Peek() == 'e' || Peek() == 'E')
                {
                    hasExponent = true;
                    _at++;
                    var expNegative = false;
                    if (Peek() == '+' || Peek() == '-')
                    {
                        expNegative = Peek() == '-';
                        _at++;
                    }
                    if (!IsDigit()) throw Error("Expected a digit");
                    var expStart = _at;
                    while (IsDigit()) _at++;
                    var expText = _text.Substring(expStart, _at - expStart).TrimStart('0');
                    // Past 9 digits the number is 0 or infinity whatever the digits are.
                    exponent = expText.Length > 9 ? 1_000_000_000 : expText.Length == 0 ? 0 : int.Parse(expText, NumberStyles.None, CultureInfo.InvariantCulture);
                    if (expNegative) exponent = -exponent;
                }
                if (fraction.Length == 0 && !hasExponent &&
                    long.TryParse(_text.Substring(start, _at - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole))
                {
                    return new JValue(whole);
                }
                return new JValue(DecimalToDouble(intDigits + fraction, exponent - fraction.Length, negative));
            }
        }
    }
}

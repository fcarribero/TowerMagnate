using System;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace TowerMagnate.Engine
{
    public static class JsNumber
    {
        /// <summary>2^53: below it every integer is a double, and JS prints it with all its digits.</summary>
        private const double MaxSafeInteger = 9007199254740992;

        private const long FirstCached = -1024;
        private const long LastCached = 65535;

        /// <summary>
        /// The text of small integers, made once. Keys built from levels, columns and ids are looked up
        /// every step, and each lookup used to format a new string.
        /// </summary>
        private static readonly string?[] CachedIntegers = new string?[LastCached - FirstCached + 1];

        private static string IntegerText(long value)
        {
            if (value < FirstCached || value > LastCached) return value.ToString(CultureInfo.InvariantCulture);
            var index = value - FirstCached;
            return CachedIntegers[index] ??= value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// .NET Core 3.0+ makes "R" the shortest round-trip text, but Mono (Unity) tries 15 digits and then
        /// jumps to 17, so a value that needs 16 comes out with a 17th digit that JS does not print.
        /// When the text has 16 or more digits, look for a shorter one that still parses back to `d`.
        /// </summary>
        /// <summary>
        /// True when this runtime prints the shortest round-trip text for "R" and parses it back correctly,
        /// as .NET Core 3.0+ does. Mono (Unity) does not: it tries 15 digits and then 17, prints subnormals
        /// wrongly, and throws on some parses. Without it, ToJsString builds the digits itself.
        /// </summary>
        private static readonly bool NativeShortest = NativeIsShortest();

        private static bool NativeIsShortest()
        {
            long[] probes =
            {
                0x3e30e89416d1bdccL, 0x3f4bb13b0de0814fL, 0x415bbd946dbf7ea2L, 0x0000000000000001L,
                0x444b1ae4d6e2ef4fL, 0x7fefffffffffffffL, 0x3fd3333333333334L, 0x000fffffffffffffL,
            };
            // Mono's "R" is only right for the values it was tried on, so no probe set can clear it.
            if (Type.GetType("Mono.Runtime") != null) return false;
            try
            {
                foreach (var bits in probes)
                {
                    var d = BitConverter.Int64BitsToDouble(bits);
                    var text = d.ToString("R", CultureInfo.InvariantCulture);
                    if (double.Parse(text, CultureInfo.InvariantCulture) != d) return false;
                    if (Normalize(text) != Normalize(ExactText(d))) return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Digits and exponent of a number text with trailing zeros removed, so two spellings compare equal.</summary>
        internal static string Normalize(string text)
        {
            if (text.StartsWith("-", StringComparison.Ordinal)) return "-" + Normalize(text.Substring(1));
            var e = text.IndexOfAny(new[] { 'E', 'e' });
            var exponent = e >= 0 ? int.Parse(text.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) : 0;
            var mantissa = e >= 0 ? text.Substring(0, e) : text;
            var dot = mantissa.IndexOf('.');
            var digits = dot >= 0 ? mantissa.Remove(dot, 1) : mantissa;
            var scale = (dot >= 0 ? mantissa.Length - dot - 1 : 0) - exponent;
            var trimmed = digits.TrimStart('0').TrimEnd('0');
            scale -= digits.TrimStart('0').Length - trimmed.Length;
            return trimmed + "/" + scale.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Compares scaled / scale with 10^power.</summary>
        private static int CompareToPowerOfTen(BigInteger scaled, BigInteger scale, int power) =>
            power >= 0
                ? scaled.CompareTo(scale * BigInteger.Pow(10, power))
                : (scaled * BigInteger.Pow(10, -power)).CompareTo(scale);

        /// <summary>
        /// The shortest digits that read back as `d` (closest of those when several), as "-NNNE-xxx",
        /// worked out exactly with integers so no runtime formatting or parsing is involved.
        /// d is m * 2^e2; every quantity is scaled by 2^shift so the half-gaps to the neighbours are integers.
        /// </summary>
        internal static string ExactText(double d)
        {
            var bits = BitConverter.DoubleToInt64Bits(Math.Abs(d));
            var biased = (int)((bits >> 52) & 0x7FF);
            var mantissa = bits & 0xFFFFFFFFFFFFFL;
            if (biased != 0) mantissa |= 1L << 52;
            var e2 = (biased == 0 ? 1 : biased) - 1075;
            var lowerBoundary = mantissa == (1L << 52) && biased > 1;
            var shift = Math.Max(0, 2 - e2);
            var scaled = new BigInteger(mantissa) << (e2 + shift);
            var up = BigInteger.One << (e2 + shift - 1);
            var down = lowerBoundary ? BigInteger.One << (e2 + shift - 2) : up;
            var scale = BigInteger.One << shift;
            var evenMantissa = (mantissa & 1) == 0;
            // The decade of the value, exactly: Log10 can land on the wrong side next to a power of ten.
            var e10 = (int)Math.Floor(Math.Log10(Math.Abs(d)));
            while (CompareToPowerOfTen(scaled, scale, e10) < 0) e10--;
            while (CompareToPowerOfTen(scaled, scale, e10 + 1) >= 0) e10++;
            for (var precision = 1; precision <= 17; precision++)
            {
                var low = BigInteger.Pow(10, precision - 1);
                var high = low * 10;
                int k;
                BigInteger digits, a, b;
                // Rounding up to 10^precision (9.99 to 1.00) moves the digits to the next decade for this precision only.
                var decade = e10;
                while (true)
                {
                    k = decade - precision + 1;
                    a = k < 0 ? BigInteger.Pow(10, -k) : BigInteger.One;
                    b = k >= 0 ? BigInteger.Pow(10, k) : BigInteger.One;
                    digits = (2 * scaled * a + scale * b) / (2 * scale * b);
                    if (digits >= high) decade++;
                    else if (digits < low) decade--;
                    else break;
                }
                // The candidate is digits * b / a and the value is scaled / scale; their difference over a * scale
                // is compared with the half-gap (up or down over scale), so a * scale cancels.
                var difference = digits * b * scale - scaled * a;
                var reach = (difference.Sign >= 0 ? up : down) * a;
                var distance = BigInteger.Abs(difference);
                var fits = evenMantissa ? distance <= reach : distance < reach;
                if (fits || precision == 17)
                    return (d < 0 ? "-" : "") + digits.ToString(CultureInfo.InvariantCulture) + "E" + k.ToString(CultureInfo.InvariantCulture);
            }
            throw new InvalidOperationException("unreachable");
        }

        /// <summary>Same text as JavaScript String(n) (ECMAScript Number::toString).</summary>
        public static string ToJsString(double d)
        {
            if (double.IsNaN(d)) return "NaN";
            if (d == 0) return "0";
            if (double.IsPositiveInfinity(d)) return "Infinity";
            if (double.IsNegativeInfinity(d)) return "-Infinity";
            if (Math.Floor(d) == d && Math.Abs(d) < MaxSafeInteger) return IntegerText((long)d);

            string text;
            if (NativeShortest)
            {
                text = d.ToString("R", CultureInfo.InvariantCulture);
            }
            else
            {
                text = ExactText(d);
            }

            var negative = text[0] == '-';
            if (negative) text = text.Substring(1);

            var exponent = 0;
            var e = text.IndexOfAny(new[] { 'E', 'e' });
            if (e >= 0)
            {
                exponent = int.Parse(text.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                text = text.Substring(0, e);
            }

            var dot = text.IndexOf('.');
            var intLength = dot >= 0 ? dot : text.Length;
            var digits = dot >= 0 ? text.Remove(dot, 1) : text;

            // Value is 0.DIGITS x 10^n once leading and trailing zeros are removed.
            var n = intLength + exponent;
            var start = 0;
            while (start < digits.Length - 1 && digits[start] == '0')
            {
                start++;
                n--;
            }
            digits = digits.Substring(start).TrimEnd('0');
            var k = digits.Length;

            var sb = new StringBuilder();
            if (negative) sb.Append('-');
            if (k <= n && n <= 21)
            {
                sb.Append(digits).Append('0', n - k);
            }
            else if (0 < n && n <= 21)
            {
                sb.Append(digits, 0, n).Append('.').Append(digits, n, k - n);
            }
            else if (-6 < n && n <= 0)
            {
                sb.Append("0.").Append('0', -n).Append(digits);
            }
            else
            {
                var e10 = n - 1;
                sb.Append(digits[0]);
                if (k > 1) sb.Append('.').Append(digits, 1, k - 1);
                sb.Append('e').Append(e10 < 0 ? '-' : '+').Append(Math.Abs(e10).ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}

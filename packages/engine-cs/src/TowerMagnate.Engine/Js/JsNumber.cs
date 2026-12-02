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
        /// True only on .NET 5 or later (CoreCLR), where "R" is the shortest round-trip text and parsing is
        /// shortest and parsing is exact, except next to powers of two (see ToJsString); ExactTextMatchesNativeShortest checks the rest. Mono, IL2CPP and
        /// .NET Framework are not trusted: Mono tries 15 digits then 17, prints subnormals wrongly and
        /// throws on some parses. Anything else gets the integer path (ExactText), which needs no runtime
        /// formatting. A probe set cannot vouch for an unknown runtime, so the runtime name decides.
        /// </summary>
        private static readonly bool NativeShortest = NativeIsShortest();

        private static bool NativeIsShortest()
        {
            var framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
            return framework.StartsWith(".NET ", StringComparison.Ordinal)
                && !framework.StartsWith(".NET Framework", StringComparison.Ordinal)
                && !framework.StartsWith(".NET Native", StringComparison.Ordinal)
                && !framework.StartsWith(".NET Core", StringComparison.Ordinal);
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
                // The value is in decade e10, so its floor at this precision has `precision` digits; the ceiling is one more.
                var k = e10 - precision + 1;
                var a = k < 0 ? BigInteger.Pow(10, -k) : BigInteger.One;
                var b = k >= 0 ? BigInteger.Pow(10, k) : BigInteger.One;
                var floor = scaled * a / (scale * b);
                var bestDigits = BigInteger.Zero;
                var bestDistance = BigInteger.Zero;
                for (var pass = 0; pass < 2; pass++)
                {
                    var digits = pass == 0 ? floor : floor + 1;
                    // The candidate is digits * b / a and the value is scaled / scale; their difference over
                    // a * scale is compared with the half-gap on that side (up or down over scale).
                    var difference = digits * b * scale - scaled * a;
                    var reach = (difference.Sign >= 0 ? up : down) * a;
                    var distance = BigInteger.Abs(difference);
                    var fits = evenMantissa ? distance <= reach : distance < reach;
                    if (!fits) continue;
                    // Closest wins; a tie goes to the even last digit (ECMAScript Number::toString, step 5).
                    if (bestDigits.IsZero || distance < bestDistance || (distance == bestDistance && digits.IsEven))
                    {
                        bestDigits = digits;
                        bestDistance = distance;
                    }
                }
                if (!bestDigits.IsZero)
                    return (d < 0 ? "-" : "") + bestDigits.ToString(CultureInfo.InvariantCulture) + "E" + k.ToString(CultureInfo.InvariantCulture);
            }
            throw new InvalidOperationException("no shortest digits within 17 places");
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
                // .NET's "R" can print a text that reads back as the neighbour below a power of two (2^-25 gives
                // 2.980232238769531E-08, JS prints 2.9802322387695312e-8); the integer path covers those.
                if (double.Parse(text, CultureInfo.InvariantCulture) != d) text = ExactText(d);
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

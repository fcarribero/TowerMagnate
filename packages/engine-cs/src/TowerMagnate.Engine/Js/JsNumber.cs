using System;
using System.Globalization;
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

        /// <summary>Same text as JavaScript String(n) (ECMAScript Number::toString).</summary>
        public static string ToJsString(double d)
        {
            if (double.IsNaN(d)) return "NaN";
            if (d == 0) return "0";
            if (double.IsPositiveInfinity(d)) return "Infinity";
            if (double.IsNegativeInfinity(d)) return "-Infinity";
            if (Math.Floor(d) == d && Math.Abs(d) < MaxSafeInteger) return IntegerText((long)d);

            var text = d.ToString("R", CultureInfo.InvariantCulture);
            if (double.Parse(text, CultureInfo.InvariantCulture) != d)
                text = d.ToString("G17", CultureInfo.InvariantCulture);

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

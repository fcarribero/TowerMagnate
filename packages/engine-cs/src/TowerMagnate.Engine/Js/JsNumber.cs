using System;
using System.Globalization;
using System.Text;

namespace TowerMagnate.Engine
{
    public static class JsNumber
    {
        /// <summary>Same text as JavaScript String(n) (ECMAScript Number::toString).</summary>
        public static string ToJsString(double d)
        {
            if (double.IsNaN(d)) return "NaN";
            if (d == 0) return "0";
            if (double.IsPositiveInfinity(d)) return "Infinity";
            if (double.IsNegativeInfinity(d)) return "-Infinity";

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

using System;
using System.Globalization;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The number and label formats of the web's status bar and windows (statusFormat.ts,
    /// money-text.ts, stressScoreText.ts, levelText in unitWindowModel.ts). The number formats make
    /// their strings from <see cref="DigitBuffer"/>; the HUD writes through DigitBuffer directly.
    /// </summary>
    public static class UiFormat
    {
        /// <summary>The first level the cathedral sits on; levels 101 to 104 are labeled with its name.</summary>
        public const int FirstCathedralLevel = 101;

        /// <summary><c>$2.000.000</c>, <c>-$12.500</c>.</summary>
        public static string Money(double amount)
        {
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength];
            var length = DigitBuffer.WriteMoney(amount, buffer);
            return new string(buffer.Slice(0, length));
        }

        /// <summary>
        /// A money change with its sign, as the web's floating amounts: <c>+$3.000</c>, <c>-$3.000</c>.
        /// An amount that rounds to 0 is <c>$0</c>.
        /// </summary>
        public static string SignedMoney(double amount)
        {
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength + 1];
            var start = 0;
            if (amount >= 0.5) buffer[start++] = '+';
            var length = DigitBuffer.WriteMoney(amount, buffer.Slice(start));
            return new string(buffer.Slice(0, start + length));
        }

        /// <summary><c>2.345</c>.</summary>
        public static string Count(long value)
        {
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength];
            var length = DigitBuffer.WriteCount(value, buffer);
            return new string(buffer.Slice(0, length));
        }

        /// <summary><c>14:35</c>, truncated to the game minute.</summary>
        public static string Time(double step)
        {
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength];
            var length = DigitBuffer.WriteTime(step, buffer);
            return new string(buffer.Slice(0, length));
        }

        /// <summary><c>18°</c>.</summary>
        public static string Temperature(int value)
        {
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength];
            var length = DigitBuffer.WriteTemperature(value, buffer);
            return new string(buffer.Slice(0, length));
        }

        /// <summary>
        /// A 0 to 1 fraction as whole percent digits, rounded half up as the web's
        /// <c>Math.round(x * 100)</c> (<c>0.35</c> gives <c>35</c>). The texts carry the <c>%</c> sign.
        /// </summary>
        public static string Percent(double fraction)
        {
            var whole = Math.Floor(fraction * 100 + 0.5);
            return whole.ToString("F0", CultureInfo.InvariantCulture);
        }

        /// <summary>stressScoreText.ts: one decimal with a comma, then <c>/ 10</c> (<c>3,4 / 10</c>).</summary>
        public static string Stress(StringTable strings, double score)
        {
            return strings.Format(StringKeys.StressScore, ("n", OneDecimal(score)));
        }

        /// <summary>
        /// The level as the ruler and the unit windows show it: <c>12</c>, <c>S3</c> below ground,
        /// the cathedral's name from level 101 up.
        /// </summary>
        public static string LevelLabel(StringTable strings, int level)
        {
            if (level < 0)
            {
                return strings.Format(StringKeys.LevelBasement, ("n", (-level).ToString(CultureInfo.InvariantCulture)));
            }
            if (level >= FirstCathedralLevel) return strings.Get(StringKeys.LevelCathedral);
            return level.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// JavaScript's <c>toFixed(1)</c> with a comma: the nearer of the two tenths around the
        /// value, the larger on a tie.
        /// </summary>
        static string OneDecimal(double value)
        {
            var negative = value < 0;
            var size = Math.Abs(value);
            var low = Math.Floor(size * 10);
            var tenths = size - low / 10 < (low + 1) / 10 - size ? low : low + 1;
            var whole = Math.Floor(tenths / 10);
            var digit = (int)(tenths - whole * 10);
            var text = whole.ToString("F0", CultureInfo.InvariantCulture) + "," + (char)('0' + digit);
            return negative && tenths != 0 ? "-" + text : text;
        }
    }
}

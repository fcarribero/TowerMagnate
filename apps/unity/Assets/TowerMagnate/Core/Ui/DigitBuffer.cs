using System;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The number formats, written into a caller's span so the HUD can show numbers without making
    /// strings. Each writer returns the number of characters written. <see cref="UiFormat"/> makes
    /// its strings from these writers, so each format has one implementation.
    /// </summary>
    public static class DigitBuffer
    {
        /// <summary>A span this long fits every writer's output (a 20-digit money amount with dots, sign and dollar is 28).</summary>
        public const int MaxLength = 32;

        public const char Infinity = '∞';
        public const char Degree = '°';

        /// <summary>
        /// formatMoney in money-text.ts: <c>$</c> and <c>.</c> between thousands, no decimals, the
        /// size rounded half up, the minus before the <c>$</c> (<c>-$12.500</c>) and no minus for an
        /// amount that rounds to 0.
        /// </summary>
        public static int WriteMoney(double amount, Span<char> into) => WriteMoney(amount, false, into);

        /// <summary>As <see cref="WriteMoney(double, Span{char})"/>, or <c>∞</c> alone when <paramref name="infinite"/> is set.</summary>
        public static int WriteMoney(double amount, bool infinite, Span<char> into)
        {
            if (infinite)
            {
                into[0] = Infinity;
                return 1;
            }
            var whole = WholeSize(amount);
            var length = 0;
            if (amount < 0 && whole != 0) into[length++] = '-';
            into[length++] = '$';
            return length + WriteGrouped(whole, into.Slice(length));
        }

        /// <summary>formatCount in statusFormat.ts: <c>.</c> between thousands (<c>2.345</c>, <c>-1.000</c>).</summary>
        public static int WriteCount(long value, Span<char> into)
        {
            if (value >= 0) return WriteGrouped((ulong)value, into);
            into[0] = '-';
            return 1 + WriteGrouped(Magnitude(value), into.Slice(1));
        }

        /// <summary>formatGameTime in statusFormat.ts: <c>HH:MM</c> of the step's game minute, truncated.</summary>
        public static int WriteTime(double step, Span<char> into)
        {
            var minuteOfDay = (long)Math.Floor(step / CalendarText.StepsPerMinute) % CalendarText.MinutesPerDay;
            if (minuteOfDay < 0) minuteOfDay += CalendarText.MinutesPerDay;
            var hour = (int)(minuteOfDay / 60);
            var minute = (int)(minuteOfDay % 60);
            into[0] = (char)('0' + hour / 10);
            into[1] = (char)('0' + hour % 10);
            into[2] = ':';
            into[3] = (char)('0' + minute / 10);
            into[4] = (char)('0' + minute % 10);
            return 5;
        }

        /// <summary>Whole degrees with the degree sign (<c>18°</c>, <c>-3°</c>).</summary>
        public static int WriteTemperature(int value, Span<char> into)
        {
            var length = WriteInt(value, into);
            into[length] = Degree;
            return length + 1;
        }

        /// <summary>Plain digits with a leading minus, no separators.</summary>
        public static int WriteInt(int value, Span<char> into)
        {
            var length = 0;
            if (value < 0) into[length++] = '-';
            var magnitude = Magnitude(value);
            var digits = DigitCount(magnitude);
            for (var index = length + digits - 1; index >= length; index -= 1)
            {
                into[index] = (char)('0' + (int)(magnitude % 10));
                magnitude /= 10;
            }
            return length + digits;
        }

        /// <summary>The rounded size of an amount as JavaScript's Math.round(Math.abs(amount)); NaN is 0.</summary>
        static ulong WholeSize(double amount)
        {
            if (double.IsNaN(amount)) return 0;
            var whole = Math.Floor(Math.Abs(amount) + 0.5);
            return whole >= 18_446_744_073_709_551_615d ? ulong.MaxValue : (ulong)whole;
        }

        static ulong Magnitude(long value) => value < 0 ? (ulong)(-(value + 1)) + 1 : (ulong)value;

        static int WriteGrouped(ulong value, Span<char> into)
        {
            var digits = DigitCount(value);
            var length = digits + (digits - 1) / 3;
            var index = length - 1;
            var written = 0;
            do
            {
                if (written > 0 && written % 3 == 0) into[index--] = '.';
                into[index--] = (char)('0' + (int)(value % 10));
                value /= 10;
                written += 1;
            }
            while (value != 0);
            return length;
        }

        static int DigitCount(ulong value)
        {
            var digits = 1;
            while (value >= 10)
            {
                value /= 10;
                digits += 1;
            }
            return digits;
        }
    }
}

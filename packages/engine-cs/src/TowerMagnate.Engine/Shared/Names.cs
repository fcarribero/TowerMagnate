using System.Text;
using System.Text.RegularExpressions;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of names.ts.</summary>
    public static class Names
    {
        public const double MaxNameLength = 24;

        // JavaScript's \s and trim(): tab, VT, FF, space, NBSP, BOM, the Zs spaces, LF, CR, LS and PS.
        // .NET's \s also matches U+0085 and misses U+FEFF, so the set is spelled out.
        private const string JsSpace = "\\t\\n\\v\\f\\r \\u00a0\\u1680\\u2000-\\u200a\\u2028\\u2029\\u202f\\u205f\\u3000\\ufeff";

        private static readonly Regex WhiteRun = new Regex("[" + JsSpace + "]+", RegexOptions.CultureInvariant);
        private static readonly Regex ControlCharacter = new Regex("\\p{Cc}", RegexOptions.CultureInvariant);
        private static readonly char[] TrimChars = BuildTrimChars();

        private static char[] BuildTrimChars()
        {
            // Code points of the JS whitespace set above.
            int[] codes = { 9, 10, 11, 12, 13, 32, 160, 5760, 8192, 8193, 8194, 8195, 8196, 8197, 8198, 8199, 8200, 8201, 8202, 8232, 8233, 8239, 8287, 12288, 65279 };
            var chars = new char[codes.Length];
            for (var i = 0; i < codes.Length; i++) chars[i] = (char)codes[i];
            return chars;
        }

        /// <summary>
        /// Turns player input into a stored name: whitespace collapsed to single spaces, control
        /// characters dropped, trimmed, and cut to MaxNameLength characters. An empty result is null,
        /// which shows the default name.
        /// </summary>
        public static string? NormalizeName(string input)
        {
            var singleLine = ControlCharacter.Replace(WhiteRun.Replace(input, " "), "").Trim(TrimChars);
            var name = Truncate(singleLine, (int)MaxNameLength).TrimEnd(TrimChars);
            return name == "" ? null : name;
        }

        /// <summary>The first `count` characters, counting a surrogate pair as one as `Array.from` does.</summary>
        private static string Truncate(string text, int count)
        {
            var result = new StringBuilder();
            var taken = 0;
            for (var i = 0; i < text.Length && taken < count; i++)
            {
                result.Append(text[i]);
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    i++;
                    result.Append(text[i]);
                }
                taken++;
            }
            return result.ToString();
        }
    }
}

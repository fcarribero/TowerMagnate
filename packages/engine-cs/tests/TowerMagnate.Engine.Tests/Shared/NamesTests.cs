using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class NamesTests
    {
        private static int CodePoints(string text)
        {
            var count = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
                count++;
            }
            return count;
        }

        [Fact(DisplayName = "trims surrounding whitespace")]
        public void TrimsWhitespace()
        {
            Assert.Equal("Oficinas Sosa", Names.NormalizeName("  Oficinas Sosa  "));
        }

        [Fact(DisplayName = "keeps a name of exactly 24 characters")]
        public void KeepsExactLength()
        {
            var name = new string('a', (int)Names.MaxNameLength);
            Assert.Equal(name, Names.NormalizeName(name));
        }

        [Fact(DisplayName = "cuts a longer name to 24 characters after trimming")]
        public void CutsLongName()
        {
            Assert.Equal(new string('b', 24), Names.NormalizeName("   " + new string('b', 30) + "   "));
        }

        [Fact(DisplayName = "does not leave a trailing space after cutting")]
        public void NoTrailingSpaceAfterCut()
        {
            Assert.Equal(new string('c', 23), Names.NormalizeName(new string('c', 23) + " dddd"));
        }

        [Fact(DisplayName = "counts characters, not UTF-16 units")]
        public void CountsCodePoints()
        {
            var name = new string('\u00f1', 10) + string.Concat(Enumerable.Repeat("\U0001F3E2", 20));
            Assert.Equal(24, CodePoints(Names.NormalizeName(name) ?? ""));
        }

        [Fact(DisplayName = "collapses line breaks and tabs into single spaces")]
        public void CollapsesBreaks()
        {
            Assert.Equal("Caf\u00e9 Central", Names.NormalizeName("Caf\u00e9\n\tCentral"));
        }

        [Fact(DisplayName = "drops control characters")]
        public void DropsControlCharacters()
        {
            Assert.Equal("Hotel Plaza", Names.NormalizeName("Hotel\u0000\u0007 Plaza"));
        }

        [Fact(DisplayName = "returns null for an empty or blank name")]
        public void NullForBlank()
        {
            Assert.Null(Names.NormalizeName(""));
            Assert.Null(Names.NormalizeName("   \n "));
        }

        // Added for the port: JS whitespace is not .NET whitespace (U+FEFF counts, U+0085 does not).
        [Fact(DisplayName = "treats whitespace as JavaScript does")]
        public void JsWhitespace()
        {
            Assert.Equal("a b", Names.NormalizeName("a\ufeff\u00a0\u2003b"));
            Assert.Equal("ab", Names.NormalizeName("a\u0085b"));
            Assert.Equal("a", Names.NormalizeName("\ufeffa\ufeff"));
        }
    }
}

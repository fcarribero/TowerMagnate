using System.Globalization;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of hash.ts.</summary>
    public static class Hash
    {
        private const uint FnvOffsetBasis = 0x811c9dc5;
        private const uint FnvPrime = 0x01000193;

        /// <summary>FNV-1a hash of the state's canonical JSON, as 8 hex digits. Key order does not matter.</summary>
        public static string HashState(TowerState state) =>
            HashJson(JToken.FromObject(state, Serialization.TreeSerializer));

        /// <summary>The same hash for any JSON value, as `hashState` takes any value in TS.</summary>
        public static string HashJson(JToken value)
        {
            var text = CanonicalJson.Write(value);
            var hash = FnvOffsetBasis;
            // charCodeAt reads UTF-16 code units, which is what a C# string holds.
            for (var index = 0; index < text.Length; index++)
            {
                hash ^= text[index];
                hash = unchecked(hash * FnvPrime);
            }
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }
    }
}

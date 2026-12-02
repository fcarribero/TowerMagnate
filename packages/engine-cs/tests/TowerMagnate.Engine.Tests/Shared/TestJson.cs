using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Compares values the way vitest `toEqual` does for plain data: by their JSON.</summary>
    internal static class TestJson
    {
        public static string Canonical(object? value)
        {
            var text = JsonConvert.SerializeObject(value, Serialization.Settings);
            using var reader = new JsonTextReader(new System.IO.StringReader(text)) { DateParseHandling = DateParseHandling.None };
            return CanonicalJson.Write(JToken.ReadFrom(reader));
        }

        public static void AssertEqual(object? expected, object? actual) =>
            Assert.Equal(Canonical(expected), Canonical(actual));
    }
}

using Newtonsoft.Json.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests.Js
{
    public class CanonicalJsonTests
    {
        [Fact(DisplayName = "sorts keys and prints numbers like JSON.stringify")]
        public void SortsAndFormats()
        {
            var token = JToken.Parse("{\"b\":1,\"a\":[0.1,-0.0,1e21]}");
            Assert.Equal("{\"a\":[0.1,0,1e+21],\"b\":1}", CanonicalJson.Write(token));
        }

        [Fact(DisplayName = "escapes strings like JSON.stringify")]
        public void EscapesStrings()
        {
            var token = new JObject { ["k\"\n"] = "a\u0001\t\\\u00e9", ["n"] = JValue.CreateNull(), ["t"] = true };
            Assert.Equal("{\"k\\\"\\n\":\"a\\u0001\\t\\\\\u00e9\",\"n\":null,\"t\":true}", CanonicalJson.Write(token));
        }
    }
}

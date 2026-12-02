using System.Linq;
using Newtonsoft.Json;
using Xunit;

namespace TowerMagnate.Engine.Tests.Js
{
    public class JsRecordTests
    {
        [Fact(DisplayName = "integer-like keys come first in ascending order, then insertion order")]
        public void IntegerKeysFirst()
        {
            var record = new JsRecord<int>();
            record.Set("b", 1);
            record.Set("10", 2);
            record.Set("a", 3);
            record.Set("2", 4);
            Assert.Equal(new[] { "2", "10", "b", "a" }, record.Keys.ToArray());
            Assert.Equal(new[] { 4, 2, 1, 3 }, record.Values.ToArray());
        }

        [Fact(DisplayName = "removing and re-adding a key moves it to the end")]
        public void ReAddMovesToEnd()
        {
            var record = new JsRecord<int>();
            record.Set("b", 1);
            record.Set("10", 2);
            record.Set("a", 3);
            record.Set("2", 4);
            Assert.True(record.Remove("b"));
            Assert.False(record.Remove("b"));
            record.Set("b", 5);
            Assert.Equal(new[] { "2", "10", "a", "b" }, record.Keys.ToArray());
            Assert.Equal(4, record.Count);
        }

        [Fact(DisplayName = "only canonical uint32 below 2^32-1 counts as an array index")]
        public void IndexDetection()
        {
            var record = new JsRecord<int>();
            record.Set("01", 0);
            record.Set("-1", 0);
            record.Set("4294967295", 0);
            record.Set("4294967294", 0);
            record.Set("0", 0);
            Assert.Equal(new[] { "0", "4294967294", "01", "-1", "4294967295" }, record.Keys.ToArray());
        }

        [Fact(DisplayName = "Set on an existing key keeps its position")]
        public void SetKeepsPosition()
        {
            var record = new JsRecord<int>();
            record.Set("x", 1);
            record.Set("y", 2);
            record.Set("x", 9);
            Assert.Equal(new[] { "x", "y" }, record.Keys.ToArray());
            Assert.Equal(9, record["x"]);
            Assert.True(record.TryGetValue("y", out var y));
            Assert.Equal(2, y);
            Assert.False(record.ContainsKey("z"));
        }

        [Fact(DisplayName = "JSON round trip keeps JS order")]
        public void JsonRoundTrip()
        {
            var record = JsonConvert.DeserializeObject<JsRecord<int>>("{\"b\":1,\"10\":2,\"a\":3,\"2\":4}")!;
            Assert.Equal(new[] { "2", "10", "b", "a" }, record.Keys.ToArray());
            Assert.Equal("{\"2\":4,\"10\":2,\"b\":1,\"a\":3}", JsonConvert.SerializeObject(record));
        }
    }
}

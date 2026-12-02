using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class HashTests
    {
        public static IEnumerable<object[]> Fixtures() => StateFixtures.Names();

        [Fact(DisplayName = "ignores key order")]
        public void IgnoresKeyOrder()
        {
            Assert.Equal(
                Hash.HashJson(JToken.Parse("{\"a\":1,\"b\":{\"c\":[1,2],\"d\":\"x\"}}")),
                Hash.HashJson(JToken.Parse("{\"b\":{\"d\":\"x\",\"c\":[1,2]},\"a\":1}")));
        }

        [Fact(DisplayName = "changes when any value changes")]
        public void ChangesWhenAnyValueChanges()
        {
            Assert.NotEqual(Hash.HashJson(JToken.Parse("{\"a\":1,\"b\":[1,2]}")), Hash.HashJson(JToken.Parse("{\"a\":1,\"b\":[2,1]}")));
            Assert.NotEqual(Hash.HashJson(JToken.Parse("{\"step\":1}")), Hash.HashJson(JToken.Parse("{\"step\":2}")));
        }

        [Fact(DisplayName = "returns 8 hex digits")]
        public void ReturnsEightHexDigits()
        {
            Assert.Matches("^[0-9a-f]{8}$", Hash.HashJson(JToken.Parse("{\"step\":0}")));
        }

        [Fact(DisplayName = "gives the TypeScript hashState values")]
        public void MatchesTypeScriptValues()
        {
            Assert.Equal("bb69958d", Hash.HashJson(JToken.Parse("{\"step\":0}")));
            Assert.Equal("383bc289", Hash.HashJson(JToken.Parse("{\"a\":1,\"b\":{\"c\":[1,2],\"d\":\"x\"}}")));
            var obj = new JObject { ["s"] = "é€\U0001F600", ["n"] = 0.1 + 0.2 };
            Assert.Equal("1dc225f3", Hash.HashJson(obj));
        }

        [Theory(DisplayName = "hashes a loaded fixture state like hashState")]
        [MemberData(nameof(Fixtures))]
        public void HashesFixtureLikeTypeScript(string name)
        {
            var state = Serialization.DeserializeState(StateFixtures.Text(name));
            Assert.Equal(StateFixtures.Hash(name), Hash.HashState(state));
        }

        [Theory(DisplayName = "a clone has the same hash and shares nothing")]
        [MemberData(nameof(Fixtures))]
        public void CloneIsDeep(string name)
        {
            var state = Serialization.DeserializeState(StateFixtures.Text(name));
            var clone = state.Clone();
            Assert.Equal(Hash.HashState(state), Hash.HashState(clone));
            clone.Step += 1;
            clone.People.Stress.Add(1);
            clone.Grid.Levels.Remove("1");
            Assert.Equal(StateFixtures.Hash(name), Hash.HashState(state));
            Assert.NotEqual(Hash.HashState(state), Hash.HashState(clone));
        }
    }

    internal static class StateFixtures
    {
        private static readonly string[] All =
        {
            "state-ten-floor-office",
            "state-vertical-slice",
            "state-hundred-floor",
            "state-event-showcase",
            "state-every-unit",
            "state-bomb-search",
            "state-vip-wedding",
        };

        public static IEnumerable<object[]> Names()
        {
            foreach (var name in All) yield return new object[] { name };
        }

        public static string Text(string name) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", name + ".json"));

        public static string Hash(string name) =>
            (string)JObject.Parse(Text("state-hashes"))[name]!;
    }
}

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class SerializationTests
    {
        public static IEnumerable<object[]> Fixtures() => StateFixtures.Names();

        private static string Canonical(string json)
        {
            using var reader = new JsonTextReader(new System.IO.StringReader(json)) { DateParseHandling = DateParseHandling.None };
            return CanonicalJson.Write(JToken.ReadFrom(reader));
        }

        private static JObject ParseObject(string json)
        {
            using var reader = new JsonTextReader(new System.IO.StringReader(json)) { DateParseHandling = DateParseHandling.None };
            return (JObject)JToken.ReadFrom(reader);
        }

        [Theory(DisplayName = "saves a loaded fixture state as the same JSON")]
        [MemberData(nameof(Fixtures))]
        public void RoundTripsFixture(string name)
        {
            var text = StateFixtures.Text(name);
            var saved = Serialization.SerializeState(Serialization.DeserializeState(text));
            Assert.Equal(Canonical(text), Canonical(saved));
        }

        [Fact(DisplayName = "keeps a missing heat missing and a null vipVisit null")]
        public void KeepsMissingAndNull()
        {
            var obj = ParseObject(StateFixtures.Text("state-ten-floor-office"));
            obj.Remove("heat");
            obj["vipVisit"] = JValue.CreateNull();
            var state = Serialization.DeserializeState(obj.ToString(Formatting.None));
            Assert.Null(state.Heat);
            Assert.Null(state.VipVisit);

            var saved = ParseObject(Serialization.SerializeState(state));
            Assert.False(saved.ContainsKey("heat"));
            Assert.True(saved.ContainsKey("vipVisit"));
            Assert.Equal(JTokenType.Null, saved["vipVisit"]!.Type);
            Assert.Equal(Canonical(obj.ToString(Formatting.None)), Canonical(saved.ToString(Formatting.None)));
        }

        [Fact(DisplayName = "refuses a schema version other than 1")]
        public void RefusesOtherSchemaVersion()
        {
            var obj = ParseObject(StateFixtures.Text("state-hundred-floor"));
            obj["schemaVersion"] = 2;
            Assert.Throws<SaveFormatException>(() => Serialization.DeserializeState(obj.ToString(Formatting.None)));
            obj.Remove("schemaVersion");
            Assert.Throws<SaveFormatException>(() => Serialization.DeserializeState(obj.ToString(Formatting.None)));
        }

        [Fact(DisplayName = "refuses text that is not JSON")]
        public void RefusesNonJson()
        {
            Assert.Throws<SaveFormatException>(() => Serialization.DeserializeState("{not json"));
        }

        [Fact(DisplayName = "refuses a field the state model does not have")]
        public void RefusesUnknownField()
        {
            var obj = ParseObject(StateFixtures.Text("state-hundred-floor"));
            obj["somethingNew"] = 1;
            Assert.Throws<SaveFormatException>(() => Serialization.DeserializeState(obj.ToString(Formatting.None)));
        }

        [Fact(DisplayName = "refuses a state with a required field missing")]
        public void RefusesMissingRequiredField()
        {
            var obj = ParseObject(StateFixtures.Text("state-hundred-floor"));
            obj.Remove("lastWeddingDay");
            Assert.Throws<SaveFormatException>(() => Serialization.DeserializeState(obj.ToString(Formatting.None)));
        }

        [Theory(DisplayName = "a gzip round trip keeps the hash")]
        [MemberData(nameof(Fixtures))]
        public void GzipRoundTripKeepsHash(string name)
        {
            var state = Serialization.DeserializeState(StateFixtures.Text(name));
            var bytes = Serialization.ToGzip(state);
            Assert.Equal(0x1f, bytes[0]);
            Assert.Equal(0x8b, bytes[1]);
            Assert.Equal(StateFixtures.Hash(name), Hash.HashState(Serialization.FromGzip(bytes)));
        }

        [Fact(DisplayName = "writes whole numbers as JSON.stringify does")]
        public void WritesNumbersLikeJavaScript()
        {
            var state = Serialization.DeserializeState(StateFixtures.Text("state-hundred-floor"));
            state.Step = 3;
            state.Money = 0.1 + 0.2;
            state.VipDryDays = -0.0;
            var text = Serialization.SerializeState(state);
            Assert.StartsWith("{\"schemaVersion\":1,\"step\":3,", text);
            Assert.Contains("\"money\":0.30000000000000004,", text);
            Assert.Contains("\"vipDryDays\":0,", text);
            Assert.DoesNotContain(".0,", text);
        }

        /// <summary>
        /// JSON.stringify also writes NaN and infinities as null, so the TS engine saves the same text.
        /// TS would then load that null into the rules as money; this engine refuses the save instead,
        /// because a null cannot go into a double field.
        /// </summary>
        [Fact(DisplayName = "writes NaN money as null and refuses to load it back")]
        public void NaNMoneyIsWrittenAsNullAndRefused()
        {
            var state = Serialization.DeserializeState(StateFixtures.Text("state-hundred-floor"));
            state.Money = double.NaN;
            var text = Serialization.SerializeState(state);
            Assert.Contains("\"money\":null,", text);
            Assert.Throws<SaveFormatException>(() => Serialization.DeserializeState(text));
            state.Money = double.PositiveInfinity;
            Assert.Contains("\"money\":null,", Serialization.SerializeState(state));
        }

        [Fact(DisplayName = "tells a missing stayRate from a null one")]
        public void StayRateMissingNullOrNumber()
        {
            var room = "{\"state\":\"clean\",\"stayEndStep\":null,\"checkInStep\":null,\"paidRatio\":null,{0}\"arrivalStep\":null,\"rollDue\":false,\"dirtyChecks\":0}";
            foreach (var stayRate in new[] { "", "\"stayRate\":null,", "\"stayRate\":120,", })
            {
                var json = room.Replace("{0}", stayRate);
                var parsed = JsonConvert.DeserializeObject<HotelRoom>(json, Serialization.Settings)!;
                Assert.Equal(json, JsonConvert.SerializeObject(parsed, Serialization.Settings));
            }
        }

        [Fact(DisplayName = "round-trips a bomb threat with its search")]
        public void RoundTripsBombThreat()
        {
            var json = "{\"kind\":\"bomb\",\"id\":\"e3\",\"decision\":{\"openStep\":10,\"deadlineStep\":70,\"options\":[\"pay\",\"search\"],\"defaultChoice\":\"search\",\"choice\":\"search\"},"
                + "\"ransom\":300000,\"bomb\":{\"x\":12,\"level\":-2},\"search\":{\"bombLevel\":-2,\"levels\":{\"3\":\"taken\",\"-2\":\"unsearched\"},"
                + "\"guards\":{\"17\":{\"level\":3,\"endStep\":null}},\"unreachable\":{\"17\":[5,6]}}}";
            var parsed = JsonConvert.DeserializeObject<ActiveEvent>(json, Serialization.Settings)!;
            var bomb = Assert.IsType<BombThreat>(parsed);
            Assert.Equal(-2, bomb.Bomb.Level);
            Assert.Equal(Canonical(json), Canonical(JsonConvert.SerializeObject(parsed, Serialization.Settings)));
        }

        [Fact(DisplayName = "round-trips queued commands and engine events by their type")]
        public void RoundTripsCommandsAndEvents()
        {
            var commands = "[{\"id\":\"c1\",\"command\":{\"type\":\"demolish\",\"target\":{\"kind\":\"floor\",\"level\":3,\"x0\":10,\"x1\":20}}},"
                + "{\"id\":\"c2\",\"command\":{\"type\":\"acceptStars\"}},"
                + "{\"id\":\"c3\",\"command\":{\"type\":\"setVenueHours\",\"unitId\":\"u4\",\"open\":8,\"close\":20}}]";
            var queued = JsonConvert.DeserializeObject<List<QueuedCommand>>(commands, Serialization.Settings)!;
            Assert.IsType<DemolishFloor>(Assert.IsType<DemolishCommand>(queued[0].Command).Target);
            Assert.Equal(commands, JsonConvert.SerializeObject(queued, Serialization.Settings));

            var events = "[{\"type\":\"unitMoney\",\"step\":5,\"unitId\":\"u1\",\"amount\":-20,\"reason\":\"upkeep\"},"
                + "{\"type\":\"unitMoney\",\"step\":6,\"commandId\":\"c9\",\"unitId\":\"u1\",\"amount\":100,\"reason\":\"refund\"},"
                + "{\"type\":\"news\",\"step\":7,\"key\":\"news.starsUp\",\"unitId\":null,\"params\":{\"n\":2}},"
                + "{\"type\":\"disaster\",\"step\":8,\"kind\":\"fire\",\"cells\":[{\"level\":4,\"x0\":1,\"x1\":2}]}]";
            var parsedEvents = JsonConvert.DeserializeObject<List<EngineEvent>>(events, Serialization.Settings)!;
            Assert.IsType<NewsEvent>(parsedEvents[2]);
            Assert.Equal(Canonical(events), Canonical(JsonConvert.SerializeObject(parsedEvents, Serialization.Settings)));
        }

        private const string RngPattern = @"""rng"":\{[^}]*\}";

        [Theory(DisplayName = "keeps the RNG words as 32-bit integers written as plain digits")]
        [MemberData(nameof(Fixtures))]
        public void KeepsRngWordsAsIntegers(string name)
        {
            var text = StateFixtures.Text(name);
            var rngText = Regex.Match(text, RngPattern).Value;
            var state = Serialization.DeserializeState(text);
            Assert.Equal(rngText, Regex.Match(Serialization.SerializeState(state), RngPattern).Value);
            Assert.Matches(@"^""rng"":\{""a"":\d+,""b"":\d+,""c"":\d+,""d"":\d+\}$", rngText);
        }

        [Fact(DisplayName = "writes an RNG word above 2^31 as JavaScript does")]
        public void WritesLargeRngWords()
        {
            var state = Serialization.DeserializeState(StateFixtures.Text("state-hundred-floor"));
            state.Rng.A = 4294967295u;
            state.Rng.B = 2147483648u;
            state.Rng.C = 0u;
            Assert.Contains("\"rng\":{\"a\":4294967295,\"b\":2147483648,\"c\":0,", Serialization.SerializeState(state));
            Assert.Equal(4294967295u, Serialization.DeserializeState(Serialization.SerializeState(state)).Rng.A);
        }

        [Theory(DisplayName = "writes every record with the key order of the fixture")]
        [MemberData(nameof(Fixtures))]
        public void KeepsRecordKeyOrder(string name)
        {
            var text = StateFixtures.Text(name);
            var state = Serialization.DeserializeState(text);
            var saved = ParseObject(Serialization.SerializeState(state));
            var records = 0;
            CompareRecordOrder(state, ParseObject(text), saved, "$", ref records);
            Assert.True(records > 10, $"Only {records} records were compared");
        }

        /// <summary>
        /// Walks the loaded state with the fixture and the saved JSON beside it. At every JsRecord,
        /// the fixture's keys, the record's keys and the saved keys must be in the same order.
        /// </summary>
        private static void CompareRecordOrder(object? value, JToken? fixture, JToken? saved, string path, ref int records)
        {
            if (value == null || fixture == null || saved == null) return;
            var type = value.GetType();
            if (type.IsPrimitive || value is string) return;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(JsRecord<>))
            {
                records++;
                var keys = ((IEnumerable<string>)type.GetProperty("Keys")!.GetValue(value)!).ToList();
                var fixtureKeys = ((JObject)fixture).Properties().Select(p => p.Name).ToList();
                var savedKeys = ((JObject)saved).Properties().Select(p => p.Name).ToList();
                Assert.True(fixtureKeys.SequenceEqual(keys), $"{path}: record keys {string.Join(",", keys)} != fixture {string.Join(",", fixtureKeys)}");
                Assert.True(fixtureKeys.SequenceEqual(savedKeys), $"{path}: saved keys {string.Join(",", savedKeys)} != fixture {string.Join(",", fixtureKeys)}");
                var indexer = type.GetProperty("Item")!;
                foreach (var key in keys)
                    CompareRecordOrder(indexer.GetValue(value, new object[] { key }), fixture[key], saved[key], path + "." + key, ref records);
                return;
            }
            if (value is IList list)
            {
                for (var i = 0; i < list.Count; i++)
                    CompareRecordOrder(list[i], fixture[i], saved[i], $"{path}[{i}]", ref records);
                return;
            }
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0 || property.GetCustomAttribute<JsonIgnoreAttribute>() != null) continue;
                var jsonName = char.ToLowerInvariant(property.Name[0]) + property.Name.Substring(1);
                CompareRecordOrder(property.GetValue(value), fixture[jsonName], saved[jsonName], path + "." + jsonName, ref records);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Compares every data constant of the ported shared modules with `fixtures/catalog.json`,
    /// which the TypeScript engine wrote from its values. Project 5 removed that engine, so the file is frozen. Functions are
    /// not data and are left out on both sides.
    /// </summary>
    public class CatalogFixtureTests
    {
        private static readonly Dictionary<string, Type> Modules = new Dictionary<string, Type>
        {
            ["Balance"] = typeof(Balance),
            ["People"] = typeof(Shared.People),
            ["PeopleSchedules"] = typeof(PeopleSchedules),
            ["Levels"] = typeof(Levels),
            ["Names"] = typeof(Names),
            ["Cadence"] = typeof(Cadence),
            ["StairsSpacing"] = typeof(StairsSpacing),
            ["Flight"] = typeof(Flight),
            ["Units"] = typeof(Shared.Units),
            ["NewsRules"] = typeof(NewsRules),
            ["Progress"] = typeof(Progress),
            ["Ledger"] = typeof(LedgerCategories),
        };

        private static JObject Fixture()
        {
            var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "catalog.json"));
            using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
            return (JObject)JToken.ReadFrom(reader);
        }

        public static IEnumerable<object[]> ModuleNames() => Modules.Keys.Select(name => new object[] { name });

        private static Dictionary<string, object?> DataMembers(Type type)
        {
            var members = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
                members[field.Name] = field.GetValue(null);
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Static))
                members[property.Name] = property.GetValue(null);
            return members;
        }

        private static string Canonical(JToken token) => CanonicalJson.Write(token);

        private static string CanonicalOf(object? value)
        {
            var text = JsonConvert.SerializeObject(value, Serialization.Settings);
            using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
            return Canonical(JToken.ReadFrom(reader));
        }

        [Theory(DisplayName = "gives every TypeScript constant of the module the same JSON")]
        [MemberData(nameof(ModuleNames))]
        public void ConstantsMatchTypeScript(string module)
        {
            var expected = (JObject)Fixture()["modules"]![module]!;
            var actual = DataMembers(Modules[module]);
            foreach (var entry in expected.Properties())
            {
                Assert.True(actual.ContainsKey(entry.Name), $"{module}.{entry.Name} is missing in C#");
                Assert.True(
                    Canonical(entry.Value) == CanonicalOf(actual[entry.Name]),
                    $"{module}.{entry.Name} differs from TypeScript");
                CheckRecordOrder($"{module}.{entry.Name}", entry.Value, actual[entry.Name]);
            }
        }

        // CanonicalJson sorts keys, so the key order of every JsRecord is checked here: it must equal
        // the property order of the TS object (JSON.stringify keeps insertion order).
        private static void CheckRecordOrder(string path, JToken token, object? value)
        {
            if (value == null) return;
            var type = value.GetType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(JsRecord<>))
            {
                var obj = Assert.IsType<JObject>(token);
                var entries = ((IEnumerable)type.GetProperty("Entries")!.GetValue(value)!).Cast<object>().ToList();
                var keys = entries.Select(e => (string)e.GetType().GetProperty("Key")!.GetValue(e)!).ToList();
                Assert.True(
                    keys.SequenceEqual(obj.Properties().Select(p => p.Name)),
                    $"{path}: key order differs from TypeScript: [{string.Join(", ", keys)}]");
                foreach (var e in entries)
                {
                    var key = (string)e.GetType().GetProperty("Key")!.GetValue(e)!;
                    CheckRecordOrder(path + "." + key, obj[key]!, e.GetType().GetProperty("Value")!.GetValue(e));
                }
            }
            else if (value is string) { }
            else if (value is IEnumerable items && token is JArray array)
            {
                var index = 0;
                foreach (var item in items) CheckRecordOrder(path + "[" + index + "]", array[index++], item);
            }
            else if (token is JObject jobj && !type.IsPrimitive)
            {
                foreach (var prop in jobj.Properties())
                {
                    var member = type.GetProperties().FirstOrDefault(m =>
                        string.Equals(m.Name, prop.Name, System.StringComparison.OrdinalIgnoreCase));
                    if (member != null) CheckRecordOrder(path + "." + prop.Name, prop.Value, member.GetValue(value));
                }
            }
        }

        [Theory(DisplayName = "has no constant the TypeScript module does not have")]
        [MemberData(nameof(ModuleNames))]
        public void NoExtraConstants(string module)
        {
            var expected = (JObject)Fixture()["modules"]![module]!;
            var extra = DataMembers(Modules[module]).Keys.Where(name => !expected.ContainsKey(name)).ToList();
            Assert.Empty(extra);
        }

        // Math.pow is not used in C#: the two decay constants are literals taken from the TS bits.
        [Fact(DisplayName = "writes the two decay constants as the same doubles as TypeScript")]
        public void DecayConstantsHaveTypeScriptBits()
        {
            var bits = (JObject)Fixture()["doubleBits"]!;
            Assert.Equal((string)bits["HeatNoiseDecayMinute"]!, Bits(Balance.HeatNoiseDecayMinute));
            Assert.Equal((string)bits["CarDirtDecayMinute"]!, Bits(Balance.CarDirtDecayMinute));
        }

        private static string Bits(double value) => BitConverter.DoubleToInt64Bits(value).ToString("x16");
    }
}

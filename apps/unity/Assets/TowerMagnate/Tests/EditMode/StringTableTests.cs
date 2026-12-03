using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class StringTableTests
    {
        internal const string TablePath = "Assets/TowerMagnate/Ui/Resources/Strings/es.json";

        static StringTable? table;

        internal static StringTable Table => table ??= StringTable.Parse(File.ReadAllText(TablePath));

        [Test]
        public void EveryErrorCodeHasAText()
        {
            var missing = ErrorCodes.All.Where(code => !Table.Has("error." + code)).ToList();
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void EveryCatalogUnitHasAName()
        {
            var missing = Units.UnitTypes.Where(type => !Table.Has("unit." + type)).ToList();
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void EveryNewsRuleHasAText()
        {
            var missing = NewsRules.NewsIds.Where(id => !Table.Has(id)).ToList();
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void EveryStringKeysConstantExists()
        {
            var keys = ConstantKeys();
            Assert.IsNotEmpty(keys);
            var missing = keys.Where(key => !Table.Has(key)).ToList();
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void PlaceholdersMatchTheDeclaredParameters()
        {
            Assert.IsNotEmpty(StringKeys.Params);
            var wrong = new List<string>();
            foreach (var entry in StringKeys.Params)
            {
                if (!Table.Has(entry.Key))
                {
                    wrong.Add(entry.Key + ": no such key");
                    continue;
                }
                var found = new HashSet<string>(StringTable.Placeholders(Table.Get(entry.Key)));
                if (!found.SetEquals(entry.Value))
                {
                    wrong.Add(entry.Key + ": text has {" + string.Join(",", found) + "}, code passes {" + string.Join(",", entry.Value) + "}");
                }
            }
            CollectionAssert.IsEmpty(wrong);
        }

        [Test]
        public void DroppedBrowserKeysAreGone()
        {
            Assert.IsFalse(Table.Has("ui.viewportTooSmall"));
            Assert.IsFalse(Table.Has("game.outdated"));
            Assert.IsFalse(Table.Has("game.reload"));
            CollectionAssert.IsEmpty(Table.Keys.Where(key => key.StartsWith("ui.stage.", StringComparison.Ordinal)).ToList());
        }

        [Test]
        public void NewDesktopKeysHaveTheSpecTexts()
        {
            Assert.AreEqual("Agrandá la ventana para jugar.", Table.Get("ui.windowTooSmall"));
            Assert.AreEqual("Código: {code}", Table.Get("start.code"));
            Assert.AreEqual("Torre nueva", Table.Get("dialog.newTowerFailed.title"));
            Assert.AreEqual("No se pudo empezar una torre nueva. Seguís con la que tenías.", Table.Get("dialog.newTowerFailed.body"));
            Assert.AreEqual("Sin conexión", Table.Get("status.offline"));
            Assert.AreEqual("Tamaño de la interfaz", Table.Get("settings.uiSize"));
        }

        [Test]
        public void KeysAreSortedInTheFile()
        {
            var keys = Table.Keys.ToList();
            var sorted = keys.OrderBy(key => key, StringComparer.Ordinal).ToList();
            CollectionAssert.AreEqual(sorted, keys);
        }

        [Test]
        public void FormatFillsNamedPlaceholders()
        {
            var strings = StringTable.Parse("{\"a\": \"{name} tiene {count} pisos y {count} ascensores, {missing}\"}");
            Assert.AreEqual("Ana tiene 12 pisos y 12 ascensores, {missing}", strings.Format("a", ("name", "Ana"), ("count", "12")));
            Assert.AreEqual("Código: 409", Table.Format("start.code", ("code", "409")));
        }

        [Test]
        public void PlaceholdersListsEachNameOnce()
        {
            CollectionAssert.AreEqual(new[] { "a", "b" }, StringTable.Placeholders("{a} y {b} y {a}, {} {no-name}"));
            CollectionAssert.IsEmpty(StringTable.Placeholders("sin nada"));
        }

        [Test]
        public void GetNamesTheMissingKey()
        {
            var error = Assert.Throws<KeyNotFoundException>(() => Table.Get("no.such.key"));
            StringAssert.Contains("no.such.key", error.Message);
        }

        [Test]
        public void UnknownErrorCodeGivesTheUnknownText()
        {
            var unknown = Table.Get(StringKeys.ErrorUnknown);
            Assert.AreEqual("No se pudo hacer.", unknown);
            Assert.AreEqual(unknown, Table.Error("NOT_A_CODE"));
            Assert.AreEqual(unknown, Table.Error(null));
            Assert.AreEqual(Table.Get("error." + ErrorCodes.All[0]), Table.Error(ErrorCodes.All[0]));
        }

        [Test]
        public void UpperUsesSpanishCulture()
        {
            var strings = StringTable.Parse("{\"pop\": \"Población\", \"weekday\": \"Miércoles\"}");
            Assert.AreEqual("POBLACIÓN", strings.Upper("pop"));
            Assert.AreEqual("MIÉRCOLES", strings.Upper("weekday"));
        }

        [Test]
        public void UpperIsCached()
        {
            var first = Table.Upper("calendar.weekday.2");
            var second = Table.Upper("calendar.weekday.2");
            Assert.AreSame(first, second);
        }

        static List<string> ConstantKeys()
        {
            return typeof(StringKeys)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue())
                .ToList();
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>settings.json: ClientSettings and SettingsStore.</summary>
    public sealed class ClientSettingsTests
    {
        string directory = "";

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "tm-settings-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        static void AssertDefaults(ClientSettings settings)
        {
            Assert.IsTrue(settings.VSync);
            Assert.AreEqual(1.0f, settings.UiSize);
            Assert.IsTrue(settings.AnimateNews);
            Assert.AreEqual(1, settings.Speed);
            Assert.IsTrue(settings.AutoPauseBomb);
            Assert.IsTrue(settings.AutoPauseFire);
            Assert.IsTrue(settings.AutoPauseVip);
            Assert.IsFalse(settings.InfiniteMoney);
        }

        [Test]
        public void MissingFileGivesDefaults()
        {
            AssertDefaults(new SettingsStore(directory).Load());
            AssertDefaults(new ClientSettings());
        }

        [Test]
        public void UnknownFieldsAreIgnored()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, SettingsStore.FileName), "{\"speed\": 4, \"volume\": 70, \"theme\": {\"dark\": true}}");
            var settings = new SettingsStore(directory).Load();
            Assert.AreEqual(4, settings.Speed);
            settings.Speed = 1;
            AssertDefaults(settings);
        }

        [Test]
        public void BadValuesFallBackToDefaults()
        {
            var settings = ClientSettings.FromJson(
                "{\"displayMode\": \"huge\", \"width\": 640, \"height\": \"x\", \"vSync\": 3, \"uiSize\": 2.5, \"animateNews\": null,"
                + " \"speed\": 7, \"autoPauseBomb\": \"no\", \"autoPauseFire\": 0, \"autoPauseVip\": [], \"infiniteMoney\": \"yes\"}");
            AssertDefaults(settings);
            AssertDefaults(ClientSettings.FromJson("not json"));
            AssertDefaults(ClientSettings.FromJson("[1, 2]"));
            AssertDefaults(ClientSettings.FromJson("{\"speed\": 0}"));
            AssertDefaults(ClientSettings.FromJson("{\"width\": 1920}"));

            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, SettingsStore.FileName), "{\"speed\": ");
            AssertDefaults(new SettingsStore(directory).Load());
        }

        [Test]
        public void OldDisplayFieldsAreIgnored()
        {
            // A settings.json from before the game always ran in a window still has these three fields.
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, SettingsStore.FileName),
                "{\"displayMode\": \"fullscreen\", \"width\": 1600, \"height\": 900, \"vSync\": false, \"uiSize\": 1.15, \"speed\": 3}");
            var store = new SettingsStore(directory);
            var settings = store.Load();
            Assert.IsFalse(settings.VSync);
            Assert.AreEqual(1.15f, settings.UiSize);
            Assert.AreEqual(3, settings.Speed);
            store.Save(settings);
            var names = new List<string>();
            foreach (var property in JObject.Parse(File.ReadAllText(Path.Combine(directory, SettingsStore.FileName))).Properties()) names.Add(property.Name);
            CollectionAssert.AreEquivalent(
                new[] { "vSync", "uiSize", "animateNews", "speed", "autoPauseBomb", "autoPauseFire", "autoPauseVip", "infiniteMoney" }, names,
                "a save drops the old display fields");
        }

        [Test]
        public void SaveThenLoadRoundTrips()
        {
            var store = new SettingsStore(directory);
            var saved = new ClientSettings
            {
                VSync = false,
                UiSize = 1.15f,
                AnimateNews = false,
                Speed = 5,
                AutoPauseBomb = false,
                AutoPauseFire = true,
                AutoPauseVip = false,
                InfiniteMoney = true,
            };
            store.Save(saved);
            var loaded = store.Load();
            Assert.IsFalse(loaded.VSync);
            Assert.AreEqual(1.15f, loaded.UiSize);
            Assert.IsFalse(loaded.AnimateNews);
            Assert.AreEqual(5, loaded.Speed);
            Assert.IsFalse(loaded.AutoPauseBomb);
            Assert.IsTrue(loaded.AutoPauseFire);
            Assert.IsFalse(loaded.AutoPauseVip);
            Assert.IsTrue(loaded.InfiniteMoney);
            Assert.IsFalse(File.Exists(Path.Combine(directory, SettingsStore.FileName + ".tmp")), "no temporary file is left");

            loaded.Speed = 2;
            store.Save(loaded);
            Assert.AreEqual(2, store.Load().Speed, "a second save replaces the file");
        }

        [Test]
        public void FailedWriteKeepsThePreviousFile()
        {
            var store = new SettingsStore(directory);
            store.Save(new ClientSettings { Speed = 3 });
            store.AfterTempFileWritten = () => throw new IOException("crash after the temporary file");
            Assert.Throws<IOException>(() => store.Save(new ClientSettings { Speed = 5 }));
            store.AfterTempFileWritten = null;
            Assert.AreEqual(3, store.Load().Speed);
        }

        [Test]
        public void TestShotAndPerfRunsLeaveTheFileAlone()
        {
            Assert.IsTrue(SettingsStore.UsedBy(new[] { "TowerMagnate.exe" }));
            Assert.IsTrue(SettingsStore.UsedBy(new[] { "TowerMagnate.exe", "-tmTower", "full-15k" }));
            Assert.IsFalse(SettingsStore.UsedBy(new[] { "Unity.exe", "-tmShots", "plan.json" }));
            Assert.IsFalse(SettingsStore.UsedBy(new[] { "Unity.exe", "-tmPerf", "20" }));
            Assert.IsFalse(SettingsStore.UsedBy(new[] { "Unity.exe", "-batchmode", "-runTests" }));
            Assert.IsTrue(SettingsStore.SpeedGiven(new[] { "TowerMagnate.exe", "-tmSpeed", "0" }));
            Assert.IsFalse(SettingsStore.SpeedGiven(new[] { "TowerMagnate.exe", "-tmTower", "x" }));
        }
    }
}

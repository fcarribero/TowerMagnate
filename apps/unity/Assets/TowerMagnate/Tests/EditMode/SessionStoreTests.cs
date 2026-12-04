using System;
using System.IO;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class SessionStoreTests
    {
        string dir = "";

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "tm-session-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static string? NoEnv(string name) => null;

        [Test]
        public void SaveThenLoadRoundTrips()
        {
            var store = new SessionStore(dir, NoEnv);
            store.Save(new Session("abc", 7, "ana"));
            var loaded = new SessionStore(dir, NoEnv).Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual("abc", loaded!.Token);
            Assert.AreEqual(7L, loaded.UserId);
            Assert.AreEqual("ana", loaded.Username);
            Assert.IsFalse(File.Exists(Path.Combine(dir, "session.json.tmp")));
        }

        [Test]
        public void SaveOverAnExistingFileReplacesIt()
        {
            var store = new SessionStore(dir, NoEnv);
            store.Save(new Session("one", 1, "a"));
            store.Save(new Session("two", 2, "b"));
            Assert.AreEqual("two", store.Load()!.Token);
        }

        [Test]
        public void LoadWithNoFileIsNull()
        {
            Assert.IsNull(new SessionStore(dir, NoEnv).Load());
        }

        [Test]
        public void LoadOfACorruptFileIsNull()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "session.json"), "{ broken");
            Assert.IsNull(new SessionStore(dir, NoEnv).Load());
        }

        [Test]
        public void ClearRemovesTheFile()
        {
            var store = new SessionStore(dir, NoEnv);
            store.Save(new Session("abc", 7, "ana"));
            store.Clear();
            Assert.IsFalse(File.Exists(Path.Combine(dir, "session.json")));
            Assert.IsNull(store.Load());
            store.Clear();
        }

        [Test]
        public void EnvironmentTokenWinsOverTheFile()
        {
            new SessionStore(dir, NoEnv).Save(new Session("file", 7, "ana"));
            var loaded = new SessionStore(dir, n => n == "TM_SESSION_TOKEN" ? "env" : null).Load();
            Assert.AreEqual("env", loaded!.Token);
            Assert.AreEqual(0L, loaded.UserId);
            Assert.IsNull(loaded.Username);
        }

        [Test]
        public void SessionWithNoUsernameRoundTrips()
        {
            var store = new SessionStore(dir, NoEnv);
            store.Save(new Session("abc", 0, null));
            Assert.IsNull(store.Load()!.Username);
        }

        [TestCase("{ \"token\": \"t\", \"userId\": \"abc\" }")]
        [TestCase("{ \"token\": \"t\", \"userId\": {} }")]
        [TestCase("{ \"token\": {}, \"userId\": 1 }")]
        [TestCase("{ \"token\": \"t\", \"username\": [] }")]
        [TestCase("[1]")]
        [TestCase("")]
        public void WronglyTypedFileFallsThroughToNull(string content)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "session.json"), content);
            Assert.IsNull(new SessionStore(dir, NoEnv).Load());
        }

        [Test]
        public void SaveThatCannotWriteReturnsFalseAndClearDoesNotThrow()
        {
            Directory.CreateDirectory(dir);
            var blocker = Path.Combine(dir, "blocker");
            File.WriteAllText(blocker, "x");
            var store = new SessionStore(Path.Combine(blocker, "sub"), NoEnv);
            Assert.IsFalse(store.Save(new Session("abc", 1, "a")));
            Assert.IsTrue(store.Clear());
        }

        [Test]
        public void DeveloperFlagRoundTrips()
        {
            var store = new SessionStore(dir, NoEnv);
            Assert.IsTrue(store.Save(new Session("abc", 7, "ana", true)));
            Assert.IsTrue(new SessionStore(dir, NoEnv).Load()!.Developer);
            Assert.IsTrue(store.Save(new Session("abc", 7, "ana", false)));
            Assert.IsFalse(new SessionStore(dir, NoEnv).Load()!.Developer);
            StringAssert.Contains("\"developer\":false", File.ReadAllText(Path.Combine(dir, "session.json")));
        }

        [Test]
        public void OldFileWithoutDeveloperReadsFalse()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "session.json"), "{\"token\":\"abc\",\"userId\":7,\"username\":\"ana\"}");
            var loaded = new SessionStore(dir, NoEnv).Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual("abc", loaded!.Token);
            Assert.IsFalse(loaded.Developer);
        }

        [Test]
        public void WronglyTypedDeveloperFallsThroughToNull()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "session.json"), "{\"token\":\"abc\",\"userId\":7,\"developer\":{}}");
            Assert.IsNull(new SessionStore(dir, NoEnv).Load());
        }

        [Test]
        public void SaveAndClearReturnTrueOnSuccess()
        {
            var store = new SessionStore(dir, NoEnv);
            Assert.IsTrue(store.Save(new Session("abc", 1, "a")));
            Assert.IsTrue(store.Clear());
        }
    }
}

using System;
using System.IO;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ServerAddressTests
    {
        string dir = "";

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "tm-addr-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(dir, true);

        static string? NoEnv(string name) => null;

        [Test]
        public void EnvironmentComesFirst()
        {
            File.WriteAllText(Path.Combine(dir, "server.json"), "{ \"url\": \"http://file.example:1\" }");
            var uri = ServerAddress.Resolve(n => n == "TM_SERVER_URL" ? "http://env.example:2" : null, dir, true);
            Assert.AreEqual(new Uri("http://env.example:2"), uri);
        }

        [Test]
        public void FileComesSecond()
        {
            File.WriteAllText(Path.Combine(dir, "server.json"), "{ \"url\": \"http://file.example:1\" }");
            Assert.AreEqual(new Uri("http://file.example:1"), ServerAddress.Resolve(NoEnv, dir, true));
        }

        [Test]
        public void DevelopmentBuildFallsBackToLocalhost4101()
        {
            Assert.AreEqual(new Uri("http://localhost:4101"), ServerAddress.Resolve(NoEnv, dir, true));
        }

        [Test]
        public void ReleaseBuildWithNothingConfiguredIsNull()
        {
            Assert.IsNull(ServerAddress.Resolve(NoEnv, dir, false));
        }

        [Test]
        public void BrokenFileFallsThrough()
        {
            File.WriteAllText(Path.Combine(dir, "server.json"), "not json");
            Assert.IsNull(ServerAddress.Resolve(NoEnv, dir, false));
        }

        [Test]
        public void EmptyOrRelativeEnvironmentValueIsIgnored()
        {
            Assert.AreEqual(new Uri("http://localhost:4101"), ServerAddress.Resolve(n => "", dir, true));
            Assert.AreEqual(new Uri("http://localhost:4101"), ServerAddress.Resolve(n => "no-scheme", dir, true));
        }

        [TestCase("{ \"url\": {} }")]
        [TestCase("{ \"url\": [] }")]
        [TestCase("{ \"url\": 5 }")]
        [TestCase("[1]")]
        [TestCase("")]
        public void WronglyTypedFileFallsThroughToTheNextSource(string content)
        {
            File.WriteAllText(Path.Combine(dir, "server.json"), content);
            Assert.IsNull(ServerAddress.Resolve(NoEnv, dir, false));
            Assert.AreEqual(new Uri("http://localhost:4101"), ServerAddress.Resolve(NoEnv, dir, true));
        }
    }
}

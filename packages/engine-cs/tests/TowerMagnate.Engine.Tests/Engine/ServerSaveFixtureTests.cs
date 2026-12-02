using System;
using System.IO;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    // Supplementary: the server tests (apps/server/src/towers-v2) upload a save made by EngineApi.ToGzip
    // and check it passes the server's gzip and size checks. This test makes sure the committed file
    // is such a save. Set TM_WRITE_SERVER_FIXTURE=1 to write it again.
    public class ServerSaveFixtureTests
    {
        public const uint Seed = 42;
        private const int MaxSaveBytes = 4 * 1024 * 1024;

        private static string FixturePath()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "pnpm-workspace.yaml")))
            {
                directory = directory.Parent;
            }
            if (directory == null)
                throw new InvalidOperationException("Could not find the repository root above " + AppContext.BaseDirectory);
            return Path.Combine(directory.FullName, "apps", "server", "src", "towers-v2", "fixtures", "engine-cs-new-tower.save.gz");
        }

        [Fact(DisplayName = "the server fixture is the gzip save of a new tower with seed 42")]
        public void ServerFixtureIsANewTowerSave()
        {
            var path = FixturePath();
            if (Environment.GetEnvironmentVariable("TM_WRITE_SERVER_FIXTURE") == "1")
            {
                File.WriteAllBytes(path, EngineApi.ToGzip(EngineApi.NewTower(Seed)));
            }

            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length >= 2 && bytes[0] == 0x1f && bytes[1] == 0x8b, "The fixture does not start with the gzip magic bytes");
            Assert.True(bytes.Length <= MaxSaveBytes, $"The fixture is {bytes.Length} bytes, over the server's 4 MB limit");
            Assert.Equal(EngineApi.HashState(EngineApi.NewTower(Seed)), EngineApi.HashState(EngineApi.FromGzip(bytes)));
        }
    }
}

using System.IO;
using NUnit.Framework;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class EngineLoadsTests
    {
        [Test]
        public void NewTowerHashMatchesTheEngineTests()
        {
            // EngineApi.HashState(EngineApi.NewTower(1)) printed by the engine under .NET.
            Assert.AreEqual("b051a513", EngineApi.HashState(EngineApi.NewTower(1)));
        }

        [Test]
        public void FixturePathsPointAtTheEngineFixtures()
        {
            Assert.IsTrue(Directory.Exists(FixturePaths.Root), FixturePaths.Root);
            Assert.AreEqual(Path.Combine(FixturePaths.Root, "client"), FixturePaths.Client);
        }
    }
}

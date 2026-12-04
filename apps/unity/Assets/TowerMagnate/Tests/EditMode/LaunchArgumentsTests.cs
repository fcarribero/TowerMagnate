using NUnit.Framework;
using TowerMagnate.Client.Dev;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class LaunchArgumentsTests
    {
        [Test]
        public void ParsesEveryArgument()
        {
            var parsed = LaunchArguments.Parse(new[]
            {
                "Unity.exe",
                "-tmTower", "full-15k",
                "-tmSpeed", "5",
                "-tmHour", "7.5",
                "-tmShots", "Shots/plan.json",
                "-tmPerf", "20",
                "-tmPerfOut", "Perf/out.json",
                "-tmQuit",
                "-tmConsole", "speed 0;step 100; hash",
                "-tmOverlayLog",
                "-tmNoOverlay",
            });
            Assert.AreEqual("full-15k", parsed.Tower);
            Assert.AreEqual(5, parsed.Speed);
            Assert.AreEqual(7.5, parsed.Hour);
            Assert.AreEqual("Shots/plan.json", parsed.ShotsPlan);
            Assert.AreEqual(20.0, parsed.PerfSeconds);
            Assert.AreEqual("Perf/out.json", parsed.PerfOut);
            Assert.IsTrue(parsed.Quit);
            Assert.AreEqual("speed 0;step 100; hash", parsed.ConsoleScript);
            CollectionAssert.AreEqual(new[] { "speed 0", "step 100", "hash" }, parsed.ConsoleLines);
            Assert.IsTrue(parsed.OverlayLog);
            Assert.IsTrue(parsed.NoOverlay);
        }

        [Test]
        public void IgnoresUnknownArguments()
        {
            var parsed = LaunchArguments.Parse(new[]
            {
                "Unity.exe", "-batchmode", "-projectPath", "apps/unity", "-logFile", "m1.log",
                "-tmTower", "hundred-floor", "-executeMethod", "TowerMagnate.Client.Editor.BatchPlay.Run",
            });
            Assert.AreEqual("hundred-floor", parsed.Tower);
            Assert.IsNull(parsed.Speed);
            Assert.IsNull(parsed.Hour);
            Assert.IsNull(parsed.ShotsPlan);
            Assert.IsNull(parsed.PerfSeconds);
            Assert.IsNull(parsed.PerfOut);
            Assert.IsFalse(parsed.Quit);
            Assert.IsNull(parsed.ConsoleScript);
            Assert.IsEmpty(parsed.ConsoleLines);
            Assert.IsFalse(parsed.OverlayLog);
            Assert.IsFalse(parsed.NoOverlay);
        }

        [Test]
        public void ReadsNoUiGalleryAndOpen()
        {
            var parsed = LaunchArguments.Parse(new[] { "Unity.exe", "-tmNoUi", "-tmUiGallery", "-tmUiActions", "-tmUiAlloc", "-tmUiOpen", "finance, unit:auto,,shaft:auto:cars" });
            Assert.IsTrue(parsed.NoUi);
            Assert.IsTrue(parsed.UiActions);
            Assert.IsTrue(parsed.UiAlloc);
            Assert.IsTrue(parsed.UiGallery);
            CollectionAssert.AreEqual(new[] { "finance", "unit:auto", "shaft:auto:cars" }, parsed.UiOpen);

            var plain = LaunchArguments.Parse(new[] { "Unity.exe", "-tmTower", "vertical-slice" });
            Assert.IsFalse(plain.NoUi);
            Assert.IsFalse(plain.UiGallery);
            Assert.IsEmpty(plain.UiOpen);
            Assert.IsFalse(plain.UiActions);
            Assert.IsFalse(plain.UiAlloc);
        }

        [Test]
        public void MissingValueIsIgnoredWithAWarning()
        {
            LogAssert.Expect(LogType.Warning, "LaunchArguments: -tmTower needs a value; ignored");
            LogAssert.Expect(LogType.Warning, "LaunchArguments: -tmPerf needs a value; ignored");
            var parsed = LaunchArguments.Parse(new[] { "Unity.exe", "-tmTower", "-tmSpeed", "3", "-tmPerf" });
            Assert.IsNull(parsed.Tower);
            Assert.AreEqual(3, parsed.Speed);
            Assert.IsNull(parsed.PerfSeconds);
        }

        [Test]
        public void BadValueIsIgnoredWithAWarning()
        {
            LogAssert.Expect(LogType.Warning, "LaunchArguments: -tmSpeed must be 0 to 5, got 9; ignored");
            LogAssert.Expect(LogType.Warning, "LaunchArguments: -tmHour must be at least 0 and below 24, got noon; ignored");
            var parsed = LaunchArguments.Parse(new[] { "Unity.exe", "-tmSpeed", "9", "-tmHour", "noon" });
            Assert.IsNull(parsed.Speed);
            Assert.IsNull(parsed.Hour);
        }
    }
}

using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The screenshot harness, run by scripts/unity/shots.ps1 with -testFilter Shots. Explicit, so the
    /// normal PlayMode run leaves it out. TM_SHOTS_ONLY limits it to the shots whose name starts with it.
    /// </summary>
    public sealed class ShotsTests
    {
        const string PlanPath = "Assets/TowerMagnate/Dev/shots.json";

        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            var devHook = previousHook;
            // The shot plan loads its own towers; the first one is a new local tower, not the server start.
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                var source = TowerSource.New(1);
                source.LocalOnly = true;
                loaded.StartSource = source;
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
        }

        [UnityTest, Category("Shots"), Explicit, Timeout(3600000)]
        public IEnumerator RendersTheShotPlan()
        {
            var plan = ShotPlan.Parse(File.ReadAllText(Path.GetFullPath(PlanPath)));
            string? only = Environment.GetEnvironmentVariable("TM_SHOTS_ONLY");
            if (string.IsNullOrEmpty(only)) only = null;

            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            var deadline = Time.realtimeSinceStartup + 30f;
            while (tower.Frame == null || tower.Frame.Phase != HostPhase.Running)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out waiting for the first tower");
                yield return null;
            }
            Debug.Log("shots: screen " + Screen.width + "x" + Screen.height + ", output " + ShotRunner.OutputDirectory);

            var runner = new ShotRunner(tower);
            yield return runner.Run(plan, ShotRunner.OutputDirectory, only);

            Assert.IsNotEmpty(runner.Written, "no shot starts with " + only);
            foreach (var path in runner.Written) Assert.IsTrue(File.Exists(path), path);
            var overlay = tower.GetComponent<DebugOverlay>();
            Assert.IsFalse(overlay != null && overlay.enabled, "the overlay is disabled during a shot run");
        }
    }
}

using System;
using System.Collections;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class DevTowerSaveReloadTests
    {
        /// <summary>The step and the hash in one answer, so both come from the same moment.</summary>
        sealed class StepAndHashQuery : SimQuery<(double Step, string Hash)>
        {
            internal override (double Step, string Hash) Run(TowerState state) => (state.Step, EngineApi.HashState(state));
        }

        Action<TowerBootstrap>? previousHook;
        Action<TowerBootstrap>? previousUiHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            // The scene alone: the UI would cover the bottom of the view and move the camera limits.
            previousUiHook = TowerBootstrap.UiHook;
            TowerBootstrap.UiHook = null;
            var devHook = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("vertical-slice");
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            TowerBootstrap.UiHook = previousUiHook;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator SaveAndReloadOfADevTowerKeepsTheHash()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            var host = tower.Host;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 30, "vertical-slice running");

            host.SetSpeed(5);
            var start = tower.Frame!.Step;
            yield return Until(() => tower.Frame!.Step >= start + 600, 60, "600 steps at speed 5");
            host.SetSpeed(0);
            yield return Until(() => tower.Frame!.Speed == 0, 10, "speed 0");

            (double Step, string Hash)? before = null;
            host.Ask(new StepAndHashQuery(), answer => before = answer);
            yield return Until(() => before != null, 10, "the first hash");

            byte[]? bytes = null;
            host.Dev(DevRequest.SaveToBytes(saved => bytes = saved), error => Assert.Fail("SaveToBytes failed: " + error));
            yield return Until(() => bytes != null, 30, "the save bytes");

            var epoch = tower.Frame!.TowerEpoch;
            var source = TowerSource.FromGzip(bytes!);
            source.LocalOnly = true;
            host.Replace(source);
            yield return Until(() => tower.Frame!.TowerEpoch > epoch && tower.Frame.Phase == HostPhase.Running, 30, "the reloaded tower");
            Assert.AreEqual(0, host.Speed, "Replace keeps speed 0");

            (double Step, string Hash)? after = null;
            host.Ask(new StepAndHashQuery(), answer => after = answer);
            yield return Until(() => after != null, 10, "the second hash");

            Assert.AreEqual(before!.Value.Step, after!.Value.Step, "the same step");
            Assert.AreEqual(before.Value.Hash, after.Value.Hash, "the same hash");
        }

        static IEnumerator Until(Func<bool> condition, double seconds, string what)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out after " + seconds.ToString("0.#") + " s waiting for " + what);
                yield return null;
            }
        }
    }
}

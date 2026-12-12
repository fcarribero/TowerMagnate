using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using TowerMagnate.Engine.Shared;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// A smoke test of main-thread allocation in steady frames. In the editor the counter also sees
    /// the editor, the test runner and the profiler, so it allows 2 KB a frame; the zero-byte budget
    /// is checked in the player by scripts/unity/perf.ps1.
    /// </summary>
    /// <remarks>
    /// GC Allocated In Frame counts every thread, and the simulation thread allocates hundreds of
    /// kilobytes in some steps (the engine). Bytes per thread cannot be read (the counter with
    /// CollectOnlyOnCurrentThread stays at one value and GC.GetAllocatedBytesForCurrentThread is 0
    /// under Unity's Mono), but the GC.Alloc samples of the main thread can be counted. The editor
    /// and the test runner allocate on the main thread too, so the test first counts them alone: a
    /// baseline window of MeasuredFrames with every client component off (ClientComponents). Then,
    /// with the client back on: the quietest frame (the floor) may not have more samples than the
    /// baseline's quietest, so an allocation of the client in every frame fails however small it is;
    /// frames over the floor may not outnumber the baseline's frames over its floor by more than
    /// MaxExtraFrames (the editor's own allocation about every 100 frames lands at random), so an
    /// allocation in every publish fails too; and the floor frames must stay under 2 KB for the whole
    /// process. A client allocation in only one or two of the 300 frames is not caught here; the
    /// player check (perf.ps1, framesAboveBaseline) covers those when they go over Unity's maximum.
    /// </remarks>
    public sealed class AllocationTests
    {
        const int WarmFrames = 120;
        const int UiWarmFrames = 600;
        const float FixedStepSeconds = 5f;
        const int MeasuredFrames = 300;
        const long AllowedBytes = 2048;
        const int MaxExcludedFrames = 10;
        /// <summary>Two slots built about once a real second, two frames each, over the measured frames.</summary>
        const int MaxExcludedFramesWithWindows = 100;
        const int MaxExtraFrames = 2;
        const int SettleFrames = 3;
        const int RewarmFrames = 60;

        Action<TowerBootstrap>? previousHook;
        Action<TowerBootstrap>? previousUiHook;
        TowerBootstrap? bootstrap;
        RenderTexture? texture;
        float previousFixedStep;

        [SetUp]
        public void SetUp()
        {
            // The Input System allocates 17 B in each FixedUpdate. Fixed steps come with time, so the
            // slower frames of the UI case would catch more of them than its baseline does; a long
            // fixed step keeps them out of both windows (nothing in the client runs in FixedUpdate).
            previousFixedStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = FixedStepSeconds;
            previousHook = TowerBootstrap.StartupHook;
            previousUiHook = TowerBootstrap.UiHook;
        }

        /// <summary>Loads the tower at speed 3 (x20) on the next scene load.</summary>
        void StartWith(string tower)
        {
            var devHook = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load(tower);
                loaded.InitialSpeed = 3;
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.fixedDeltaTime = previousFixedStep;
            TowerBootstrap.StartupHook = previousHook;
            TowerBootstrap.UiHook = previousUiHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.TargetTexture = null;
            if (texture != null)
            {
                texture.Release();
                Object.Destroy(texture);
                texture = null;
            }
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator MainThreadAllocationStaysUnderTwoKilobytesIn300SteadyFrames()
        {
            // The scene alone: the UI would cover the bottom of the view and move the camera limits.
            TowerBootstrap.UiHook = null;
            StartWith("full-15k");
            yield return Measure("full-15k", false);
        }

        /// <summary>
        /// The same check with the UI attached in its default state (HUD on, Lupa, no window open)
        /// and a notice on the news line, which stays there while the frames are measured.
        /// ClientComponents also turns the UIDocument off, so the panel's own work counts against the UI.
        /// </summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator HudAllocatesNothingInSteadyFrames()
        {
            StartWith("every-unit");
            yield return Measure("every-unit", true, prepare: ui =>
            {
                var frame = ui.Bootstrap.Frame!;
                ui.OnEngineEvent(new NewsEvent { Key = "news.officeLeft", Step = frame.Step }, frame.TowerEpoch);
                Assert.IsNotNull(ui.News.Current(Time.realtimeSinceStartupAsDouble * 1000.0), "the news line shows a notice");
            });
        }

        /// <summary>
        /// The HUD case with a unit window open on the restaurant (rows, tiles and the chart) and the
        /// fixed panel on an office. The host builds each watched slot again about once a real second,
        /// and the window builds its rows again then (one refresh may allocate); the frames in which
        /// a slot moved, and the one after for the panel's layout, are left out. Every other frame
        /// must allocate no more than the HUD alone.
        /// </summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator UnitWindowAllocatesOnlyWhenItsSlotMoves()
        {
            StartWith("every-unit");
            yield return Measure("every-unit", true, ui =>
            {
                ui.Windows.Open(WindowKind.Unit, "u17");
                ui.FixedPanel.Open("u1");
                // A person window and Personas seguidas too: their portraits bake once, then a steady frame allocates nothing.
                var frame = ui.Bootstrap.Frame!;
                Assert.Greater(frame.PeopleCount, 0, "every-unit has people");
                ui.Windows.Open(WindowKind.Person, "p" + frame.People[0].id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                ui.Windows.Open(WindowKind.Followed);
            });
        }

        IEnumerator Measure(string towerName, bool withUi, Action<UiRoot>? open = null, Action<UiRoot>? prepare = null)
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 120, towerName + " to load");
            Assert.AreEqual(withUi, UiRoot.Current != null, withUi ? "the UI attached" : "no UI");
            if (withUi)
            {
                // The batch screen (640 x 480) is under the UI's minimum and would show only the
                // too-small message; the panel draws a 1920 x 1080 frame instead, and a pointer over the
                // tower view makes the pointer gate pick and the ruler follow it every frame. The pointer
                // is set on the gate, so the test needs no InputTestFixture and no test mouse.
                var ui = UiRoot.Current!;
                texture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                ui.TargetTexture = texture;
                tower.TowerCamera.RenderSize = new Vector2Int(1920, 1080);
                ui.Pointer.ScreenOverride = new Vector2(960f, 600f);
                yield return null;
                yield return null;
                Assert.IsFalse(ui.TooSmall, "the HUD shows");
                Assert.IsFalse(ui.Pointer.OverUi, "the pointer is over the tower view");
                Assert.IsNotNull(ui.Ruler.HoveredLevel, "the ruler follows the pointer");
                prepare?.Invoke(ui);
                if (open != null)
                {
                    open(ui);
                    yield return Until(() => ui.Driver.Settled, 30, "the unit windows to be built");
                }
            }

            var overlay = tower.GetComponent<DebugOverlay>();
            if (overlay != null) overlay.Visible = false;
            var console = tower.GetComponent<DevConsole>();
            if (console != null && console.HasFocus) console.Toggle();
            // UI Toolkit's renderer grows its mesh pools over its first few hundred frames.
            var warm = withUi ? UiWarmFrames : WarmFrames;
            for (var frame = 0; frame < warm; frame++) yield return null;

            using var mainThread = MainThreadAllocations();
            yield return null;
            Assert.IsTrue(mainThread.Valid, "the GC.Alloc marker is available");

            // The baseline: the editor and the test runner alone. The count read in a frame is the frame before's.
            var client = new ClientComponents();
            client.Disable();
            var components = client.Count;
            Assert.Greater(components, 0, "client components to turn off");
            if (withUi) Assert.IsFalse(UiRoot.Current!.Document.enabled, "the UIDocument is off in the baseline");
            for (var frame = 0; frame < SettleFrames; frame++) yield return null;
            var baseline = new long[MeasuredFrames];
            for (var index = 0; index < MeasuredFrames; index++)
            {
                yield return null;
                baseline[index] = mainThread.Count > 0 ? mainThread.GetSample(0).Count : 0;
            }
            client.Enable();
            // The UIDocument comes back with a new tree that UiRoot fills again, so the renderer warms up again too.
            var rewarm = withUi ? UiWarmFrames : RewarmFrames;
            for (var frame = 0; frame < rewarm; frame++) yield return null;
            if (withUi)
            {
                var ui = UiRoot.Current!;
                Assert.IsTrue(ui.Document.enabled, "the UIDocument is back on");
                Assert.IsNotNull(ui.TopBar.Root.panel, "the top bar is still in the panel");
                Assert.IsNotNull(ui.Ruler.Root.panel, "the ruler is still in the panel");
            }
            var baselineFloor = long.MaxValue;
            foreach (var value in baseline) baselineFloor = Math.Min(baselineFloor, value);
            var baselineOver = 0;
            foreach (var value in baseline)
            {
                if (value > baselineFloor) baselineOver++;
            }

            var chunks = tower.ChunkRenderer;
            var people = tower.People;
            var bytes = new long[MeasuredFrames];
            var mainAllocations = new long[MeasuredFrames];
            var excluded = new bool[MeasuredFrames];
            // Engine event frames (news, money events) are the spec's exception: the UI builds notice
            // text in them. They are left out of the floor and of the frames over it, and counted apart.
            var eventFrame = new bool[MeasuredFrames];
            var events = 0;
            Action<EngineEvent, int> onEvent = (_, _) => events++;
            tower.Host.EventRaised += onEvent;
            using var allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            Assert.IsTrue(allocated.Valid, "the GC Allocated In Frame counter is available");
            // NUnit asserts allocate; the frame they ran in is not measured.
            yield return null;

            // The loop runs after Update in frame N; the counters' last values are frame N - 1, so each
            // frame's flags are read in it and its counts in the next one. Nothing here allocates.
            var firstSequence = tower.Frame!.Sequence;
            var inspections = tower.Frame!.Ui.Inspections.Version;
            var movedBefore = false;
            var eventsSeen = events;
            for (var index = 0; index < MeasuredFrames; index++)
            {
                // Events are raised in TowerBootstrap.Update, before this loop runs in the frame.
                eventFrame[index] = events != eventsSeen;
                eventsSeen = events;
                // A slot built again this frame or the one before: the window's one allocating refresh.
                var current = tower.Frame!.Ui.Inspections.Version;
                var moved = open != null && current != inspections;
                inspections = current;
                excluded[index] = chunks.UploadedThisFrame || people.LooksAppendedThisFrame || moved || movedBefore;
                movedBefore = moved;
                yield return null;
                bytes[index] = allocated.LastValue;
                mainAllocations[index] = mainThread.Count > 0 ? mainThread.GetSample(0).Count : 0;
            }
            var taken = tower.Frame!.Sequence - firstSequence;
            tower.Host.EventRaised -= onEvent;
            var eventFrames = 0;
            foreach (var flagged in eventFrame)
            {
                if (flagged) eventFrames++;
            }

            var floor = long.MaxValue;
            var floorBytes = long.MaxValue;
            var excludedCount = 0;
            for (var index = 0; index < MeasuredFrames; index++)
            {
                if (excluded[index]) excludedCount++;
                if (excluded[index] || eventFrame[index]) continue;
                if (mainAllocations[index] < floor)
                {
                    floor = mainAllocations[index];
                    floorBytes = bytes[index];
                }
                else if (mainAllocations[index] == floor)
                {
                    floorBytes = Math.Min(floorBytes, bytes[index]);
                }
            }

            var over = new StringBuilder();
            var overCount = 0;
            for (var index = 0; index < MeasuredFrames; index++)
            {
                if (excluded[index] || eventFrame[index] || mainAllocations[index] <= floor) continue;
                overCount++;
                over.Append(index.ToString(CultureInfo.InvariantCulture)).Append(": main thread ").Append(mainAllocations[index].ToString(CultureInfo.InvariantCulture))
                    .Append(", ").Append(bytes[index].ToString(CultureInfo.InvariantCulture)).Append(" B; ");
            }
            Debug.Log("AllocationTests " + towerName + (withUi ? " with the UI" : "") + ": " + components + " client components; baseline floor " + baselineFloor + " allocations, " + baselineOver +
                      " frames over it; " + taken + " frames taken; " + eventFrames + " event frames left out; floor " + floor + " allocations (" + floorBytes + " B in all), " + overCount +
                      " frames over it: " + (over.Length == 0 ? "none" : over.ToString()));
            Assert.Greater(taken, 0, "frames were taken while measuring");
            Assert.Less(excludedCount, open != null ? MaxExcludedFramesWithWindows : MaxExcludedFrames, "frames with a chunk upload, a look append or a slot built again");
            Assert.LessOrEqual(floor, baselineFloor, "main-thread allocations in the quietest frame, against the baseline's (the client allocates in every frame)");
            Assert.Less(floorBytes, AllowedBytes, "the quietest frames (editor and test runner only)");
            Assert.LessOrEqual(overCount, baselineOver + MaxExtraFrames, "frames in which the main thread allocated more than its floor (baseline " + baselineOver + "): " + over);
        }

        /// <summary>GC.Alloc samples on this (the main) thread, summed per frame.</summary>
        static ProfilerRecorder MainThreadAllocations()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var handle in handles)
            {
                if (ProfilerRecorderHandle.GetDescription(handle).Name == "GC.Alloc")
                {
                    return new ProfilerRecorder(handle, 1,
                        ProfilerRecorderOptions.CollectOnlyOnCurrentThread | ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.StartImmediately |
                        ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
                }
            }
            return default;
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

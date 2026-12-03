using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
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
    /// under Unity's Mono), but the GC.Alloc samples of the main thread can be counted. So a frame
    /// passes when the whole process allocated under 2 KB in it, or when the main thread allocated
    /// no more often than in the quietest frame measured, and the quietest frames themselves must
    /// stay under 2 KB for the whole process: that floor is the editor and the test runner.
    /// The editor also allocates once or twice on the main thread about every 100 frames, in frames
    /// with no new host frame, no event and no collection, so up to MaxEditorFrames frames may go
    /// over the floor. An allocation of the client in every frame or every publish still fails.
    /// </remarks>
    public sealed class AllocationTests
    {
        const int WarmFrames = 120;
        const int MeasuredFrames = 300;
        const long AllowedBytes = 2048;
        const int MaxExcludedFrames = 10;
        const int MaxEditorFrames = 3;

        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            var devHook = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("full-15k");
                loaded.InitialSpeed = 5;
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

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator MainThreadAllocationStaysUnderTwoKilobytesIn300SteadyFrames()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 120, "full-15k to load");

            var overlay = tower.GetComponent<DebugOverlay>();
            if (overlay != null) overlay.Visible = false;
            var console = tower.GetComponent<DevConsole>();
            if (console != null && console.HasFocus) console.Toggle();
            for (var frame = 0; frame < WarmFrames; frame++) yield return null;

            var chunks = tower.ChunkRenderer;
            var people = tower.People;
            var bytes = new long[MeasuredFrames];
            var mainAllocations = new long[MeasuredFrames];
            var excluded = new bool[MeasuredFrames];
            using var allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            using var mainThread = MainThreadAllocations();
            yield return null;
            Assert.IsTrue(allocated.Valid, "the GC Allocated In Frame counter is available");
            Assert.IsTrue(mainThread.Valid, "the GC.Alloc marker is available");

            // The loop runs after Update in frame N; the counters' last values are frame N - 1, so each
            // frame's flags are read in it and its counts in the next one. Nothing here allocates.
            var firstSequence = tower.Frame!.Sequence;
            for (var index = 0; index < MeasuredFrames; index++)
            {
                excluded[index] = chunks.UploadedThisFrame || people.LooksAppendedThisFrame;
                yield return null;
                bytes[index] = allocated.LastValue;
                mainAllocations[index] = mainThread.Count > 0 ? mainThread.GetSample(0).Count : 0;
            }
            var taken = tower.Frame!.Sequence - firstSequence;

            var floor = long.MaxValue;
            var floorBytes = long.MaxValue;
            var excludedCount = 0;
            for (var index = 0; index < MeasuredFrames; index++)
            {
                if (excluded[index])
                {
                    excludedCount++;
                    continue;
                }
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
            var allocating = new StringBuilder();
            for (var index = 0; index < MeasuredFrames; index++)
            {
                if (excluded[index] || bytes[index] < AllowedBytes) continue;
                allocating.Append(index.ToString(CultureInfo.InvariantCulture)).Append(": ").Append(bytes[index].ToString(CultureInfo.InvariantCulture))
                    .Append(" B, main thread ").Append(mainAllocations[index].ToString(CultureInfo.InvariantCulture)).Append("; ");
                if (mainAllocations[index] <= floor) continue;
                overCount++;
                over.Append(index.ToString(CultureInfo.InvariantCulture)).Append(' ');
            }
            Debug.Log("AllocationTests: " + taken + " frames taken; main-thread floor " + floor + " allocations (" + floorBytes +
                      " B in all); frames of 2 KB or more: " + (allocating.Length == 0 ? "none" : allocating.ToString()));
            Assert.Greater(taken, 0, "frames were taken while measuring");
            Assert.Less(excludedCount, MaxExcludedFrames, "frames with a chunk upload or a look append");
            Assert.Less(floorBytes, AllowedBytes, "the quietest frames (editor and test runner only)");
            Assert.LessOrEqual(overCount, MaxEditorFrames, "frames of 2 KB or more in which the main thread allocated more than its floor: " + over + "(" + allocating + ")");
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

using System;
using System.Globalization;
using System.IO;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The measured run of -tmPerf &lt;seconds&gt;. Once the tower runs and the startup console lines
    /// (-tmHour, -tmConsole) are done, it skips SkipSeconds, then records every frame for the given
    /// seconds into arrays made up front, so recording allocates nothing. At the end it writes a
    /// PerfReport to -tmPerfOut and quits. SaveProbe times one save SaveAtSeconds into the recording.
    /// </summary>
    /// <remarks>
    /// The profiler counters read in LateUpdate of frame N hold frame N - 1; FrameTimingManager's
    /// timings come a few frames later still, and the delay is found at the end by matching its
    /// frame times to Time.unscaledDeltaTime. A frame is a rebuild frame when
    /// ChunkRenderer.UploadedThisFrame was set in it: its main-thread time goes to
    /// rebuildFrameMainMs, and the steady statistics leave it out. The frame SaveProbe sends its
    /// request in allocates on purpose and is left out of the allocation statistics. Before the
    /// skip, GpuWindowSeconds run with VSync off at the -tmHour hour for gpuMs (see GpuWindowSeconds).
    /// </remarks>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class PerfRecorder : MonoBehaviour
    {
        public const float SkipSeconds = 10f;
        public const float SaveAtSeconds = 60f;
        /// <summary>Frames of room per recorded second; a run that fills them ends early.</summary>
        const int FramesPerSecondRoom = 400;
        const int MaxTimingDelay = 8;
        const float ProbeWaitSeconds = 30f;
        /// <summary>
        /// With VSync on, gpuFrameTime runs to the next VSync, so it reads about 16.7 ms however
        /// little the GPU does. gpuMs is measured before the skip instead, at the -tmHour hour, over
        /// this window with VSync off, leaving out the first GpuSettleSeconds after the switch.
        /// </summary>
        public const float GpuWindowSeconds = 5f;
        const float GpuSettleSeconds = 0.5f;

        /// <summary>realtimeSinceStartup when the scene started loading, set by DevAttach before the scene loads.</summary>
        public static double SceneStartSeconds;

        TowerBootstrap bootstrap = null!;
        ConsoleRunner? runner;
        SaveProbe probe = null!;
        string outPath = "";
        string tower = "";
        double seconds;

        ProfilerRecorder allocated;
        ProfilerRecorder mainAllocs;
        ProfilerRecorder drawCalls;
        ProfilerRecorder gcCollect;
        readonly FrameTiming[] timing = new FrameTiming[1];

        // One entry per LateUpdate while recording (raw index k is the frame it ran in).
        float[] frameMs = null!;
        bool[] uploaded = null!;
        bool[] excludedFromAllocations = null!;
        long[] allocatedRaw = null!;
        long[] mainAllocsRaw = null!;
        long[] drawCallsRaw = null!;
        int[] rendererDrawsRaw = null!;
        long[] gcCollectRaw = null!;
        int[] gcCountRaw = null!;
        float[] cpuFrameRaw = null!;
        float[] mainRaw = null!;
        float[] gpuWindow = null!;
        int gpuFrames;
        float gpuWindowLeft = -1;
        int vSyncCount;
        double firstStep;
        int frames;
        // One entry per taken render frame.
        float[] stepMs = null!;
        float[] publishMs = null!;
        double lagMax;
        int publishes;
        long lastSequence = -1;

        double loadSeconds = -1;
        float skipLeft = SkipSeconds;
        double recorded;
        int startCollections;
        bool recording;
        bool finished;
        bool probeTried;
        int gpuPeople;
        bool gpuWindowStarted;
        float probeWait;

        /// <summary>Sets the run up. Call once, right after AddComponent.</summary>
        public void Configure(double runSeconds, string reportPath, string towerName)
        {
            seconds = runSeconds;
            outPath = reportPath;
            tower = towerName;
            var room = (int)Math.Ceiling(runSeconds * FramesPerSecondRoom) + 1000;
            frameMs = new float[room];
            uploaded = new bool[room];
            excludedFromAllocations = new bool[room];
            allocatedRaw = new long[room];
            mainAllocsRaw = new long[room];
            drawCallsRaw = new long[room];
            rendererDrawsRaw = new int[room];
            gcCollectRaw = new long[room];
            gcCountRaw = new int[room];
            cpuFrameRaw = new float[room];
            mainRaw = new float[room];
            gpuWindow = new float[(int)(GpuWindowSeconds * FramesPerSecondRoom * 4)];
            stepMs = new float[room];
            publishMs = new float[room];
        }

        void Awake()
        {
            bootstrap = GetComponent<TowerBootstrap>();
            probe = gameObject.AddComponent<SaveProbe>();
        }

        void Start() => runner = GetComponent<ConsoleRunner>();

        void OnEnable()
        {
            allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            gcCollect = StartMarker("GC.Collect", ProfilerRecorderOptions.Default);
            // The counter above sees every thread; GC.Alloc samples of this thread are the main thread's own allocations.
            mainAllocs = StartMarker("GC.Alloc", ProfilerRecorderOptions.CollectOnlyOnCurrentThread | ProfilerRecorderOptions.SumAllSamplesInFrame);
        }

        void OnDisable()
        {
            allocated.Dispose();
            drawCalls.Dispose();
            gcCollect.Dispose();
            mainAllocs.Dispose();
        }

        static ProfilerRecorder StartMarker(string name, ProfilerRecorderOptions options)
        {
            var handles = new System.Collections.Generic.List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var handle in handles)
            {
                if (ProfilerRecorderHandle.GetDescription(handle).Name == name) return new ProfilerRecorder(handle, 1, options | ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
            }
            Debug.LogWarning("PerfRecorder: no profiler marker " + name);
            return default;
        }

        void LateUpdate()
        {
            if (finished) return;
            var frame = bootstrap.Frame;
            var running = frame != null && frame.Phase == HostPhase.Running;
            if (loadSeconds < 0 && running) loadSeconds = Time.realtimeSinceStartupAsDouble - SceneStartSeconds;
            FrameTimingManager.CaptureFrameTimings();
            if (!recording)
            {
                // Once the tower runs and the startup lines (the run to -tmHour) are done: the GPU
                // window at that hour, then the skip.
                if (!running || (runner != null && runner.Busy)) return;
                if (!gpuWindowStarted)
                {
                    vSyncCount = QualitySettings.vSyncCount;
                    QualitySettings.vSyncCount = 0;
                    gpuWindowLeft = GpuWindowSeconds;
                    gpuWindowStarted = true;
                    gpuPeople = frame!.PeopleCount;
                }
                if (gpuWindowLeft > 0)
                {
                    MeasureGpu();
                    return;
                }
                skipLeft -= Time.unscaledDeltaTime;
                if (skipLeft > 0) return;
                recording = true;
                startCollections = GC.CollectionCount(0);
                lastSequence = frame!.Sequence;
                firstStep = frame.Step;
                return;
            }
            if (frame == null) return;
            if (frames < frameMs.Length) Record(frame);
            recorded += Time.unscaledDeltaTime;
            if (recorded >= SaveAtSeconds && !probeTried)
            {
                probeTried = true;
                if (probe.Begin() && frames > 0) excludedFromAllocations[frames - 1] = true;
            }
            if (recorded < seconds && frames < frameMs.Length) return;
            if (probe.Running && probeWait < ProbeWaitSeconds)
            {
                probeWait += Time.unscaledDeltaTime;
                return;
            }
            Finish(frame);
        }

        void MeasureGpu()
        {
            gpuWindowLeft -= Time.unscaledDeltaTime;
            if (gpuWindowLeft < GpuWindowSeconds - GpuSettleSeconds && gpuFrames < gpuWindow.Length && FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                gpuWindow[gpuFrames++] = (float)timing[0].gpuFrameTime;
            }
            if (gpuWindowLeft <= 0) QualitySettings.vSyncCount = vSyncCount;
        }

        void Record(RenderFrame frame)
        {
            var k = frames++;
            frameMs[k] = Time.unscaledDeltaTime * 1000f;
            uploaded[k] = bootstrap.ChunkRenderer.UploadedThisFrame;
            allocatedRaw[k] = allocated.Valid ? allocated.LastValue : 0;
            mainAllocsRaw[k] = mainAllocs.Valid && mainAllocs.Count > 0 ? mainAllocs.GetSample(0).Count : 0;
            drawCallsRaw[k] = drawCalls.Valid ? drawCalls.LastValue : 0;
            rendererDrawsRaw[k] = bootstrap.ChunkRenderer.LastDrawCalls + bootstrap.People.LastDrawCalls;
            gcCollectRaw[k] = gcCollect.Valid ? gcCollect.LastValue : 0;
            gcCountRaw[k] = GC.CollectionCount(0);
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                var latest = timing[0];
                cpuFrameRaw[k] = (float)latest.cpuFrameTime;
                mainRaw[k] = (float)latest.cpuMainThreadFrameTime;
            }
            if (frame.Sequence != lastSequence)
            {
                lastSequence = frame.Sequence;
                stepMs[publishes] = frame.StepMsLast;
                publishMs[publishes] = frame.PublishMs;
                publishes++;
                if (frame.LagSteps > lagMax) lagMax = frame.LagSteps;
            }
        }


        void Finish(RenderFrame frame)
        {
            finished = true;
            var report = Build(frame);
            try
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(outPath));
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(outPath, report.ToJson());
                Debug.Log("PerfRecorder: wrote " + Path.GetFullPath(outPath));
            }
            catch (Exception error)
            {
                Debug.LogError("PerfRecorder: could not write " + outPath + ": " + error);
            }
            Application.Quit();
        }

        PerfReport Build(RenderFrame frame)
        {
            var delay = TimingDelay();
            // Frame j is described by raw entry j + 1 (the counters) and j + delay (the frame timings).
            var last = frames - Math.Max(1, delay);
            var count = Math.Max(0, last);
            var all = new float[count];
            var steady = new float[count];
            var rebuild = new float[count];
            int steadyCount = 0, rebuildCount = 0;
            var report = new PerfReport();
            long drawMax = 0;
            var rendererDrawMax = 0;
            int over25 = 0, over16 = 0;
            for (var j = 0; j < count; j++)
            {
                var duration = frameMs[j + 1];
                all[j] = duration;
                if (uploaded[j]) rebuild[rebuildCount++] = mainRaw[j + delay];
                else steady[steadyCount++] = mainRaw[j + delay];
                drawMax = Math.Max(drawMax, drawCallsRaw[j + 1]);
                rendererDrawMax = Math.Max(rendererDrawMax, rendererDrawsRaw[j]);
                if (!uploaded[j] && !excludedFromAllocations[j])
                {
                    Note(report.GcAllocBytesPerFrame, allocatedRaw[j + 1]);
                    Note(report.MainGcAllocsPerFrame, mainAllocsRaw[j + 1]);
                }
                var collected = gcCollectRaw[j + 1] > 0 || (j > 0 && gcCountRaw[j] != gcCountRaw[j - 1]);
                if (collected && duration > 25f) over25++;
                if (collected && duration > 16.7f) over16++;
            }

            report.Date = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            report.Machine = SystemInfo.processorType + " / " + SystemInfo.graphicsDeviceName + " / " + Screen.width + "x" + Screen.height;
            report.Tower = tower;
            report.Speed = bootstrap.Host.Speed;
            report.Seconds = Math.Round(recorded, 2);
            report.Frames = count;
            report.FrameMs = PerfReport.SpreadOf(all, count);
            report.MainMs = PerfReport.SpreadOf(steady, steadyCount);
            report.RebuildFrameMainMs = PerfReport.TailOf(rebuild, rebuildCount);
            report.GpuMs = PerfReport.SpreadOf(gpuWindow, gpuFrames);
            report.GpuFrames = gpuFrames;
            report.GpuPeople = gpuPeople;
            report.LoadSeconds = Math.Round(loadSeconds, 3);
            report.DrawCalls.Max = drawMax;
            report.RendererDrawCalls.Max = rendererDrawMax;
            report.SimStepsPerSecond = recorded > 0 ? Math.Round((frame.Step - firstStep) / recorded, 2) : 0;
            report.GcCollections = GC.CollectionCount(0) - startCollections;
            report.GcFramesOver25Ms = over25;
            report.GcFramesOver16_7MsPerMinute = recorded > 0 ? Math.Round(over16 / (recorded / 60.0), 3) : 0;
            var stepSpread = PerfReport.SpreadOf(stepMs, publishes);
            report.StepMs = stepSpread;
            report.PublishMs = PerfReport.SpreadOf(publishMs, publishes);
            report.Publishes = publishes;
            report.LagSteps.Max = lagMax;
            if (probe.Done)
            {
                report.Save = new PerfReport.SaveNumbers
                {
                    CloneMs = Math.Round(probe.Timings.CloneMs, 3),
                    GzipMs = Math.Round(probe.Timings.GzipMs, 3),
                    MaxFrameMsDuringSave = Math.Round(probe.MaxFrameMsDuringSave, 3),
                };
            }
            report.AtlasLoadMs = Math.Round(bootstrap.Atlases.LoadMs, 3);
            report.AtlasEdgeColorsMs = Math.Round(bootstrap.Atlases.EdgeColorsMs, 3);
            report.PeopleCount = frame.PeopleCount;
            report.LookCount = frame.LookCount;
            report.FrameTimingDelay = delay;
            return report;
        }

        static void Note(PerfReport.Allocation allocation, long value)
        {
            if (value <= 0) return;
            allocation.FramesNonZero++;
            if (value > allocation.Max) allocation.Max = value;
        }

        /// <summary>
        /// The delay d (in frames) for which FrameTimingManager's frame time in raw entry k + d best
        /// matches the measured length of frame k, which is the delta read in entry k + 1.
        /// </summary>
        int TimingDelay()
        {
            var best = 0;
            var bestError = double.MaxValue;
            for (var delay = 0; delay <= MaxTimingDelay; delay++)
            {
                double error = 0;
                var samples = 0;
                for (var k = 0; k + Math.Max(1, delay) < frames; k++)
                {
                    var cpu = cpuFrameRaw[k + delay];
                    if (cpu <= 0) continue;
                    error += Math.Abs(cpu - frameMs[k + 1]);
                    samples++;
                }
                if (samples == 0) continue;
                error /= samples;
                if (error < bestError)
                {
                    bestError = error;
                    best = delay;
                }
            }
            return best;
        }
    }
}

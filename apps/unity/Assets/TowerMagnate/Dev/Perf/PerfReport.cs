using System;
using Newtonsoft.Json;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The JSON a measured run writes (-tmPerfOut). Times are milliseconds unless the name says
    /// otherwise. scripts/unity/perf.ps1 reads it and checks the budgets.
    /// </summary>
    public sealed class PerfReport
    {
        [JsonProperty("date")] public string Date = "";
        [JsonProperty("machine")] public string Machine = "";
        [JsonProperty("tower")] public string Tower = "";
        [JsonProperty("speed")] public int Speed;
        [JsonProperty("seconds")] public double Seconds;
        [JsonProperty("frames")] public int Frames;
        /// <summary>Time between frames (Time.unscaledDeltaTime). With VSync on it reads about 16.7 ms at best.</summary>
        [JsonProperty("frameMs")] public Spread FrameMs = new Spread();
        /// <summary>
        /// The CPU work of each frame: the larger of FrameTiming's cpuMainThreadFrameTime (which leaves out
        /// the wait for present) and cpuRenderThreadFrameTime. The frame budget (99th percentile under
        /// 12 ms with VSync on) is read from it, since frameMs cannot go under the VSync interval.
        /// </summary>
        [JsonProperty("frameWorkMs")] public Spread FrameWorkMs = new Spread();
        /// <summary>FrameTiming cpuRenderThreadFrameTime of every recorded frame.</summary>
        [JsonProperty("renderThreadMs")] public Spread RenderThreadMs = new Spread();
        /// <summary>Main-thread work of steady frames: FrameTiming cpuMainThreadFrameTime, which leaves out the wait for present.</summary>
        [JsonProperty("mainMs")] public Spread MainMs = new Spread();
        [JsonProperty("rebuildFrameMainMs")] public Tail RebuildFrameMainMs = new Tail();
        /// <summary>gpuFrameTime over PerfRecorder.GpuWindowSeconds with VSync off at the -tmHour hour, before the skip (with VSync on it reads the VSync interval). Null when no GPU timing came: not measured.</summary>
        [JsonProperty("gpuMs")] public Spread? GpuMs;
        [JsonProperty("gpuFrames")] public int GpuFrames;
        /// <summary>The people drawn when the GPU window started.</summary>
        [JsonProperty("gpuPeople")] public int GpuPeople;
        /// <summary>Null as written by the player. perf.ps1 -Budgets full writes it into the night-rain report: its gpuMs.p50 minus the post-off pass's (and postP99Ms, the same for p99).</summary>
        [JsonProperty("postMs")] public double? PostMs;
        [JsonProperty("loadSeconds")] public double LoadSeconds;
        /// <summary>The Draw Calls Count counter, all draws of the frame. The player lists no Render counters (ProfilerRecorderHandle.GetAvailable has none, with or without -profiler-enable or Profiler.enabled), so it reads 0 and is written as null: not measured.</summary>
        [JsonProperty("drawCalls")] public Maximum? DrawCalls;
        /// <summary>
        /// The draws the client's renderers issued (chunks, people, cars, effects, sky, city, rain). It leaves
        /// out URP's own draws (the ground's two, post-processing, any UI), so it is a lower bound on the
        /// frame's draw calls. The draw-call budget is read from it, since drawCalls cannot be measured in a player.
        /// </summary>
        [JsonProperty("rendererDrawCalls")] public Maximum RendererDrawCalls = new Maximum();
        /// <summary>GC Allocated In Frame of steady frames. The counter covers every thread, the simulation thread too.</summary>
        [JsonProperty("gcAllocBytesPerFrame")] public Allocation GcAllocBytesPerFrame = new Allocation();
        /// <summary>
        /// GC.Alloc samples on the main thread in steady frames. They include Unity's own, so the budget
        /// is read against mainGcAllocsBaseline: framesAboveBaseline and meanAboveBaseline.
        /// </summary>
        [JsonProperty("mainGcAllocsPerFrame")] public MainAllocations MainGcAllocsPerFrame = new MainAllocations();
        /// <summary>
        /// GC.Alloc samples on the main thread per frame over PerfRecorder.BaselineSeconds with every client
        /// component off: Unity's own main-thread allocations. Null when the window did not run.
        /// </summary>
        [JsonProperty("mainGcAllocsBaseline")] public Baseline? MainGcAllocsBaseline;
        [JsonProperty("gcCollections")] public int GcCollections;
        [JsonProperty("gcFramesOver25Ms")] public int GcFramesOver25Ms;
        [JsonProperty("gcFramesOver16_7MsPerMinute")] public double GcFramesOver16_7MsPerMinute;
        [JsonProperty("stepMs")] public Spread StepMs = new Spread();
        [JsonProperty("publishMs")] public Spread PublishMs = new Spread();
        /// <summary>Of publishMs: the UI state refresh (UiStateRefresher.Refresh) of each publish, the minute blocks and the watched inspections.</summary>
        [JsonProperty("uiRefreshMs")] public Spread UiRefreshMs = new Spread();
        /// <summary>Each finished minute refresh of the UI blocks, summed over the publishes it was spread on.</summary>
        [JsonProperty("uiMinuteRefreshMs")] public Tail UiMinuteRefreshMs = new Tail();
        [JsonProperty("publishes")] public int Publishes;
        /// <summary>True when the game UI was attached (false with -tmNoUi).</summary>
        [JsonProperty("uiAttached")] public bool UiAttached;
        /// <summary>The profiler markers summed into uiMs that this player has (PerfRecorder.UiMarkerNames).</summary>
        [JsonProperty("uiMarkers")] public string[] UiMarkers = Array.Empty<string>();
        /// <summary>The UI's main-thread time of steady frames (no rebuild, no UI action). Null without UI markers.</summary>
        [JsonProperty("uiMs")] public Spread? UiMs;
        /// <summary>The UI's main-thread time of the frames where the recorder changed the tool or opened or closed a window, and the two after each. Null without actions.</summary>
        [JsonProperty("uiActionMs")] public Spread? UiActionMs;
        [JsonProperty("uiActionFrames")] public int UiActionFrames;
        /// <summary>The largest uiActionMs frame by action (the action's frame and the two after it). Null without actions.</summary>
        [JsonProperty("uiActionMaxMs")] public ColdActions? UiActionMaxMs;
        /// <summary>The first time of each action, done before the recording (the largest UI time of its frame and the three after). Null without actions.</summary>
        [JsonProperty("uiColdActionMs")] public ColdActions? UiColdActionMs;
        /// <summary>Tool changes and window opens and closes the recorder made (-tmUiActions).</summary>
        [JsonProperty("uiActions")] public int UiActions;
        /// <summary>With -tmUiAlloc: the binary profiler log written after the recorded frames (PerfRecorder.ProfileSeconds).</summary>
        [JsonProperty("profileLog")] public string? ProfileLog;
        /// <summary>
        /// Written by perf.ps1 from the profiler log (ProfileAllocations): the main thread's GC.Alloc bytes
        /// per second in all, under the UI's markers (PerfRecorder.UiMarkerNames), and elsewhere. Null in the player's report.
        /// </summary>
        [JsonProperty("mainAllocBytesPerSecond")] public double? MainAllocBytesPerSecond;
        [JsonProperty("uiAllocBytesPerSecond")] public double? UiAllocBytesPerSecond;
        /// <summary>UI Toolkit's draw counters of the panel's repaint after the recorded frames (UiDrawStats). Null when they could not be read; uiDrawCallsError says why.</summary>
        [JsonProperty("uiDrawCalls")] public UiDraws? UiDrawCalls;
        [JsonProperty("uiDrawCallsError")] public string? UiDrawCallsError;
        /// <summary>The draws of the marker renderers (tool markers and person marks).</summary>
        [JsonProperty("markerDrawCalls")] public Maximum MarkerDrawCalls = new Maximum();
        [JsonProperty("lagSteps")] public Maximum LagSteps = new Maximum();
        /// <summary>Steps the tower advanced per recorded second; the clock asks 120 at speed 3 (x20).</summary>
        [JsonProperty("simStepsPerSecond")] public double SimStepsPerSecond;
        /// <summary>Heap growth on the simulation thread per step (SimHostOptions.MeasureAllocations). Null when no step was measured.</summary>
        [JsonProperty("simThreadHeapGrowth")] public HeapGrowth? SimThreadHeapGrowth;
        [JsonProperty("save")] public SaveNumbers? Save;
        [JsonProperty("atlasLoadMs")] public double AtlasLoadMs;
        [JsonProperty("atlasEdgeColorsMs")] public double AtlasEdgeColorsMs;
        [JsonProperty("peopleCount")] public int PeopleCount;
        [JsonProperty("lookCount")] public int LookCount;
        /// <summary>How many frames late FrameTimingManager's timings came, found by matching its frame times to the measured ones.</summary>
        [JsonProperty("frameTimingDelay")] public int FrameTimingDelay;

        public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented);

        public sealed class Spread
        {
            [JsonProperty("p50")] public double P50;
            [JsonProperty("p95")] public double P95;
            [JsonProperty("p99")] public double P99;
            [JsonProperty("max")] public double Max;
        }

        public sealed class Tail
        {
            [JsonProperty("p99")] public double P99;
            [JsonProperty("max")] public double Max;
            [JsonProperty("frames")] public int Frames;
        }

        public sealed class Maximum
        {
            [JsonProperty("max")] public double Max;
        }

        public sealed class ColdActions
        {
            [JsonProperty("toolChange")] public double ToolChange;
            [JsonProperty("toolBack")] public double ToolBack;
            [JsonProperty("windowOpen")] public double WindowOpen;
            [JsonProperty("windowClose")] public double WindowClose;
        }

        public sealed class UiDraws
        {
            /// <summary>drawRanges plus immediateDraws: the panel's draw calls.</summary>
            [JsonProperty("drawCalls")] public long DrawCalls;
            [JsonProperty("drawRanges")] public long DrawRanges;
            [JsonProperty("drawRangeCalls")] public long DrawRangeCalls;
            [JsonProperty("immediateDraws")] public long ImmediateDraws;
            [JsonProperty("commands")] public long Commands;
            [JsonProperty("drawCommands")] public long DrawCommands;
            [JsonProperty("materialSets")] public long MaterialSets;
        }

        public sealed class Allocation
        {
            [JsonProperty("max")] public long Max;
            [JsonProperty("framesNonZero")] public int FramesNonZero;
        }

        public sealed class MainAllocations
        {
            [JsonProperty("max")] public long Max;
            [JsonProperty("framesNonZero")] public int FramesNonZero;
            [JsonProperty("mean")] public double Mean;
            /// <summary>Steady frames with more samples than the baseline's maximum. Null without a baseline.</summary>
            [JsonProperty("framesAboveBaseline")] public int? FramesAboveBaseline;
            /// <summary>The mean minus the baseline's mean; an allocation of the client in every frame adds about 1. Null without a baseline.</summary>
            [JsonProperty("meanAboveBaseline")] public double? MeanAboveBaseline;
            /// <summary>Of framesAboveBaseline: those with a collection, a newly taken host frame, a look upload, or inside the save probe.</summary>
            [JsonProperty("aboveBaselineWithCollection")] public int AboveBaselineWithCollection;
            [JsonProperty("aboveBaselineWithNewFrame")] public int AboveBaselineWithNewFrame;
            [JsonProperty("aboveBaselineWithLookUpload")] public int AboveBaselineWithLookUpload;
            [JsonProperty("aboveBaselineDuringSave")] public int AboveBaselineDuringSave;
            /// <summary>Of framesAboveBaseline: those in which the host raised an engine event.</summary>
            [JsonProperty("aboveBaselineWithEvent")] public int AboveBaselineWithEvent;
            /// <summary>Of framesAboveBaseline: those in which an engine event of a type not raised before in the run came.</summary>
            [JsonProperty("aboveBaselineWithNewEventType")] public int AboveBaselineWithNewEventType;
        }

        public sealed class Baseline
        {
            [JsonProperty("frames")] public int Frames;
            /// <summary>How many client components were turned off.</summary>
            [JsonProperty("components")] public int Components;
            [JsonProperty("min")] public long Min;
            [JsonProperty("max")] public long Max;
            [JsonProperty("mean")] public double Mean;
        }

        /// <summary>
        /// GC.GetTotalMemory growth over the loop iterations that stepped without a collection: inside
        /// Engine.Step, and in the rest of the iteration (publish, layout refresh, saves). Under Unity's
        /// Boehm GC it moves in whole heap blocks, so it is an average, not an exact count.
        /// </summary>
        public sealed class HeapGrowth
        {
            [JsonProperty("steps")] public long Steps;
            [JsonProperty("engineBytesPerStep")] public double EngineBytesPerStep;
            [JsonProperty("clientBytesPerStep")] public double ClientBytesPerStep;
            /// <summary>Of clientBytesPerStep: the layout and unit state refresh, and the publish.</summary>
            [JsonProperty("refreshBytesPerStep")] public double RefreshBytesPerStep;
            [JsonProperty("publishBytesPerStep")] public double PublishBytesPerStep;
        }

        public sealed class SaveNumbers
        {
            /// <summary>Null when the step failed (DevRequest.ProbeSave answers NaN): not measured.</summary>
            [JsonProperty("cloneMs")] public double? CloneMs;
            /// <summary>Null when the gzip threw: not measured.</summary>
            [JsonProperty("gzipMs")] public double? GzipMs;
            [JsonProperty("maxFrameMsDuringSave")] public double MaxFrameMsDuringSave;
        }

        /// <summary>The p50, p95, p99 and max of the first count values, by nearest rank. Sorts a copy.</summary>
        public static Spread SpreadOf(float[] values, int count)
        {
            var sorted = Sorted(values, count);
            return new Spread { P50 = Rank(sorted, 0.50), P95 = Rank(sorted, 0.95), P99 = Rank(sorted, 0.99), Max = count == 0 ? 0 : sorted[count - 1] };
        }

        public static Tail TailOf(float[] values, int count)
        {
            var sorted = Sorted(values, count);
            return new Tail { P99 = Rank(sorted, 0.99), Max = count == 0 ? 0 : sorted[count - 1], Frames = count };
        }

        static float[] Sorted(float[] values, int count)
        {
            var sorted = new float[count];
            Array.Copy(values, sorted, count);
            Array.Sort(sorted);
            return sorted;
        }

        static double Rank(float[] sorted, double quantile)
        {
            if (sorted.Length == 0) return 0;
            var rank = (int)Math.Ceiling(quantile * sorted.Length) - 1;
            return Math.Round(sorted[Math.Max(0, Math.Min(sorted.Length - 1, rank))], 4);
        }
    }
}

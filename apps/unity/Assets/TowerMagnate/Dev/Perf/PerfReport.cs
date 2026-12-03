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
        [JsonProperty("frameMs")] public Spread FrameMs = new Spread();
        /// <summary>Main-thread work of steady frames: FrameTiming cpuMainThreadFrameTime, which leaves out the wait for present.</summary>
        [JsonProperty("mainMs")] public Spread MainMs = new Spread();
        [JsonProperty("rebuildFrameMainMs")] public Tail RebuildFrameMainMs = new Tail();
        /// <summary>gpuFrameTime over PerfRecorder.GpuWindowSeconds with VSync off at the -tmHour hour, before the skip (with VSync on it reads the VSync interval). Null when no GPU timing came: not measured.</summary>
        [JsonProperty("gpuMs")] public Spread? GpuMs;
        [JsonProperty("gpuFrames")] public int GpuFrames;
        /// <summary>The people drawn when the GPU window started.</summary>
        [JsonProperty("gpuPeople")] public int GpuPeople;
        /// <summary>Not measured yet (Task 28 adds post-processing).</summary>
        [JsonProperty("postMs")] public double? PostMs;
        [JsonProperty("loadSeconds")] public double LoadSeconds;
        /// <summary>The Draw Calls Count counter, all draws URP made. It reads 0 in a player without a connected profiler, and then it is null: not measured.</summary>
        [JsonProperty("drawCalls")] public Maximum? DrawCalls;
        /// <summary>
        /// The indirect draws ChunkRenderer and PeopleRenderer issued for the tower camera. It leaves out
        /// URP's own draws (the ground's two, the sky, post-processing, any UI), so it is a lower bound on
        /// the frame's draw calls. The draw-call budget is read from it while drawCalls is not measured.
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
        [JsonProperty("publishes")] public int Publishes;
        [JsonProperty("lagSteps")] public Maximum LagSteps = new Maximum();
        /// <summary>Steps the tower advanced per recorded second; the clock asks 120 at speed 5.</summary>
        [JsonProperty("simStepsPerSecond")] public double SimStepsPerSecond;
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

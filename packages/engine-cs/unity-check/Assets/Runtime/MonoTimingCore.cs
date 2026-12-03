using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

/// <summary>
/// Times the C# engine on the 15,000-person tower under Unity's Mono: gzip load and save, the step
/// cost over 600 steps, and the pause a save on a worker thread causes while the main thread steps.
/// Every result goes to <c>log</c> as a line that starts with "timing:". Called by the editor method
/// MonoTiming.Run and by MonoTimingPlayer.
/// </summary>
public static class MonoTimingCore
{
    private const int Repeats = 5;
    private const int Steps = 600;

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private static double Median(List<double> values)
    {
        var sorted = values.OrderBy(value => value).ToList();
        return sorted[sorted.Count / 2];
    }

    private static IReadOnlyList<QueuedCommand> CommandsFor(TowerState state, ref int accepted) =>
        state.StarsPending == true
            ? new[] { new QueuedCommand { Id = "accept-stars-" + ++accepted, Command = new AcceptStarsCommand() } }
            : Array.Empty<QueuedCommand>();

    public static void Run(string savePath, Action<string> log)
    {
        log("timing: runtime " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        var bytes = File.ReadAllBytes(savePath);

        TowerState state = null;
        var fromTimes = new List<double>();
        for (var index = 0; index < Repeats; index++)
        {
            var started = Stopwatch.GetTimestamp();
            state = EngineApi.FromGzip(bytes);
            fromTimes.Add(Ms(Stopwatch.GetTimestamp() - started));
        }
        log("timing: fromGzip " + Median(fromTimes).ToString("F1", CultureInfo.InvariantCulture) + " ms");

        var toTimes = new List<double>();
        for (var index = 0; index < Repeats; index++)
        {
            var started = Stopwatch.GetTimestamp();
            EngineApi.ToGzip(state);
            toTimes.Add(Ms(Stopwatch.GetTimestamp() - started));
        }
        log("timing: toGzip " + Median(toTimes).ToString("F1", CultureInfo.InvariantCulture) + " ms");

        var accepted = 0;
        var stepTimes = new List<double>();
        for (var index = 0; index < Steps; index++)
        {
            var commands = CommandsFor(state, ref accepted);
            var started = Stopwatch.GetTimestamp();
            EngineApi.Step(state, commands, 1);
            stepTimes.Add(Ms(Stopwatch.GetTimestamp() - started));
        }
        var sorted = stepTimes.OrderBy(value => value).ToList();
        log("timing: step median " + sorted[sorted.Count / 2].ToString("F2", CultureInfo.InvariantCulture) + " ms p95 " + sorted[(int)(sorted.Count * 0.95)].ToString("F2", CultureInfo.InvariantCulture) + " ms max " + sorted[sorted.Count - 1].ToString("F2", CultureInfo.InvariantCulture) + " ms over " + Steps + " steps");

        // The clone is taken on this thread, which owns the live state; only the gzip runs elsewhere.
        var clone = state.Clone();
        GC.Collect();
        var collectionsBefore = GC.CollectionCount(0);
        double largestGapMs = 0;
        var spinning = 1;
        var spinner = new Thread(() =>
        {
            var last = Stopwatch.GetTimestamp();
            while (Volatile.Read(ref spinning) == 1)
            {
                Thread.Sleep(1);
                var now = Stopwatch.GetTimestamp();
                largestGapMs = Math.Max(largestGapMs, Ms(now - last));
                last = now;
            }
        }) { IsBackground = true };
        spinner.Start();
        Exception workerError = null;
        var worker = new Thread(() =>
        {
            try
            {
                for (var index = 0; index < Repeats; index++) EngineApi.ToGzip(clone);
            }
            catch (Exception error)
            {
                workerError = error;
            }
        }) { IsBackground = true };
        worker.Start();
        while (worker.IsAlive) EngineApi.Step(state, CommandsFor(state, ref accepted), 1);
        worker.Join();
        Volatile.Write(ref spinning, 0);
        spinner.Join();
        if (workerError != null) throw new InvalidOperationException("save worker failed", workerError);
        log("timing: save gc collections " + (GC.CollectionCount(0) - collectionsBefore) + " largest pause " + largestGapMs.ToString("F1", CultureInfo.InvariantCulture) + " ms");
    }
}

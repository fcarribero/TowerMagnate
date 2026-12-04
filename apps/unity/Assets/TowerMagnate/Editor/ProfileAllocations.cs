using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TowerMagnate.Client.Dev;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace TowerMagnate.Client.Editor
{
    /// <summary>
    /// Reads a binary profiler log written by a measured run (-tmUiAlloc) and sums the main thread's
    /// GC.Alloc bytes: in all, under the UI's markers (PerfRecorder.UiMarkerNames, and anything they
    /// call), and by the first TowerMagnate method of each allocation's call stack. Batch mode:
    /// <c>-executeMethod TowerMagnate.Client.Editor.ProfileAllocations.Run -tmProfile &lt;log.raw&gt; -tmProfileOut &lt;json&gt;</c>.
    /// scripts/unity/perf.ps1 runs it after the windows pass.
    /// </summary>
    public static class ProfileAllocations
    {
        sealed class Result
        {
            public int Frames;
            public double Seconds;
            public double MainAllocBytesPerSecond;
            public double UiAllocBytesPerSecond;
            public double UiAllocsPerSecond;
            public Dictionary<string, double> ByMarker = new Dictionary<string, double>();
            public Dictionary<string, double> UiBySite = new Dictionary<string, double>();
            public string? Error;

            /// <summary>The result as JSON, with the field names perf.ps1 reads.</summary>
            public string ToJson()
            {
                var text = new StringBuilder();
                text.Append("{\n");
                text.Append("  \"frames\": ").Append(Frames.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                text.Append("  \"seconds\": ").Append(Number(Seconds)).Append(",\n");
                text.Append("  \"mainAllocBytesPerSecond\": ").Append(Number(MainAllocBytesPerSecond)).Append(",\n");
                text.Append("  \"uiAllocBytesPerSecond\": ").Append(Number(UiAllocBytesPerSecond)).Append(",\n");
                text.Append("  \"uiAllocsPerSecond\": ").Append(Number(UiAllocsPerSecond)).Append(",\n");
                Map(text, "byMarker", ByMarker);
                text.Append(",\n");
                Map(text, "uiBySite", UiBySite);
                text.Append(",\n  \"error\": ").Append(Error == null ? "null" : Quote(Error)).Append("\n}\n");
                return text.ToString();
            }

            static void Map(StringBuilder text, string name, Dictionary<string, double> map)
            {
                text.Append("  ").Append(Quote(name)).Append(": {");
                var first = true;
                foreach (var pair in map)
                {
                    text.Append(first ? "\n" : ",\n").Append("    ").Append(Quote(pair.Key)).Append(": ").Append(Number(pair.Value));
                    first = false;
                }
                text.Append(first ? "}" : "\n  }");
            }

            static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

            static string Quote(string value)
            {
                var text = new StringBuilder("\"");
                foreach (var c in value)
                {
                    if (c == '"' || c == '\\') text.Append('\\').Append(c);
                    else if (c < ' ') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else text.Append(c);
                }
                return text.Append('"').ToString();
            }
        }

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            var input = Argument(args, "-tmProfile");
            var output = Argument(args, "-tmProfileOut");
            var result = new Result();
            var code = 0;
            try
            {
                if (input == null || output == null) throw new ArgumentException("needs -tmProfile and -tmProfileOut");
                Read(input, result);
            }
            catch (Exception error)
            {
                result.Error = error.GetType().Name + ": " + error.Message;
                code = 1;
            }
            if (output != null) File.WriteAllText(output, result.ToJson());
            Debug.Log("ProfileAllocations: " + result.ToJson());
            EditorApplication.Exit(code);
        }

        static string? Argument(string[] args, string name)
        {
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        static void Read(string path, Result result)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("no profiler log", path);
            if (!ProfilerDriver.LoadProfile(path, false)) throw new InvalidOperationException("the profiler could not load " + path);
            var ui = new HashSet<string>(PerfRecorder.UiMarkerNames, StringComparer.Ordinal);
            var stack = new List<ulong>();
            var sites = new Dictionary<string, double>(StringComparer.Ordinal);
            var methods = new Dictionary<ulong, string>();
            double total = 0, uiTotal = 0, seconds = 0;
            long uiCount = 0;
            // The first frames after the profiler starts can be partial.
            for (var frame = ProfilerDriver.firstFrameIndex + 2; frame <= ProfilerDriver.lastFrameIndex; frame++)
            {
                using var view = ProfilerDriver.GetRawFrameDataView(frame, 0);
                if (!view.valid) continue;
                result.Frames++;
                seconds += view.frameTimeMs / 1000.0;
                var gcAlloc = view.GetMarkerId("GC.Alloc");
                var index = 0;
                while (index < view.sampleCount)
                {
                    // Each root sample is a PlayerLoop step (or a loose marker of the main thread).
                    Walk(view, ref index, gcAlloc, ui, null, false, result, stack, sites, methods, ref total, ref uiTotal, ref uiCount);
                }
            }
            result.Seconds = Math.Round(seconds, 3);
            if (seconds <= 0) throw new InvalidOperationException("no main-thread frames in " + path);
            result.MainAllocBytesPerSecond = Math.Round(total / seconds, 1);
            result.UiAllocBytesPerSecond = Math.Round(uiTotal / seconds, 1);
            result.UiAllocsPerSecond = Math.Round(uiCount / seconds, 1);
            foreach (var key in result.ByMarker.Keys.ToList()) result.ByMarker[key] = Math.Round(result.ByMarker[key] / seconds, 1);
            foreach (var site in sites.OrderByDescending(pair => pair.Value).Take(40)) result.UiBySite[site.Key] = Math.Round(site.Value / seconds, 1);
        }

        /// <summary>Walks the sample at index and its children; GC.Alloc bytes go to the top marker and, under a UI marker, to the UI.</summary>
        static void Walk(RawFrameDataView view, ref int index, int gcAlloc, HashSet<string> ui, string? top, bool underUi, Result result,
            List<ulong> stack, Dictionary<string, double> sites, Dictionary<ulong, string> methods, ref double total, ref double uiTotal, ref long uiCount)
        {
            var sample = index++;
            var marker = view.GetSampleMarkerId(sample);
            var name = view.GetSampleName(sample);
            top ??= name;
            underUi |= ui.Contains(name);
            if (marker == gcAlloc && view.GetSampleMetadataCount(sample) > 0)
            {
                var bytes = view.GetSampleMetadataAsLong(sample, 0);
                total += bytes;
                result.ByMarker.TryGetValue(top, out var sum);
                result.ByMarker[top] = sum + bytes;
                if (underUi)
                {
                    uiTotal += bytes;
                    uiCount++;
                    var site = SiteOf(view, sample, stack, methods);
                    sites.TryGetValue(site, out var siteSum);
                    sites[site] = siteSum + bytes;
                }
            }
            var children = view.GetSampleChildrenCount(sample);
            for (var child = 0; child < children; child++)
                Walk(view, ref index, gcAlloc, ui, top, underUi, result, stack, sites, methods, ref total, ref uiTotal, ref uiCount);
        }

        /// <summary>The innermost TowerMagnate method of the allocation's call stack, else its innermost method.</summary>
        static string SiteOf(RawFrameDataView view, int sample, List<ulong> stack, Dictionary<ulong, string> methods)
        {
            stack.Clear();
            view.GetSampleCallstack(sample, stack);
            string? first = null;
            foreach (var address in stack)
            {
                if (!methods.TryGetValue(address, out var method))
                {
                    var info = view.ResolveMethodInfo(address);
                    method = string.IsNullOrEmpty(info.methodName) ? "?" : info.methodName;
                    if (info.sourceFileLine > 0) method += ":" + info.sourceFileLine.ToString(CultureInfo.InvariantCulture);
                    methods[address] = method;
                }
                first ??= method;
                if (method.IndexOf("TowerMagnate", StringComparison.Ordinal) >= 0) return method;
            }
            return first ?? "(no call stack)";
        }
    }
}

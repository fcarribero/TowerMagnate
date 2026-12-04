using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The -tm arguments of a dev run. Other arguments (Unity's own) are ignored. An argument with a
    /// missing or bad value is ignored with a warning.
    /// </summary>
    public sealed class LaunchArguments
    {
        LaunchArguments() { }

        /// <summary>-tmTower &lt;name&gt;: the dev tower to start with.</summary>
        public string? Tower { get; private set; }

        /// <summary>-tmSpeed &lt;0-5&gt;: the speed to start at.</summary>
        public int? Speed { get; private set; }

        /// <summary>-tmHour &lt;h&gt;: run to this hour once the tower is running (dev towers only).</summary>
        public double? Hour { get; private set; }

        /// <summary>-tmShots &lt;plan.json&gt;: the screenshot plan (Task 28).</summary>
        public string? ShotsPlan { get; private set; }

        /// <summary>-tmPerf &lt;seconds&gt;: the length of a measured run.</summary>
        public double? PerfSeconds { get; private set; }

        /// <summary>-tmPerfOut &lt;path&gt;: where the performance recorder writes (Task 23).</summary>
        public string? PerfOut { get; private set; }

        /// <summary>-tmQuit: quit when the run is over.</summary>
        public bool Quit { get; private set; }

        /// <summary>-tmConsole "&lt;commands separated by ;&gt;": console lines to run once the tower is running.</summary>
        public string? ConsoleScript { get; private set; }

        /// <summary>-tmOverlayLog: the overlay also writes its lines to the log every second.</summary>
        public bool OverlayLog { get; private set; }

        /// <summary>-tmNoOverlay: start with the debug overlay hidden.</summary>
        public bool NoOverlay { get; private set; }

        /// <summary>-tmNoUi: run without the game UI (the scene alone).</summary>
        public bool NoUi { get; private set; }

        /// <summary>-tmUiGallery: open the UI gallery screen.</summary>
        public bool UiGallery { get; private set; }

        /// <summary>-tmUiOpen "&lt;windows separated by ,&gt;": windows to open once the UI is attached, as a shot's ui.open.</summary>
        public IReadOnlyList<string> UiOpen { get; private set; } = Array.Empty<string>();

        /// <summary>-tmUiActions: a measured run changes the tool and opens a window every few seconds (PerfRecorder.ActionEverySeconds).</summary>
        public bool UiActions { get; private set; }

        /// <summary>-tmUiAlloc: a measured run ends with a profiler capture for the UI's allocation (PerfRecorder.ProfileSeconds).</summary>
        public bool UiAlloc { get; private set; }

        /// <summary>The console script split at ';', trimmed, without empty lines.</summary>
        public string[] ConsoleLines =>
            ConsoleScript == null
                ? Array.Empty<string>()
                : ConsoleScript.Split(';').Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();

        public static LaunchArguments Parse(string[] args)
        {
            var parsed = new LaunchArguments();
            if (args == null) return parsed;
            for (var index = 0; index < args.Length; index++)
            {
                var name = args[index];
                switch (name)
                {
                    case "-tmQuit":
                        parsed.Quit = true;
                        continue;
                    case "-tmOverlayLog":
                        parsed.OverlayLog = true;
                        continue;
                    case "-tmNoOverlay":
                        parsed.NoOverlay = true;
                        continue;
                    case "-tmNoUi":
                        parsed.NoUi = true;
                        continue;
                    case "-tmUiGallery":
                        parsed.UiGallery = true;
                        continue;
                    case "-tmUiActions":
                        parsed.UiActions = true;
                        continue;
                    case "-tmUiAlloc":
                        parsed.UiAlloc = true;
                        continue;
                    case "-tmTower":
                    case "-tmSpeed":
                    case "-tmHour":
                    case "-tmShots":
                    case "-tmPerf":
                    case "-tmPerfOut":
                    case "-tmConsole":
                    case "-tmUiOpen":
                        break;
                    default:
                        if (name.StartsWith("-tm", StringComparison.Ordinal)) Warn("unknown argument " + name + "; ignored");
                        continue;
                }

                if (index + 1 >= args.Length || args[index + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    Warn(name + " needs a value; ignored");
                    continue;
                }
                var value = args[++index];
                parsed.Set(name, value);
            }
            return parsed;
        }

        void Set(string name, string value)
        {
            switch (name)
            {
                case "-tmTower":
                    Tower = value;
                    return;
                case "-tmSpeed":
                    if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var speed) && speed <= 5) Speed = speed;
                    else Warn("-tmSpeed must be 0 to 5, got " + value + "; ignored");
                    return;
                case "-tmHour":
                    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var hour) && hour >= 0 && hour < 24) Hour = hour;
                    else Warn("-tmHour must be at least 0 and below 24, got " + value + "; ignored");
                    return;
                case "-tmShots":
                    ShotsPlan = value;
                    return;
                case "-tmPerf":
                    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds > 0) PerfSeconds = seconds;
                    else Warn("-tmPerf must be a number of seconds above 0, got " + value + "; ignored");
                    return;
                case "-tmPerfOut":
                    PerfOut = value;
                    return;
                case "-tmConsole":
                    ConsoleScript = value;
                    return;
                case "-tmUiOpen":
                    UiOpen = value.Split(',').Select(entry => entry.Trim()).Where(entry => entry.Length > 0).ToArray();
                    return;
            }
        }

        static void Warn(string message) => Debug.LogWarning("LaunchArguments: " + message);
    }
}

using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using Unity.Profiling;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The debug overlay: seven IMGUI lines at the top left. The lines are built in Update, so the
    /// -tmOverlayLog copy in the log works in batch mode too, where OnGUI may not run. Hidden and not
    /// logging, the component is disabled, so it does nothing and allocates nothing.
    /// </summary>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class DebugOverlay : MonoBehaviour
    {
        const double StepsPerDay = 8640;
        const float QueryInterval = 1f;
        const float LogInterval = 1f;
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        readonly string[] lines = new string[7];
        TowerBootstrap bootstrap = null!;
        ProfilerRecorder gcAlloc;
        GUIStyle? style;
        float nextQuery;
        float nextLog;
        bool asked;
        int people;
        double money;
        bool haveCounts;
        bool visible = true;
        bool logLines;

        /// <summary>Shown only while the dev console is open (DevAttach follows DevConsole.OpenChanged).</summary>
        public bool Visible
        {
            get => visible;
            set
            {
                visible = value;
                enabled = visible || logLines;
            }
        }

        /// <summary>Also write the lines to the log every second, prefixed "overlay:" (-tmOverlayLog).</summary>
        public bool LogLines
        {
            get => logLines;
            set
            {
                logLines = value;
                enabled = visible || logLines;
            }
        }

        void Awake()
        {
            bootstrap = GetComponent<TowerBootstrap>();
            // OnGUI places its labels itself, so the layout pass is skipped.
            useGUILayout = false;
            for (var index = 0; index < lines.Length; index++) lines[index] = "";
        }

        void OnEnable() => gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");

        void OnDisable() => gcAlloc.Dispose();

        void Update()
        {
            var now = Time.realtimeSinceStartup;
            var frame = bootstrap.Frame;
            if (frame != null && frame.Phase == HostPhase.Running && !asked && now >= nextQuery)
            {
                asked = true;
                nextQuery = now + QueryInterval;
                bootstrap.Host.Ask(new PopulationAndMoneyQuery(), answer =>
                {
                    people = answer.Population;
                    money = answer.Money;
                    haveCounts = true;
                    asked = false;
                }, _ => asked = false);
            }

            Build(frame);
            if (LogLines && now >= nextLog)
            {
                nextLog = now + LogInterval;
                foreach (var line in lines) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "overlay: {0}", line);
            }
        }

        void Build(RenderFrame? frame)
        {
            if (frame == null)
            {
                lines[0] = "step -  day -";
                lines[1] = "speed -  lag -";
                lines[2] = "sim step ms -";
            }
            else
            {
                var step = frame.Step;
                var day = (long)(step / StepsPerDay) + 1;
                var minutes = (int)(frame.HourOfDay * 60);
                lines[0] = string.Format(Invariant, "step {0:0}  day {1} {2:00}:{3:00}", step, day, minutes / 60, minutes % 60);
                lines[1] = string.Format(Invariant, "speed x{0}  lag {1:0}", GameClock.Multipliers[frame.Speed], frame.LagSteps);
                lines[2] = string.Format(Invariant, "sim step ms last {0:0.00} median {1:0.00} max {2:0.00}  publish {3:0.000}",
                    frame.StepMsLast, frame.StepMsMedian, frame.StepMsMax, frame.PublishMs);
            }
            var gc = gcAlloc.Valid ? gcAlloc.LastValue.ToString(Invariant) : "n/a";
            lines[3] = string.Format(Invariant, "frame ms {0:0.0}  gc alloc {1}", Time.unscaledDeltaTime * 1000f, gc);
            lines[4] = haveCounts ? string.Format(Invariant, "people {0}  money {1:0}", people, money) : "people -  money -";
            var phase = frame == null ? "" : frame.Phase == HostPhase.Running ? "" : "  (" + frame.Phase + ")";
            var frozen = bootstrap.Host.Frozen ? "  frozen" : "";
            var user = bootstrap.UserId == 0 ? "" : "  user " + bootstrap.UserId.ToString(Invariant);
            lines[5] = "save " + (frame == null ? "-" : SaveText(frame.Save)) + frozen + user + phase;
            var camera = bootstrap.TowerCamera;
            var orbit = camera.OrbitAngles;
            lines[6] = string.Format(Invariant, "camera fov {0:0.#}  zoom {1:0.00}  distance {2:0.0}  orbit {3:0} {4:0}  (+ - fov, middle drag orbit, 0 reset)",
                camera.FovDegrees, camera.Zoom, camera.FocusDistance, orbit.x, orbit.y);
        }

        static string SaveText(SaveStatus status)
        {
            switch (status)
            {
                case SaveStatus.LocalOnly: return "local only";
                case SaveStatus.Offline: return "offline, retrying";
                case SaveStatus.Failing: return "failing";
                case SaveStatus.Stopped: return "stopped";
                case SaveStatus.LoggedOut: return "logged out";
                case SaveStatus.Saving: return "saving";
                case SaveStatus.Saved: return "saved";
                default: return "idle";
            }
        }

        void OnGUI()
        {
            if (!Visible) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                style.normal.textColor = Color.white;
            }
            var area = new Rect(8, 8, 680, lines.Length * 20 + 12);
            GUI.Box(area, GUIContent.none);
            for (var index = 0; index < lines.Length; index++)
            {
                GUI.Label(new Rect(area.x + 6, area.y + 6 + index * 20, area.width - 12, 20), lines[index], style);
            }
        }
    }
}

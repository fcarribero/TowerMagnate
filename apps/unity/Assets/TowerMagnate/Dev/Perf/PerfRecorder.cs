using System;
using System.Globalization;
using System.IO;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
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
    /// skip, GpuWindowSeconds run with VSync off at the -tmHour hour for gpuMs (see GpuWindowSeconds),
    /// then BaselineSeconds with the client's components off (see BaselineSeconds).
    ///
    /// The UI's main-thread time of a frame (uiMs) is the sum of the markers in UiMarkerNames: the
    /// presenters' LateUpdate (UiRoot.WorkMarker) and UI Toolkit's PlayerLoop steps for input,
    /// panel update (styles, layout, events, schedulers) and repaint. With UiActions, the recorder
    /// changes the tool or opens a window every ActionEverySeconds and undoes it ActionUndoFrames
    /// later; the frames of each change and the two after it are action frames (uiActionMs), and
    /// everything from a change to two frames after its undo is left out of the steady statistics
    /// and of the allocation gate. After the measured frames it samples UI Toolkit's draw counters
    /// (UiDrawStats) for DrawSampleFrames frames.
    /// </remarks>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class PerfRecorder : MonoBehaviour
    {
        public const float SkipSeconds = 10f;
        /// <summary>
        /// The profiler markers summed into uiMs. The first four are siblings in the frame; UIR.DrawChain
        /// runs in the camera's rendering (PostLateUpdate.FinishFrameRendering), outside them. UI Toolkit
        /// creates them once a panel has updated, so the recorders start with the GPU window.
        /// </summary>
        public static readonly string[] UiMarkerNames =
        {
            UiRoot.WorkMarkerName,
            "PreUpdate.InputForUIUpdate",
            "PreLateUpdate.UIElementsUpdatePanels",
            "PostLateUpdate.UIElementsRepaintPanels",
            // The panel's draw submission, under the camera's rendering at the end of the frame.
            "UIR.DrawChain",
        };
        public const float ActionEverySeconds = 10f;
        const float FirstActionSeconds = 5f;
        const int ActionUndoFrames = 10;
        const int ActionTrailFrames = 2;
        const int DrawSampleFrames = 10;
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
        /// <summary>
        /// Unity allocates on the main thread in most frames of a development player (2 to 4 GC.Alloc
        /// samples) whatever the client does. For this window every client component is off
        /// (ClientComponents) and the main thread's samples per frame are the baseline; the recorded
        /// frames are then compared with it (mainGcAllocsBaseline, mainGcAllocsPerFrame).
        /// </summary>
        public const float BaselineSeconds = 20f;
        const int BaselineSettleFrames = 3;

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
        ProfilerRecorder[] uiRecorders = Array.Empty<ProfilerRecorder>();
        readonly System.Collections.Generic.List<string> uiMarkersFound = new System.Collections.Generic.List<string>();
        readonly FrameTiming[] timing = new FrameTiming[1];
        bool uiActions;
        const int ColdActions = 4;
        int warmStep;
        int warmFrame;
        readonly float[] coldMs = new float[ColdActions];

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
        float[] renderRaw = null!;
        bool[] publishedRaw = null!;
        bool[] looksRaw = null!;
        int[] frameCountRaw = null!;
        bool[] eventRaw = null!;
        bool[] newEventTypeRaw = null!;
        float[] uiRaw = null!;
        bool[] actionRaw = null!;
        // Which action an action frame belongs to: 0 tool change, 1 tool back, 2 window open, 3 window close.
        byte[] actionKindRaw = null!;
        byte actionKind;
        bool[] actionSpanRaw = null!;
        int[] markerDrawsRaw = null!;
        // The profiled tail (-tmUiAlloc): seconds left, -1 before it starts.
        bool uiAllocTail;
        float profileLeft = -1;
        string? profileLog;
        // The UI actions: when the next one is due (recorded seconds), the frame its undo is due, which kind is next.
        float nextActionAt = FirstActionSeconds;
        int undoAtFrame = -1;
        bool nextIsWindow;
        bool undoIsWindow;
        int actionFramesLeft;
        int actionSpanLeft;
        bool actionSpanOpen;
        int actions;
        int drawSamplesLeft = -1;
        UiDrawStats.Numbers? uiDraws;
        string? uiDrawsError;
        int eventsSeen;
        int newEventTypes;
        int newEventTypesAtLastRecord;
        // Sized up front, so adding a type does not allocate on the main thread.
        readonly System.Collections.Generic.HashSet<Type> eventTypes = new System.Collections.Generic.HashSet<Type>(256);
        int eventsAtLastRecord;
        bool eventsHooked;
        long allocStepsStart, engineAllocStart, simAllocStart, refreshAllocStart, publishAllocStart;
        float[] gpuWindow = null!;
        int gpuFrames;
        float gpuWindowLeft = -1;
        int vSyncCount;
        double firstStep;
        int frames;
        // One entry per taken render frame.
        float[] stepMs = null!;
        float[] publishMs = null!;
        float[] uiRefreshMs = null!;
        float[] uiMinuteMs = null!;
        int uiMinutes;
        float lastUiMinute = float.NaN;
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
        readonly ClientComponents client = new ClientComponents();
        long[] baselineRaw = null!;
        int baselineFrames;
        int baselineComponents;
        int baselineSettle;
        float baselineLeft = BaselineSeconds;
        bool baselineStarted;
        bool baselineDone;

        /// <summary>Sets the run up. Call once, right after AddComponent.</summary>
        public void Configure(double runSeconds, string reportPath, string towerName, bool withUiActions = false, bool withUiAllocTail = false)
        {
            uiActions = withUiActions;
            uiAllocTail = withUiAllocTail;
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
            renderRaw = new float[room];
            publishedRaw = new bool[room];
            looksRaw = new bool[room];
            frameCountRaw = new int[room];
            eventRaw = new bool[room];
            newEventTypeRaw = new bool[room];
            uiRaw = new float[room];
            actionRaw = new bool[room];
            actionKindRaw = new byte[room];
            actionSpanRaw = new bool[room];
            markerDrawsRaw = new int[room];
            uiRefreshMs = new float[room];
            uiMinuteMs = new float[room];
            gpuWindow = new float[(int)(GpuWindowSeconds * FramesPerSecondRoom * 4)];
            baselineRaw = new long[(int)(BaselineSeconds * FramesPerSecondRoom * 4)];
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

        /// <summary>
        /// Starts a recorder per UI marker. Called when the GPU window starts: UI Toolkit makes most of
        /// its markers once a panel updates, so they are not there yet when the recorder is added.
        /// </summary>
        void StartUiRecorders()
        {
            uiMarkersFound.Clear();
            var ui = new System.Collections.Generic.List<ProfilerRecorder>();
            foreach (var name in UiMarkerNames)
            {
                var recorder = StartMarker(name, ProfilerRecorderOptions.CollectOnlyOnCurrentThread | ProfilerRecorderOptions.SumAllSamplesInFrame);
                if (!recorder.Valid) continue;
                ui.Add(recorder);
                uiMarkersFound.Add(name);
            }
            uiRecorders = ui.ToArray();
            LogUiMarkers();
        }

        /// <summary>Lists every profiler marker whose name says UI, once, so the report can name what exists.</summary>
        static void LogUiMarkers()
        {
            var handles = new System.Collections.Generic.List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            var names = new System.Collections.Generic.List<string>();
            foreach (var handle in handles)
            {
                var name = ProfilerRecorderHandle.GetDescription(handle).Name;
                if (name.IndexOf("UIElements", StringComparison.Ordinal) >= 0 || name.IndexOf("UIR", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("InputForUI", StringComparison.Ordinal) >= 0 || name.IndexOf("Panel", StringComparison.Ordinal) >= 0 ||
                    name.StartsWith("TowerMagnate", StringComparison.Ordinal))
                    names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            Debug.Log("PerfRecorder: UI markers available: " + string.Join(", ", names));
        }

        void OnDisable()
        {
            allocated.Dispose();
            drawCalls.Dispose();
            gcCollect.Dispose();
            mainAllocs.Dispose();
            foreach (var recorder in uiRecorders) recorder.Dispose();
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
            if (running && !eventsHooked)
            {
                eventsHooked = true;
                bootstrap.Host.EventRaised += (raised, _) =>
                {
                    eventsSeen++;
                    if (eventTypes.Add(raised.GetType())) newEventTypes++;
                };
            }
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
                    StartUiRecorders();
                }
                if (gpuWindowLeft > 0)
                {
                    MeasureGpu();
                    return;
                }
                if (!baselineDone)
                {
                    MeasureBaseline();
                    return;
                }
                if (uiActions && warmStep < ColdActions) WarmUp();
                skipLeft -= Time.unscaledDeltaTime;
                if (skipLeft > 0 || (uiActions && warmStep < ColdActions)) return;
                recording = true;
                startCollections = GC.CollectionCount(0);
                lastSequence = frame!.Sequence;
                firstStep = frame.Step;
                allocStepsStart = frame.AllocSteps;
                engineAllocStart = frame.EngineAllocBytes;
                simAllocStart = frame.SimAllocBytes;
                refreshAllocStart = frame.RefreshAllocBytes;
                publishAllocStart = frame.PublishAllocBytes;
                return;
            }
            if (frame == null) return;
            if (profileLeft >= 0)
            {
                profileLeft -= Time.unscaledDeltaTime;
                if (profileLeft > 0) return;
                StopProfile();
                Finish(frame);
                return;
            }
            if (drawSamplesLeft >= 0)
            {
                SampleDraws();
                if (--drawSamplesLeft < 0)
                {
                    if (uiAllocTail && UiRoot.Current != null) StartProfile();
                    else Finish(frame);
                }
                return;
            }
            if (frames < frameMs.Length)
            {
                Record(frame);
                if (uiActions) Act();
            }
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
            if (undoAtFrame >= 0)
            {
                // Undo a pending action, so the draws are sampled on the plain HUD.
                Undo();
                return;
            }
            drawSamplesLeft = DrawSampleFrames;
        }

        /// <summary>
        /// The UI's main-thread allocation, from a profiler capture after the recorded frames: Unity's
        /// Boehm GC counts no bytes per thread, and GC Allocated In Frame counts every thread, the
        /// simulation's steps included. For ProfileSeconds the player writes a binary profiler log
        /// (with allocation call stacks) next to the report, at the same speed with the same windows
        /// open; scripts/unity/perf.ps1 then reads it in the editor (ProfileAllocations) and sums the
        /// main thread's GC.Alloc samples by the marker they run under.
        /// </summary>
        public const float ProfileSeconds = 20f;

        void StartProfile()
        {
            profileLog = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outPath)) ?? ".", Path.GetFileNameWithoutExtension(outPath) + "-profile");
            UnityEngine.Profiling.Profiler.logFile = profileLog;
            UnityEngine.Profiling.Profiler.enableBinaryLog = true;
            UnityEngine.Profiling.Profiler.enableAllocationCallstacks = true;
            UnityEngine.Profiling.Profiler.enabled = true;
            profileLeft = ProfileSeconds;
            Debug.Log("PerfRecorder: profiling " + ProfileSeconds + " s into " + profileLog + ".raw");
        }

        void StopProfile()
        {
            UnityEngine.Profiling.Profiler.enabled = false;
            UnityEngine.Profiling.Profiler.enableBinaryLog = false;
            UnityEngine.Profiling.Profiler.logFile = "";
        }

        /// <summary>Reads UI Toolkit's draw counters of the last repaint and keeps the frame with the most draw calls.</summary>
        void SampleDraws()
        {
            var root = UiRoot.Current;
            if (root == null)
            {
                uiDrawsError = "no UI attached";
                return;
            }
            var numbers = UiDrawStats.Read(root.Document.rootVisualElement?.panel, out var error);
            if (numbers == null)
            {
                uiDrawsError = error;
                return;
            }
            Debug.Log("PerfRecorder: UI draws: ranges " + numbers.DrawRanges + ", range calls " + numbers.DrawRangeCalls + ", immediate " + numbers.ImmediateDraws +
                      ", commands " + numbers.Commands + ", draw commands " + numbers.DrawCommands + ", material sets " + numbers.MaterialSets);
            if (uiDraws == null || numbers.DrawCalls > uiDraws.DrawCalls) uiDraws = numbers;
        }

        /// <summary>
        /// Every ActionEverySeconds of recording, changes the tool (to the floor tool) or opens Finanzas,
        /// in turn, and undoes it ActionUndoFrames later. The calls run inside UiRoot.WorkMarker, so their
        /// time is UI time.
        /// </summary>
        void Act()
        {
            var root = UiRoot.Current;
            if (root == null) return;
            if (undoAtFrame >= 0)
            {
                if (frames >= undoAtFrame) Undo();
                return;
            }
            if (recorded < nextActionAt || recorded > seconds - ActionEverySeconds) return;
            nextActionAt += ActionEverySeconds;
            using (UiRoot.WorkMarker.Auto())
            {
                if (nextIsWindow) root.Windows.Open(WindowKind.Finance);
                else root.BuildBar.Select(ToolIds.Floor);
            }
            undoIsWindow = nextIsWindow;
            actionKind = (byte)(nextIsWindow ? 2 : 0);
            nextIsWindow = !nextIsWindow;
            undoAtFrame = frames + ActionUndoFrames;
            actions++;
            MarkAction();
        }

        /// <summary>
        /// Before the recording, each action once (tool to the floor tool, back to the Lupa, Finanzas
        /// open, closed), so its first-time cost (JIT compiling, first style and text work) is not in
        /// the measured frames. The largest UI time of the change's frame and the three after it is
        /// kept per action (uiColdActionMs).
        /// </summary>
        void WarmUp()
        {
            var root = UiRoot.Current;
            if (root == null)
            {
                warmStep = ColdActions;
                return;
            }
            if (warmFrame == 0)
            {
                using (UiRoot.WorkMarker.Auto())
                {
                    switch (warmStep)
                    {
                        case 0: root.BuildBar.Select(ToolIds.Floor); break;
                        case 1: root.BuildBar.Select(ToolIds.Inspect); break;
                        case 2: root.Windows.Open(WindowKind.Finance); break;
                        default: root.Windows.Close(WindowKind.Finance); break;
                    }
                }
                warmFrame = 1;
                return;
            }
            float ui = 0;
            foreach (var recorder in uiRecorders) ui += recorder.LastValue * 1e-6f;
            coldMs[warmStep] = Math.Max(coldMs[warmStep], ui);
            if (++warmFrame <= 4) return;
            warmStep++;
            warmFrame = 0;
        }

        void Undo()
        {
            var root = UiRoot.Current;
            undoAtFrame = -1;
            if (root == null) return;
            using (UiRoot.WorkMarker.Auto())
            {
                if (undoIsWindow) root.Windows.Close(WindowKind.Finance);
                else root.BuildBar.Select(ToolIds.Inspect);
            }
            actionKind = (byte)(undoIsWindow ? 3 : 1);
            actions++;
            MarkAction();
            actionSpanOpen = false;
        }

        /// <summary>
        /// The frame just recorded did a change: it and the next ActionTrailFrames are action frames,
        /// and the span runs on until ActionTrailFrames after the undo.
        /// </summary>
        void MarkAction()
        {
            if (frames == 0) return;
            actionRaw[frames - 1] = true;
            actionKindRaw[frames - 1] = actionKind;
            actionSpanRaw[frames - 1] = true;
            actionFramesLeft = ActionTrailFrames;
            actionSpanLeft = ActionTrailFrames;
            actionSpanOpen = true;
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

        /// <summary>
        /// Turns the client off, waits BaselineSettleFrames (the counter read in a frame holds the
        /// frame before), records the main thread's GC.Alloc samples for BaselineSeconds and turns the
        /// client back on.
        /// </summary>
        void MeasureBaseline()
        {
            if (!baselineStarted)
            {
                baselineStarted = true;
                client.Disable();
                baselineComponents = client.Count;
                return;
            }
            if (baselineSettle < BaselineSettleFrames)
            {
                baselineSettle++;
                return;
            }
            if (baselineFrames < baselineRaw.Length) baselineRaw[baselineFrames++] = MainAllocations();
            baselineLeft -= Time.unscaledDeltaTime;
            if (baselineLeft > 0) return;
            client.Enable();
            baselineDone = true;
        }

        long MainAllocations() => mainAllocs.Valid && mainAllocs.Count > 0 ? mainAllocs.GetSample(0).Count : 0;

        void Record(RenderFrame frame)
        {
            var k = frames++;
            frameMs[k] = Time.unscaledDeltaTime * 1000f;
            float ui = 0;
            foreach (var recorder in uiRecorders) ui += recorder.LastValue * 1e-6f;
            uiRaw[k] = ui;
            markerDrawsRaw[k] = bootstrap.Markers.LastDrawCalls + bootstrap.PersonMarks.LastDrawCalls;
            if (actionFramesLeft > 0)
            {
                actionRaw[k] = true;
                actionKindRaw[k] = actionKind;
                actionFramesLeft--;
            }
            if (actionSpanOpen) actionSpanRaw[k] = true;
            else if (actionSpanLeft > 0)
            {
                actionSpanRaw[k] = true;
                actionSpanLeft--;
            }
            uploaded[k] = bootstrap.ChunkRenderer.UploadedThisFrame;
            allocatedRaw[k] = allocated.Valid ? allocated.LastValue : 0;
            mainAllocsRaw[k] = MainAllocations();
            drawCallsRaw[k] = drawCalls.Valid ? drawCalls.LastValue : 0;
            rendererDrawsRaw[k] = bootstrap.ChunkRenderer.LastDrawCalls + bootstrap.People.LastDrawCalls + bootstrap.Cars.LastDrawCalls +
                                  bootstrap.Effects.LastDrawCalls + bootstrap.Sky.LastDrawCalls + bootstrap.City.LastDrawCalls + bootstrap.Rain.LastDrawCalls;
            gcCollectRaw[k] = gcCollect.Valid ? gcCollect.LastValue : 0;
            gcCountRaw[k] = GC.CollectionCount(0);
            looksRaw[k] = bootstrap.People.LooksAppendedThisFrame;
            frameCountRaw[k] = Time.frameCount;
            publishedRaw[k] = frame.Sequence != lastSequence;
            // Engine events are raised in TowerBootstrap.Update, before this LateUpdate.
            eventRaw[k] = eventsSeen != eventsAtLastRecord;
            eventsAtLastRecord = eventsSeen;
            newEventTypeRaw[k] = newEventTypes != newEventTypesAtLastRecord;
            newEventTypesAtLastRecord = newEventTypes;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                var latest = timing[0];
                cpuFrameRaw[k] = (float)latest.cpuFrameTime;
                mainRaw[k] = (float)latest.cpuMainThreadFrameTime;
                renderRaw[k] = (float)latest.cpuRenderThreadFrameTime;
            }
            if (frame.Sequence != lastSequence)
            {
                lastSequence = frame.Sequence;
                stepMs[publishes] = frame.StepMsLast;
                publishMs[publishes] = frame.PublishMs;
                uiRefreshMs[publishes] = frame.UiRefreshMs;
                publishes++;
                var minute = frame.UiMinuteRefreshMs;
                if (!float.IsNaN(minute) && minute != lastUiMinute)
                {
                    lastUiMinute = minute;
                    uiMinuteMs[uiMinutes++] = minute;
                }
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
            var work = new float[count];
            var render = new float[count];
            var steady = new float[count];
            var rebuild = new float[count];
            var uiSteady = new float[count];
            var uiAction = new float[count];
            int steadyCount = 0, rebuildCount = 0, uiSteadyCount = 0, uiActionCount = 0;
            var markerDrawMax = 0;
            var report = new PerfReport();
            long drawMax = 0;
            var rendererDrawMax = 0;
            int over25 = 0, over16 = 0;
            long baselineMin = long.MaxValue, baselineMax = 0, baselineSum = 0;
            for (var b = 0; b < baselineFrames; b++)
            {
                baselineMin = Math.Min(baselineMin, baselineRaw[b]);
                baselineMax = Math.Max(baselineMax, baselineRaw[b]);
                baselineSum += baselineRaw[b];
            }
            var baselineMean = baselineFrames > 0 ? (double)baselineSum / baselineFrames : 0;
            long mainSum = 0;
            int mainFrames = 0, mainAbove = 0;
            var actionMax = new double[4];
            for (var j = 0; j < count; j++)
            {
                var duration = frameMs[j + 1];
                all[j] = duration;
                render[j] = renderRaw[j + delay];
                work[j] = Math.Max(mainRaw[j + delay], renderRaw[j + delay]);
                if (uploaded[j]) rebuild[rebuildCount++] = mainRaw[j + delay];
                else if (!actionSpanRaw[j]) steady[steadyCount++] = mainRaw[j + delay];
                if (actionRaw[j])
                {
                    uiAction[uiActionCount++] = uiRaw[j + 1];
                    actionMax[actionKindRaw[j]] = Math.Max(actionMax[actionKindRaw[j]], uiRaw[j + 1]);
                }
                else if (!actionSpanRaw[j] && !uploaded[j]) uiSteady[uiSteadyCount++] = uiRaw[j + 1];
                markerDrawMax = Math.Max(markerDrawMax, markerDrawsRaw[j]);
                drawMax = Math.Max(drawMax, drawCallsRaw[j + 1]);
                rendererDrawMax = Math.Max(rendererDrawMax, rendererDrawsRaw[j]);
                if (!uploaded[j] && !excludedFromAllocations[j] && !actionSpanRaw[j])
                {
                    Note(report.GcAllocBytesPerFrame, allocatedRaw[j + 1]);
                    var main = mainAllocsRaw[j + 1];
                    mainFrames++;
                    mainSum += main;
                    if (main > 0) report.MainGcAllocsPerFrame.FramesNonZero++;
                    if (main > report.MainGcAllocsPerFrame.Max) report.MainGcAllocsPerFrame.Max = main;
                    if (baselineFrames > 0 && main > baselineMax)
                    {
                        mainAbove++;
                        Debug.Log("PerfRecorder: frame " + j + " of " + frames + " above the baseline: " + main + " main-thread allocations (baseline max " + baselineMax +
                                  "), new frame " + publishedRaw[j] + ", event " + eventRaw[j] + ", looks " + looksRaw[j]);
                        // What else happened in that frame (the counter of entry j + 1 describes frame j).
                        if (gcCollectRaw[j + 1] > 0 || (j > 0 && gcCountRaw[j] != gcCountRaw[j - 1])) report.MainGcAllocsPerFrame.AboveBaselineWithCollection++;
                        if (publishedRaw[j]) report.MainGcAllocsPerFrame.AboveBaselineWithNewFrame++;
                        if (looksRaw[j]) report.MainGcAllocsPerFrame.AboveBaselineWithLookUpload++;
                        if (eventRaw[j]) report.MainGcAllocsPerFrame.AboveBaselineWithEvent++;
                        if (newEventTypeRaw[j]) report.MainGcAllocsPerFrame.AboveBaselineWithNewEventType++;
                        if (probe.RequestFrame >= 0 && frameCountRaw[j] >= probe.RequestFrame && probe.Done && frameCountRaw[j] <= probe.AnswerFrame) report.MainGcAllocsPerFrame.AboveBaselineDuringSave++;
                    }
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
            report.FrameWorkMs = PerfReport.SpreadOf(work, count);
            report.RenderThreadMs = PerfReport.SpreadOf(render, count);
            report.MainMs = PerfReport.SpreadOf(steady, steadyCount);
            report.RebuildFrameMainMs = PerfReport.TailOf(rebuild, rebuildCount);
            report.GpuMs = gpuFrames > 0 ? PerfReport.SpreadOf(gpuWindow, gpuFrames) : null;
            report.GpuFrames = gpuFrames;
            report.GpuPeople = gpuPeople;
            report.LoadSeconds = Math.Round(loadSeconds, 3);
            // The profiler counter reads 0 in a player with no profiler connected: not measured.
            report.DrawCalls = drawMax > 0 ? new PerfReport.Maximum { Max = drawMax } : null;
            report.RendererDrawCalls.Max = rendererDrawMax;
            var mainMean = mainFrames > 0 ? (double)mainSum / mainFrames : 0;
            report.MainGcAllocsPerFrame.Mean = Math.Round(mainMean, 4);
            if (baselineFrames > 0)
            {
                report.MainGcAllocsBaseline = new PerfReport.Baseline
                {
                    Frames = baselineFrames,
                    Components = baselineComponents,
                    Min = baselineMin,
                    Max = baselineMax,
                    Mean = Math.Round(baselineMean, 4),
                };
                report.MainGcAllocsPerFrame.FramesAboveBaseline = mainAbove;
                report.MainGcAllocsPerFrame.MeanAboveBaseline = Math.Round(mainMean - baselineMean, 4);
            }
            report.SimStepsPerSecond = recorded > 0 ? Math.Round((frame.Step - firstStep) / recorded, 2) : 0;
            report.GcCollections = GC.CollectionCount(0) - startCollections;
            report.GcFramesOver25Ms = over25;
            report.GcFramesOver16_7MsPerMinute = recorded > 0 ? Math.Round(over16 / (recorded / 60.0), 3) : 0;
            var stepSpread = PerfReport.SpreadOf(stepMs, publishes);
            report.StepMs = stepSpread;
            report.PublishMs = PerfReport.SpreadOf(publishMs, publishes);
            report.UiRefreshMs = PerfReport.SpreadOf(uiRefreshMs, publishes);
            report.UiMinuteRefreshMs = PerfReport.TailOf(uiMinuteMs, uiMinutes);
            report.Publishes = publishes;
            report.UiMarkers = uiMarkersFound.ToArray();
            report.UiMs = uiRecorders.Length > 0 ? PerfReport.SpreadOf(uiSteady, uiSteadyCount) : null;
            report.UiActionMs = uiRecorders.Length > 0 && uiActionCount > 0 ? PerfReport.SpreadOf(uiAction, uiActionCount) : null;
            report.UiActionFrames = uiActionCount;
            if (uiActionCount > 0)
            {
                report.UiActionMaxMs = new PerfReport.ColdActions
                {
                    ToolChange = Math.Round(actionMax[0], 4),
                    ToolBack = Math.Round(actionMax[1], 4),
                    WindowOpen = Math.Round(actionMax[2], 4),
                    WindowClose = Math.Round(actionMax[3], 4),
                };
            }
            report.UiActions = actions;
            if (uiActions && warmStep >= ColdActions && UiRoot.Current != null)
            {
                report.UiColdActionMs = new PerfReport.ColdActions
                {
                    ToolChange = Math.Round(coldMs[0], 4),
                    ToolBack = Math.Round(coldMs[1], 4),
                    WindowOpen = Math.Round(coldMs[2], 4),
                    WindowClose = Math.Round(coldMs[3], 4),
                };
            }
            report.UiAttached = UiRoot.Current != null;
            report.MarkerDrawCalls.Max = markerDrawMax;
            if (uiDraws != null)
            {
                report.UiDrawCalls = new PerfReport.UiDraws
                {
                    DrawCalls = uiDraws.DrawCalls,
                    DrawRanges = uiDraws.DrawRanges,
                    DrawRangeCalls = uiDraws.DrawRangeCalls,
                    ImmediateDraws = uiDraws.ImmediateDraws,
                    Commands = uiDraws.Commands,
                    DrawCommands = uiDraws.DrawCommands,
                    MaterialSets = uiDraws.MaterialSets,
                };
            }
            report.UiDrawCallsError = uiDraws == null ? uiDrawsError : null;
            if (profileLog != null) report.ProfileLog = profileLog + ".raw";
            report.LagSteps.Max = lagMax;
            var allocSteps = frame.AllocSteps - allocStepsStart;
            if (allocSteps > 0)
            {
                var engineBytes = frame.EngineAllocBytes - engineAllocStart;
                report.SimThreadHeapGrowth = new PerfReport.HeapGrowth
                {
                    Steps = allocSteps,
                    EngineBytesPerStep = Math.Round((double)engineBytes / allocSteps),
                    ClientBytesPerStep = Math.Round((double)(frame.SimAllocBytes - simAllocStart - engineBytes) / allocSteps),
                    RefreshBytesPerStep = Math.Round((double)(frame.RefreshAllocBytes - refreshAllocStart) / allocSteps),
                    PublishBytesPerStep = Math.Round((double)(frame.PublishAllocBytes - publishAllocStart) / allocSteps),
                };
            }
            if (probe.Done)
            {
                report.Save = new PerfReport.SaveNumbers
                {
                    CloneMs = Measured(probe.Timings.CloneMs),
                    GzipMs = Measured(probe.Timings.GzipMs),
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

        /// <summary>NaN (a probe step that failed) is written as null: not measured.</summary>
        static double? Measured(double milliseconds) => double.IsNaN(milliseconds) ? (double?)null : Math.Round(milliseconds, 3);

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

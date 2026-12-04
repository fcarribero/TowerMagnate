using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// What a build tool shows at the pointer: the hover ghost, or the run, shaft or unit being
    /// dragged. Written in place by BuildInput, so reading it allocates nothing.
    /// </summary>
    public sealed class BuildPreview
    {
        /// <summary>Something is shown: the pointer is on the tower with a build tool.</summary>
        public bool Visible;
        /// <summary>A floor, lobby or shaft drag is in progress (else this is the hover ghost).</summary>
        public bool Dragging;
        /// <summary>The cells the command would cover: a lobby covers its height, a shaft its levels.</summary>
        public CellRect Footprint;
        /// <summary>The placement check finds no problem (green ghost).</summary>
        public bool Ok;
        /// <summary>The engine's error code the check predicts; null when Ok.</summary>
        public string? Error;
        /// <summary>What the engine would charge: new cells only for a floor or lobby run, the shaft with its first car.</summary>
        public double Cost;
        /// <summary>A shaft: the levels it would serve, level 0 not counted (the "{n} pisos" label). 0 for other tools.</summary>
        public int Levels;
        /// <summary>Stairs: the ghost frame spans the level above too (STAIRS_FRAME_FLOORS of placementPreview.ts).</summary>
        public bool TwoLevels;
    }

    /// <summary>
    /// Port of the web's bindBuildInput.ts as a plain state machine with no timers: turns presses,
    /// drags and releases on the tower into build commands for one tool.
    /// <para>
    /// Floor and lobby: press, drag along the level, release sends one run. Elevators: press on one
    /// end level, drag to the other, release sends the shaft; an express shaft's ends go to the
    /// nearest express stops. Stairs and escalators: a press builds one. Unit tools: a press builds
    /// one, and holding and dragging along the level builds more units exactly adjacent on the
    /// unit-width grid from the first, skipped slots in order; each one goes out after the result of
    /// the one before (the web's pacing for the server limit is dropped), and the run stops at the
    /// first slot the check shows red or the engine refuses. The commands of one gesture share a batch
    /// id, build-run-&lt;n&gt;. Cancel drops a drag and stops a run; units already built stay.
    /// </para>
    /// The Manito is ShaftGrab and the Topadora DemolishInput; with those tools and the Lupa this sends nothing.
    /// </summary>
    public sealed class BuildInput : IToolInput
    {
        readonly Func<Command, string?> check;
        readonly Func<int> lobbyHeight;
        readonly Func<Command, double>? cost;
        readonly Func<int, int>? lobbyHeightAt;
        readonly int shaftType;
        readonly int unitWidth;
        readonly int unitFloors;
        readonly bool repeats;

        // Commands handed to the check and the cost on every preview, written over each time.
        readonly BuildFloorCommand floorScratch = new BuildFloorCommand();
        readonly BuildLobbyCommand lobbyScratch = new BuildLobbyCommand();
        readonly BuildUnitCommand unitScratch = new BuildUnitCommand();
        readonly BuildTransportCommand transportScratch = new BuildTransportCommand();
        readonly BuildShaftCommand shaftScratch = new BuildShaftCommand();

        int batches;

        bool hovering;
        int hoverX;
        int hoverLevel;

        bool dragging;
        int pressX;
        int pressLevel;
        int currentX;
        int currentLevel;

        // The held unit run: 0 when there is none. The slots built so far count from the pressed one.
        int runId;
        int runs;
        string runBatch = "";
        bool runHeld;
        bool runStopped;
        bool runAwaiting;
        int runPressX;
        int runLevel;
        int builtMin;
        int builtMax;
        readonly List<int> pending = new List<int>();
        int pendingHead;

        /// <summary>The run each sent command belongs to (0 for none), in send order, to match the results.</summary>
        readonly Queue<int> sentRuns = new Queue<int>();

        /// <param name="toolId">The tool: a unit type of the catalog, or a fixed tool (which sends nothing).</param>
        /// <param name="check">The placement check of the current frame: PlacementCheck.Check with PlacementInput.From(frame).</param>
        /// <param name="lobbyHeight">The height chosen in the detail box, 1 to 3, read when a lobby command is built.</param>
        /// <param name="cost">What the engine would charge (PlacementCheck.Cost); without it the preview cost is the catalog price of a unit or a shaft, 0 for a run.</param>
        /// <param name="lobbyHeightAt">Takes a level number (not a dense index) and gives the height of the lobby whose base is on that level, 0 when there is none; for example level => layout.LobbyHeights[WorldMap.LevelIndex(level)]. A height above 0 wins over the detail box, as lobbyHeightAt in the web.</param>
        public BuildInput(string toolId, Func<Command, string?> check, Func<int> lobbyHeight, Func<Command, double>? cost = null, Func<int, int>? lobbyHeightAt = null)
        {
            ToolId = toolId ?? throw new ArgumentNullException(nameof(toolId));
            this.check = check ?? throw new ArgumentNullException(nameof(check));
            this.lobbyHeight = lobbyHeight ?? throw new ArgumentNullException(nameof(lobbyHeight));
            this.cost = cost;
            this.lobbyHeightAt = lobbyHeightAt;
            Mode = BuildPlan.ModeOf(toolId);
            shaftType = BuildPlan.ShaftTypeOfTool(toolId);
            unitWidth = BuildPlan.WidthOf(toolId);
            unitFloors = BuildPlan.FloorsOf(toolId);
            repeats = BuildPlan.RepeatsOnDrag(toolId);
            if (Mode == BuildMode.Click)
            {
                unitScratch.UnitType = toolId;
                transportScratch.TransportType = toolId;
            }
            if (shaftType >= 0) shaftScratch.ShaftType = Units.ShaftTypes[shaftType];
        }

        public string ToolId { get; }
        public BuildMode Mode { get; }

        public BuildPreview Preview { get; } = new BuildPreview();

        /// <summary>A command to send, with the batch id of its gesture.</summary>
        public event Action<Command, string>? Send;

        public bool Active => dragging || runId != 0;

        public void Press(CellPoint at)
        {
            if (at.Level == 0) return;
            SetHover(at);
            var x = at.Column;
            switch (Mode)
            {
                case BuildMode.Drag:
                case BuildMode.Shaft:
                    dragging = true;
                    pressX = currentX = x;
                    pressLevel = currentLevel = at.Level;
                    ShowDrag();
                    break;
                case BuildMode.Click:
                    if (repeats)
                    {
                        PressUnit(x, at.Level);
                    }
                    else
                    {
                        var command = BuildPlan.CommandForClick(ToolId, x, at.Level);
                        if (command != null) Emit(command, NextBatch(), 0);
                    }
                    break;
            }
        }

        public void Move(CellPoint at)
        {
            if (at.Level == 0) return;
            var changed = !hovering || at.Column != hoverX || at.Level != hoverLevel;
            SetHover(at);
            ExtendRun(at);
            if (dragging)
            {
                if (at.Column == currentX && at.Level == currentLevel) return;
                currentX = at.Column;
                currentLevel = at.Level;
                ShowDrag();
                return;
            }
            if (changed) ShowHover();
        }

        public void Release(CellPoint at)
        {
            if (dragging)
            {
                var releaseX = at.Level == 0 ? currentX : at.Column;
                var releaseLevel = at.Level == 0 ? currentLevel : at.Level;
                dragging = false;
                Command? command = Mode == BuildMode.Shaft
                    ? BuildPlan.CommandForShaftDrag(ToolId, pressX, pressLevel, releaseLevel)
                    : BuildPlan.CommandForDrag(ToolId, LobbyHeightFor(pressLevel), pressX, pressLevel, releaseX);
                if (command != null) Emit(command, NextBatch(), 0);
                if (at.Level != 0) SetHover(at);
                ShowHover();
                return;
            }
            if (runId != 0)
            {
                ExtendRun(at);
                runHeld = false;
                EndRunIfDone();
            }
        }

        public void Cancel()
        {
            dragging = false;
            StopRun();
            ShowHover();
        }

        /// <summary>The pointer left the tower: no hover ghost until it comes back.</summary>
        public void Leave()
        {
            hovering = false;
            if (!dragging) ShowHover();
        }

        /// <summary>Works the preview out again, for a new frame whose layout or cash changed.</summary>
        public void Refresh()
        {
            if (dragging) ShowDrag();
            else ShowHover();
        }

        public void OnResult(CommandResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (sentRuns.Count == 0) return;
            var id = sentRuns.Dequeue();
            if (id == 0 || id != runId || !runAwaiting) return;
            runAwaiting = false;
            if (!result.Ok)
            {
                runStopped = true;
                ClearPending();
            }
            Pump();
            EndRunIfDone();
        }

        // ---- The held unit run ----

        void PressUnit(int x, int level)
        {
            var command = BuildPlan.CommandForClick(ToolId, x, level);
            if (command == null) return;
            StopRun();
            runId = ++runs;
            runBatch = NextBatch();
            runHeld = true;
            runStopped = false;
            runPressX = x;
            runLevel = level;
            builtMin = builtMax = 0;
            // The press goes out as a click, without the check: the engine answers it.
            runAwaiting = true;
            Emit(command, runBatch, runId);
        }

        void ExtendRun(CellPoint at)
        {
            if (runId == 0 || !runHeld || runStopped || at.Level != runLevel) return;
            var x = at.Column;
            var before = pending.Count;
            BuildPlan.AdjacentSlots(runPressX, x, unitWidth, builtMin, builtMax, pending);
            if (pending.Count == before) return;
            var target = BuildPlan.SlotIndex(runPressX, x, unitWidth);
            builtMin = Math.Min(builtMin, target);
            builtMax = Math.Max(builtMax, target);
            Pump();
        }

        /// <summary>Sends the next waiting slot when no result is outstanding, stopping at the first one the check shows red.</summary>
        void Pump()
        {
            if (runId == 0 || runStopped || runAwaiting || pendingHead >= pending.Count) return;
            var x = pending[pendingHead++];
            if (pendingHead >= pending.Count) ClearPending();
            unitScratch.X = x;
            unitScratch.Level = runLevel;
            if (check(unitScratch) != null)
            {
                runStopped = true;
                ClearPending();
                return;
            }
            runAwaiting = true;
            Emit(new BuildUnitCommand { UnitType = ToolId, X = x, Level = runLevel }, runBatch, runId);
        }

        void EndRunIfDone()
        {
            if (runId != 0 && !runHeld && !runAwaiting && (runStopped || pendingHead >= pending.Count)) StopRun();
        }

        void StopRun()
        {
            runId = 0;
            runHeld = false;
            runStopped = true;
            runAwaiting = false;
            ClearPending();
        }

        void ClearPending()
        {
            pending.Clear();
            pendingHead = 0;
        }

        // ---- Sending ----

        string NextBatch() => "build-run-" + (++batches);

        void Emit(Command command, string batch, int run)
        {
            sentRuns.Enqueue(run);
            Send?.Invoke(command, batch);
        }

        int LobbyHeightFor(int level)
        {
            var existing = lobbyHeightAt?.Invoke(level) ?? 0;
            return existing > 0 ? existing : lobbyHeight();
        }

        // ---- The preview ----

        void SetHover(CellPoint at)
        {
            hovering = true;
            hoverX = at.Column;
            hoverLevel = at.Level;
        }

        void ShowDrag()
        {
            var preview = Preview;
            preview.Visible = true;
            preview.Dragging = true;
            preview.TwoLevels = false;
            if (Mode == BuildMode.Shaft)
            {
                var span = BuildPlan.ShaftDragSpan(shaftType, pressLevel, currentLevel);
                ShowShaft(pressX, span);
                return;
            }
            ShowRun(Math.Min(pressX, currentX), Math.Max(pressX, currentX), pressLevel);
        }

        void ShowHover()
        {
            var preview = Preview;
            preview.Dragging = false;
            preview.TwoLevels = false;
            if (!hovering)
            {
                preview.Visible = false;
                return;
            }
            switch (Mode)
            {
                case BuildMode.Drag:
                    preview.Visible = true;
                    ShowRun(hoverX, hoverX, hoverLevel);
                    break;
                case BuildMode.Shaft:
                    preview.Visible = true;
                    ShowShaft(hoverX, BuildPlan.ShaftDragSpan(shaftType, hoverLevel, hoverLevel));
                    break;
                case BuildMode.Click:
                    preview.Visible = true;
                    ShowUnit(hoverX, hoverLevel);
                    break;
                default:
                    preview.Visible = false;
                    break;
            }
        }

        void ShowRun(int x0, int x1, int level)
        {
            Command command;
            var floors = 1;
            if (ToolId == ToolIds.Lobby)
            {
                var height = LobbyHeightFor(level);
                lobbyScratch.Level = level;
                lobbyScratch.X0 = x0;
                lobbyScratch.X1 = x1;
                lobbyScratch.Height = height;
                command = lobbyScratch;
                floors = height;
            }
            else
            {
                floorScratch.Level = level;
                floorScratch.X0 = x0;
                floorScratch.X1 = x1;
                command = floorScratch;
            }
            Fill(new CellRect(x0, level, x1 - x0 + 1, floors), check(command), cost?.Invoke(command) ?? 0, 0);
        }

        void ShowShaft(int x, ShaftSpan span)
        {
            var max = BuildPlan.ShaftMaxFloors(shaftType);
            string? error = max > 0 && span.Floors > max ? ErrorCodes.ShaftTooTall : null;
            shaftScratch.X = x;
            shaftScratch.Bottom = span.Bottom;
            shaftScratch.Top = span.Top;
            error ??= check(shaftScratch);
            var price = cost?.Invoke(shaftScratch) ?? BuildPlan.ShaftCost(shaftType);
            Fill(new CellRect(x, span.Bottom, BuildPlan.ShaftWidth(shaftType), span.Floors), error, price, span.Floors);
        }

        void ShowUnit(int x, int level)
        {
            Command command;
            if (BuildPlan.IsTransportTool(ToolId))
            {
                transportScratch.X = x;
                transportScratch.Level = level;
                command = transportScratch;
            }
            else
            {
                unitScratch.X = x;
                unitScratch.Level = level;
                command = unitScratch;
            }
            Fill(new CellRect(x, level, unitWidth, unitFloors), check(command), cost?.Invoke(command) ?? BuildPlan.BuildPrice(ToolId), 0);
            Preview.TwoLevels = ToolId == "stairs";
        }

        void Fill(CellRect footprint, string? error, double price, int levels)
        {
            var preview = Preview;
            preview.Footprint = footprint;
            preview.Ok = error == null;
            preview.Error = error;
            preview.Cost = price;
            preview.Levels = levels;
        }
    }
}

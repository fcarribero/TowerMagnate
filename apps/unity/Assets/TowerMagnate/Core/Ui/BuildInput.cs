using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One cell block of a zone drag: a floor row or a unit's footprint, green when it would be built.</summary>
    public readonly struct BuildSlot : IEquatable<BuildSlot>
    {
        public readonly CellRect Rect;
        public readonly bool Ok;

        public BuildSlot(CellRect rect, bool ok)
        {
            Rect = rect;
            Ok = ok;
        }

        public bool Equals(BuildSlot other) => Rect.Equals(other.Rect) && Ok == other.Ok;

        public override bool Equals(object? obj) => obj is BuildSlot other && Equals(other);

        public override int GetHashCode() => Rect.GetHashCode() * 2 + (Ok ? 1 : 0);
    }

    /// <summary>
    /// What a build tool shows at the pointer: the hover ghost, or the run, zone or shaft being
    /// dragged. Written in place by BuildInput, so reading it allocates nothing.
    /// </summary>
    public sealed class BuildPreview
    {
        /// <summary>Something is shown: the pointer is on the tower with a build tool.</summary>
        public bool Visible;
        /// <summary>A floor, lobby, unit or shaft drag is in progress (else this is the hover ghost).</summary>
        public bool Dragging;
        /// <summary>The cells the command would cover: a lobby covers its height, a shaft its levels. For a zone, the box around its slots.</summary>
        public CellRect Footprint;
        /// <summary>The placement check finds no problem (green ghost). For a zone: at least one slot is green.</summary>
        public bool Ok;
        /// <summary>The engine's error code the check predicts; null when Ok.</summary>
        public string? Error;
        /// <summary>What the engine would charge: new cells only for a floor or lobby run, the shaft with its first car, the green slots of a zone.</summary>
        public double Cost;
        /// <summary>A shaft: the levels it would serve, level 0 not counted (the "{n} pisos" label). 0 for other tools.</summary>
        public int Levels;
        /// <summary>Stairs: the ghost frame spans the level above too (STAIRS_FRAME_FLOORS of placementPreview.ts).</summary>
        public bool TwoLevels;
        /// <summary>A zone drag's slots, each green or red, in the order they are sent; empty for a single ghost.</summary>
        public readonly List<BuildSlot> Slots = new List<BuildSlot>();
        /// <summary>Goes up every time the preview is worked out, so a drawer can tell it may have changed.</summary>
        public int Version;
    }

    /// <summary>
    /// Port of the web's bindBuildInput.ts as a plain state machine with no timers: turns presses,
    /// drags and releases on the tower into build commands for one tool.
    /// <para>
    /// Lobby: press, drag along the level, release sends one run. Floor: press and drag a box over
    /// any levels; each level of the box is a row, and the release sends one run per green row,
    /// rows nearest the ground first, so each row stands on the one sent before it. Unit tools: press
    /// and drag a box; it is cut into unit-sized slots on the unit-width grid from the pressed cell,
    /// each checked on its own, and the release sends one unit per green slot. Elevators: press on one
    /// end level, drag to the other, release sends the shaft; an express shaft's ends go to the
    /// nearest express stops. Stairs and escalators: a press builds one.
    /// </para>
    /// <para>
    /// A box of one slot is sent even when it shows red, so the engine's refusal explains why; a box
    /// with no green slot sends its first one for the same reason. The commands of one gesture share
    /// a batch id, build-run-&lt;n&gt;, announced by BatchStarted with their count before they go out.
    /// Cancel drops a drag. A zone holds at most MaxSlots slots.
    /// </para>
    /// The Manito is ShaftGrab and the Topadora DemolishInput; with those tools and the Lupa this sends nothing.
    /// </summary>
    public sealed class BuildInput : IToolInput
    {
        /// <summary>The most slots a zone drag holds; slots past it are not shown or sent.</summary>
        public const int MaxSlots = 200;

        readonly Func<Command, string?> check;
        readonly Func<int> lobbyHeight;
        readonly Func<Command, double>? cost;
        readonly Func<int, int>? lobbyHeightAt;
        readonly Func<double>? money;
        readonly int shaftType;
        readonly int unitWidth;
        readonly int unitFloors;
        readonly bool zone;

        // Commands handed to the check and the cost on every preview, written over each time.
        readonly BuildFloorCommand floorScratch = new BuildFloorCommand();
        readonly BuildLobbyCommand lobbyScratch = new BuildLobbyCommand();
        readonly BuildUnitCommand unitScratch = new BuildUnitCommand();
        readonly BuildTransportCommand transportScratch = new BuildTransportCommand();
        readonly BuildShaftCommand shaftScratch = new BuildShaftCommand();

        readonly List<Command> outgoing = new List<Command>();

        int batches;

        bool hovering;
        int hoverX;
        int hoverLevel;

        bool dragging;
        int pressX;
        int pressLevel;
        int currentX;
        int currentLevel;

        /// <param name="toolId">The tool: a unit type of the catalog, or a fixed tool (which sends nothing).</param>
        /// <param name="check">The placement check of the current frame: PlacementCheck.Check with PlacementInput.From(frame).</param>
        /// <param name="lobbyHeight">The height chosen in the detail box, 1 to 3, read when a lobby command is built.</param>
        /// <param name="cost">What the engine would charge (PlacementCheck.Cost); without it the preview cost is the catalog price of a unit or a shaft, 0 for a run.</param>
        /// <param name="lobbyHeightAt">Takes a level number (not a dense index) and gives the height of the lobby whose base is on that level, 0 when there is none; for example level => layout.LobbyHeights[WorldMap.LevelIndex(level)]. A height above 0 wins over the detail box, as lobbyHeightAt in the web.</param>
        /// <param name="money">The cash on hand; a zone's slots turn red once their running cost passes it. Without it there is no such limit.</param>
        public BuildInput(string toolId, Func<Command, string?> check, Func<int> lobbyHeight, Func<Command, double>? cost = null,
            Func<int, int>? lobbyHeightAt = null, Func<double>? money = null)
        {
            ToolId = toolId ?? throw new ArgumentNullException(nameof(toolId));
            this.check = check ?? throw new ArgumentNullException(nameof(check));
            this.lobbyHeight = lobbyHeight ?? throw new ArgumentNullException(nameof(lobbyHeight));
            this.cost = cost;
            this.lobbyHeightAt = lobbyHeightAt;
            this.money = money;
            Mode = BuildPlan.ModeOf(toolId);
            shaftType = BuildPlan.ShaftTypeOfTool(toolId);
            unitWidth = BuildPlan.WidthOf(toolId);
            unitFloors = Math.Max(1, BuildPlan.FloorsOf(toolId));
            zone = toolId == ToolIds.Floor || BuildPlan.RepeatsOnDrag(toolId);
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

        /// <summary>A gesture's batch id and how many commands it sends, raised before the first Send of the batch.</summary>
        public event Action<string, int>? BatchStarted;

        public bool Active => dragging;

        public void Press(CellPoint at)
        {
            if (at.Level == 0) return;
            SetHover(at);
            var x = at.Column;
            if (Mode == BuildMode.Drag || Mode == BuildMode.Shaft || zone)
            {
                dragging = true;
                pressX = currentX = x;
                pressLevel = currentLevel = at.Level;
                ShowDrag();
                return;
            }
            if (Mode == BuildMode.Click)
            {
                var command = BuildPlan.CommandForClick(ToolId, x, at.Level);
                if (command == null) return;
                outgoing.Clear();
                outgoing.Add(command);
                SendOutgoing();
            }
        }

        public void Move(CellPoint at)
        {
            if (at.Level == 0) return;
            var changed = !hovering || at.Column != hoverX || at.Level != hoverLevel;
            SetHover(at);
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
            if (!dragging) return;
            if (at.Level != 0)
            {
                currentX = at.Column;
                currentLevel = at.Level;
            }
            outgoing.Clear();
            if (Mode == BuildMode.Shaft)
            {
                var shaft = BuildPlan.CommandForShaftDrag(ToolId, pressX, pressLevel, currentLevel);
                if (shaft != null) outgoing.Add(shaft);
            }
            else if (zone)
            {
                ShowDrag();
                CollectZone();
            }
            else
            {
                var run = BuildPlan.CommandForDrag(ToolId, LobbyHeightFor(pressLevel), pressX, pressLevel, currentX);
                if (run != null) outgoing.Add(run);
            }
            dragging = false;
            SendOutgoing();
            if (at.Level != 0) SetHover(at);
            ShowHover();
        }

        public void Cancel()
        {
            dragging = false;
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

        /// <summary>Nothing waits on a result: a gesture's commands all go out on release.</summary>
        public void OnResult(CommandResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
        }

        // ---- Sending ----

        /// <summary>The green slots of the zone as commands; the first slot alone when none is green or there is only one.</summary>
        void CollectZone()
        {
            var slots = Preview.Slots;
            if (slots.Count == 0) return;
            for (var i = 0; i < slots.Count; i++)
            {
                if (slots[i].Ok) outgoing.Add(CommandOf(slots[i].Rect));
            }
            if (outgoing.Count == 0 || slots.Count == 1)
            {
                outgoing.Clear();
                outgoing.Add(CommandOf(slots[0].Rect));
            }
        }

        Command CommandOf(CellRect rect)
        {
            if (ToolId == ToolIds.Floor) return new BuildFloorCommand { Level = rect.Level, X0 = rect.X, X1 = rect.X + rect.Width - 1 };
            return new BuildUnitCommand { UnitType = ToolId, X = rect.X, Level = rect.Level };
        }

        void SendOutgoing()
        {
            if (outgoing.Count == 0) return;
            var batch = "build-run-" + (++batches);
            BatchStarted?.Invoke(batch, outgoing.Count);
            for (var i = 0; i < outgoing.Count; i++) Send?.Invoke(outgoing[i], batch);
            outgoing.Clear();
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
            preview.Slots.Clear();
            if (Mode == BuildMode.Shaft)
            {
                var span = BuildPlan.ShaftDragSpan(shaftType, pressLevel, currentLevel);
                ShowShaft(pressX, span);
                return;
            }
            if (ToolId == ToolIds.Floor)
            {
                ShowFloorZone();
                return;
            }
            if (zone)
            {
                ShowUnitZone();
                return;
            }
            ShowRun(Math.Min(pressX, currentX), Math.Max(pressX, currentX), pressLevel);
        }

        void ShowHover()
        {
            var preview = Preview;
            preview.Dragging = false;
            preview.TwoLevels = false;
            preview.Slots.Clear();
            preview.Version++;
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

        /// <summary>
        /// One floor row per level of the box. Rows go out from the ground (levels above it upward,
        /// basements downward), and a row the check finds unsupported is green when the row sent just
        /// before it, the one under it (over it for a basement), is green: that row will hold it up.
        /// </summary>
        void ShowFloorZone()
        {
            var x0 = Math.Min(pressX, currentX);
            var x1 = Math.Max(pressX, currentX);
            var low = Math.Min(WorldMap.LevelIndex(pressLevel), WorldMap.LevelIndex(currentLevel));
            var high = Math.Max(WorldMap.LevelIndex(pressLevel), WorldMap.LevelIndex(currentLevel));
            var firstUp = WorldMap.LevelIndex(1);
            var spent = 0.0;
            string? firstError = null;
            var previousOk = false;
            for (var index = Math.Max(low, firstUp); index <= high; index++)
            {
                previousOk = FloorRow(WorldMap.LevelOfIndex(index), x0, x1, previousOk, ref spent, ref firstError);
            }
            previousOk = false;
            for (var index = Math.Min(high, firstUp - 1); index >= low; index--)
            {
                previousOk = FloorRow(WorldMap.LevelOfIndex(index), x0, x1, previousOk, ref spent, ref firstError);
            }
            FillZone(new CellRect(x0, WorldMap.LevelOfIndex(low), x1 - x0 + 1, high - low + 1), spent, firstError);
        }

        bool FloorRow(int level, int x0, int x1, bool heldUp, ref double spent, ref string? firstError)
        {
            if (Preview.Slots.Count >= MaxSlots) return false;
            floorScratch.Level = level;
            floorScratch.X0 = x0;
            floorScratch.X1 = x1;
            var error = check(floorScratch);
            if (error == ErrorCodes.NoSupport && heldUp) error = null;
            var ok = Afford(error, cost?.Invoke(floorScratch) ?? 0, ref spent, ref firstError);
            Preview.Slots.Add(new BuildSlot(new CellRect(x0, level, x1 - x0 + 1, 1), ok));
            return ok;
        }

        /// <summary>
        /// The box cut into unit-sized slots on the grid that starts at the pressed cell: rows of the
        /// unit's height from the pressed level toward the pointer, and in each row slots of the
        /// unit's width from the pressed column toward the pointer.
        /// </summary>
        void ShowUnitZone()
        {
            var columns = BuildPlan.SlotIndex(pressX, currentX, unitWidth);
            var pressIndex = WorldMap.LevelIndex(pressLevel);
            var rows = (int)Math.Floor((WorldMap.LevelIndex(currentLevel) - pressIndex) / (double)unitFloors);
            var columnStep = columns < 0 ? -1 : 1;
            var rowStep = rows < 0 ? -1 : 1;
            var spent = 0.0;
            string? firstError = null;
            var minX = int.MaxValue;
            var maxX = int.MinValue;
            var minIndex = int.MaxValue;
            var maxIndex = int.MinValue;
            for (var row = 0; row != rows + rowStep && Preview.Slots.Count < MaxSlots; row += rowStep)
            {
                var index = pressIndex + row * unitFloors;
                if (index < 0 || index > WorldMap.LevelIndex(WorldMap.HighestLevel)) break;
                var level = WorldMap.LevelOfIndex(index);
                for (var column = 0; column != columns + columnStep && Preview.Slots.Count < MaxSlots; column += columnStep)
                {
                    var x = pressX + column * unitWidth;
                    unitScratch.X = x;
                    unitScratch.Level = level;
                    var ok = Afford(check(unitScratch), cost?.Invoke(unitScratch) ?? BuildPlan.BuildPrice(ToolId), ref spent, ref firstError);
                    Preview.Slots.Add(new BuildSlot(new CellRect(x, level, unitWidth, unitFloors), ok));
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x + unitWidth);
                    minIndex = Math.Min(minIndex, index);
                    maxIndex = Math.Max(maxIndex, index + unitFloors);
                }
            }
            var box = Preview.Slots.Count == 0
                ? new CellRect(pressX, pressLevel, unitWidth, unitFloors)
                : new CellRect(minX, WorldMap.LevelOfIndex(minIndex), maxX - minX, maxIndex - minIndex);
            FillZone(box, spent, firstError);
        }

        /// <summary>True when the slot is green: no error, and its price still fits in the cash after the green slots before it.</summary>
        bool Afford(string? error, double price, ref double spent, ref string? firstError)
        {
            if (error == null && money != null && spent + price > money()) error = ErrorCodes.InsufficientFunds;
            if (error != null)
            {
                firstError ??= error;
                return false;
            }
            spent += price;
            return true;
        }

        void FillZone(CellRect box, double spent, string? firstError)
        {
            var anyOk = false;
            var slots = Preview.Slots;
            for (var i = 0; i < slots.Count && !anyOk; i++) anyOk = slots[i].Ok;
            Fill(box, anyOk ? null : firstError ?? ErrorCodes.NothingToBuild, spent, 0);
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
            preview.Version++;
        }
    }
}

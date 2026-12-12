using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The pointer on the tower for the current tool. Once a frame it reads the mouse (or the shot's
    /// pointer and drag), turns the pointer into a cell of the tower front and feeds the tool's state
    /// machine: BuildInput for the build tools, DemolishInput for the Topadora, ShaftGrab for the
    /// Manito, and the Lupa's own click. Their commands go out through UiCommands, each with its
    /// floating amount's anchor, and their results come back to the machine that sent them. The
    /// Topadora's questions open as confirm dialogs.
    /// <para>
    /// The left button presses, drags and releases, and only a press over the tower view counts; a
    /// drag that began there keeps going over the UI. The right button drops the gesture in progress,
    /// as the web's contextmenu does: with a build tool or the Manito it also goes back to the Lupa
    /// (the web's onCancelTool), with the Topadora the tool stays. Esc drops the gesture and keeps the
    /// tool (CancelGesture, the Esc chain's first step).
    /// </para>
    /// <para>
    /// The cell under the pointer is read from TowerCamera.ScreenToFront for the column and the level,
    /// the same z = 0 plane TryPick meets: TryPick goes through Camera.ScreenPointToRay, which does
    /// not follow TowerCamera.RenderSize, so it misses in shots and tests that draw into textures.
    /// </para>
    /// <para>
    /// A new frame works the preview out again: the Topadora on every frame (cars move under a still
    /// pointer), a build tool when the layout, the money or the status changed. A new tower makes new
    /// state machines, so a result lost with the old tower cannot hold up the next demolition.
    /// </para>
    /// <para>
    /// With the Lupa, the name of what is under a still pointer shows in the tooltip after 0.5 s:
    /// the unit's or site's type, the transport's, the lobby, the floor or the ruins. People have
    /// their own windows and no name tooltip. The name is worked out with the Lupa's frame, so a
    /// steady pointer picks nothing.
    /// </para>
    /// </summary>
    public sealed class ToolInput
    {
        /// <summary>A Lupa press and release further apart than this, in UI pixels, is a drag, not a click (CLICK_MOVE_LIMIT).</summary>
        public const float ClickMoveLimit = 4f;

        readonly TowerBootstrap bootstrap;
        readonly BuildBarPresenter buildBar;
        readonly GhostLabelPresenter ghost;
        readonly PointerGate gate;
        readonly UiCommands commands;
        readonly DialogHost dialogs;
        readonly StringTable strings;
        readonly Func<Command, string?> check;
        readonly Func<Command, double> cost;
        readonly Func<int, int> lobbyHeightAt;
        readonly Func<RenderFrame?> runningFrame;
        readonly Func<double> renderStep;
        readonly ShaftGrab grab;
        readonly BuildPreview handPreview = new BuildPreview();
        readonly ResizeShaftCommand resizeScratch = new ResizeShaftCommand();
        readonly Dictionary<Command, Vec3> batchAnchors = new Dictionary<Command, Vec3>();
        readonly Dictionary<string, BuildBatch> buildBatches = new Dictionary<string, BuildBatch>();

        /// <summary>A build gesture of several commands: its results add up to one floating amount and at most one toast.</summary>
        sealed class BuildBatch
        {
            public int Left;
            public double Cost;
            public bool Toasted;
            public Vec3? Anchor;
            public bool Anchored;
        }

        string tool = ToolIds.Inspect;
        IToolInput? input;
        BuildInput? build;
        DemolishInput? demolish;
        string? lastBatch;
        // Goes up with every new set of state machines, whose batch ids start over: it keeps sound groups apart.
        int machines;
        int epoch = int.MinValue;

        bool hovering;
        CellPoint hover;
        bool pressed;
        Vector2 pressPanel;
        bool shotDriven;

        long lastSequence = -1;
        LayoutSnapshot? lastLayout;
        double lastMoney = double.NaN;
        int lastStatusVersion = -1;

        int inspectLayoutVersion = -1;
        int inspectColumn = int.MinValue;
        int inspectLevel = int.MinValue;

        DialogSpec? confirm;

        /// <summary>The hover tooltip's owner token, so HideFor leaves other tooltips alone.</summary>
        readonly object hoverOwner = new object();
        string? hoverName;

        public ToolInput(TowerBootstrap bootstrap, BuildBarPresenter buildBar, GhostLabelPresenter ghost, PointerGate gate, UiCommands commands,
            DialogHost dialogs, StringTable strings)
        {
            this.bootstrap = bootstrap != null ? bootstrap : throw new ArgumentNullException(nameof(bootstrap));
            this.buildBar = buildBar ?? throw new ArgumentNullException(nameof(buildBar));
            this.ghost = ghost ?? throw new ArgumentNullException(nameof(ghost));
            this.gate = gate ?? throw new ArgumentNullException(nameof(gate));
            this.commands = commands ?? throw new ArgumentNullException(nameof(commands));
            this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            runningFrame = RunningFrame;
            renderStep = () => bootstrap.RenderClock.RenderStep;
            check = Check;
            cost = Cost;
            lobbyHeightAt = LobbyHeightAt;
            grab = new ShaftGrab(check);
            UseTool(buildBar.CurrentTool);
        }

        /// <summary>
        /// A Lupa click: what PickOrder found under the pointer (PickResult.None for nothing, or a click
        /// off the tower) and the pointer in UI pixels. UiRoot opens the windows from it: the fixed unit
        /// panel on a unit, the person window, the elevator window on a shaft or a car, the lobby window
        /// on a lobby cell with nothing in front.
        /// </summary>
        public event Action<PickResult, Vector2>? Inspected;

        /// <summary>The tool the state machines were made for.</summary>
        public string Tool => tool;

        /// <summary>The state machine of a build tool or the Topadora; null for the Lupa and the Manito.</summary>
        public IToolInput? Input => input;

        /// <summary>The Manito's hold on a shaft.</summary>
        public ShaftGrab Hand => grab;

        /// <summary>A drag, a sweep or a held shaft is in progress (the Esc chain's first step).</summary>
        public bool Active => input?.Active == true || grab.Active;

        /// <summary>The Topadora's question being asked, or null.</summary>
        public DialogSpec? Confirm => confirm;

        /// <summary>Where the Lupa's hover name shows; null shows none. Set by UiRoot.</summary>
        public TooltipPresenter? HoverTooltip { get; set; }

        /// <summary>A world point to UI pixels, for the shot's pointer, which has no mouse position. Set by UiRoot.</summary>
        public Func<Vector2, Vector2?>? WorldToPanel { get; set; }

        /// <summary>The name the hover tooltip shows or is about to show, or null.</summary>
        public string? HoverName => hoverName;

        /// <summary>New state machines for a tool (BuildBarPresenter.ToolChanged). A question still open is closed unanswered.</summary>
        public void UseTool(string toolId)
        {
            if (toolId == null) throw new ArgumentNullException(nameof(toolId));
            CloseConfirm();
            grab.Cancel();
            pressed = false;
            gate.DragStartedInWorld = false;
            tool = toolId;
            demolish?.Drop();
            input = null;
            build = null;
            demolish = null;
            lastBatch = null;
            batchAnchors.Clear();
            buildBatches.Clear();
            machines++;
            BuildPreview? buildPreview = null;
            DemolishPreview? demolishPreview = null;
            switch (BuildPlan.ModeOf(toolId))
            {
                case BuildMode.Drag:
                case BuildMode.Shaft:
                case BuildMode.Click:
                    var made = new BuildInput(toolId, check, () => buildBar.LobbyHeight, cost, lobbyHeightAt, Money);
                    made.BatchStarted += (batch, count) =>
                    {
                        if (count > 1) buildBatches[batch] = new BuildBatch { Left = count };
                    };
                    made.Send += (command, batch) => SendBuild(made, command, batch);
                    buildPreview = made.Preview;
                    build = made;
                    input = made;
                    break;
                case BuildMode.Demolish:
                    var bulldozer = new DemolishInput(runningFrame, renderStep, (IUnitDealsSource)commands);
                    bulldozer.Send += (command, batch) => SendDemolition(bulldozer, command, batch);
                    bulldozer.Confirm += Ask;
                    bulldozer.Finished += Finished;
                    demolishPreview = bulldozer.Preview;
                    demolish = bulldozer;
                    input = bulldozer;
                    break;
                default:
                    if (toolId == ToolIds.Hand)
                    {
                        handPreview.Visible = false;
                        buildPreview = handPreview;
                    }
                    break;
            }
            ghost.Track(buildPreview, demolishPreview);
            ghost.HoverCell = null;
            ghost.InspectFrame = null;
            inspectLayoutVersion = -1;
            if (hovering) Move(hover);
        }

        /// <summary>A new tower: new state machines for the same tool, nothing held, no question open.</summary>
        public void NewTower()
        {
            hovering = false;
            lastSequence = -1;
            lastLayout = null;
            UseTool(tool);
        }

        /// <summary>Drops the gesture in progress and keeps the tool; false when there was none (Esc).</summary>
        public bool CancelGesture()
        {
            if (!Active) return false;
            input?.Cancel();
            grab.Cancel();
            handPreview.Visible = false;
            pressed = false;
            gate.DragStartedInWorld = false;
            return true;
        }

        /// <summary>
        /// True while a start screen covers the game (UiRoot sets it): the mouse is not read, a
        /// gesture in progress is dropped and the hover leaves, so nothing reaches the tower behind it.
        /// </summary>
        public bool Blocked { get; set; }

        /// <summary>Reads the frame and the pointer and feeds the tool. UiRoot calls it once a frame, before the ghost draws.</summary>
        public void Update()
        {
            var frame = bootstrap.Frame;
            if (frame != null && frame.TowerEpoch != epoch)
            {
                var first = epoch == int.MinValue;
                epoch = frame.TowerEpoch;
                if (!first) NewTower();
            }
            RefreshOnNewFrame(frame);
            if (Blocked)
            {
                CancelGesture();
                pressed = false;
                gate.DragStartedInWorld = false;
                if (hovering) PointerOff();
            }
            else if (!shotDriven) ReadMouse();
            ShowHand();
            ShowFrames();
        }

        // ---- The shot driver ----

        /// <summary>The shot's pointer: a hover at the world point (x, y) on the tower front.</summary>
        public void ShotPointer(float x, float y)
        {
            shotDriven = true;
            ghost.PointerWorld = new Vector2(x, y);
            if (TryCell(x, y, out var at)) Move(at);
            else Leave();
            ShowHand();
            ShowFrames();
        }

        /// <summary>The shot's drag: a press at the first world point, held at the second. Nothing is released, so nothing is sent.</summary>
        public void ShotDrag(float x0, float y0, float x1, float y1)
        {
            shotDriven = true;
            ghost.PointerWorld = new Vector2(x1, y1);
            if (!TryCell(x0, y0, out var from)) return;
            Press(from);
            if (TryCell(x1, y1, out var to)) Move(to);
            ShowHand();
            ShowFrames();
        }

        /// <summary>
        /// The shot's click: the pointer moves to the world point (x, y), then presses and releases
        /// there. With the Lupa it raises Inspected with what is under it.
        /// </summary>
        public void ShotClick(float x, float y)
        {
            shotDriven = true;
            ghost.PointerWorld = new Vector2(x, y);
            var onTower = TryCell(x, y, out var at);
            if (onTower) Move(at);
            else Leave();
            if (tool == ToolIds.Inspect)
            {
                HideHoverName();
                var panel = WorldToPanel?.Invoke(new Vector2(x, y)) ?? Vector2.zero;
                Inspected?.Invoke(onTower ? PickAt(at) : PickResult.None, panel);
            }
            else if (onTower)
            {
                Press(at);
                Release(at, true);
            }
            ShowHand();
            ShowFrames();
        }

        /// <summary>Before each shot: fresh state machines, no pointer, the mouse read again.</summary>
        public void ShotReset()
        {
            shotDriven = false;
            hovering = false;
            ghost.PointerWorld = null;
            UseTool(buildBar.CurrentTool);
        }

        // ---- The mouse ----

        void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || !gate.HasPointer)
            {
                if (!pressed) PointerOff();
                return;
            }
            var overUi = gate.OverUi;
            if (mouse.rightButton.wasPressedThisFrame && (!overUi || pressed))
            {
                RightClick();
                return;
            }
            var inView = !overUi || pressed;
            var onTower = false;
            var at = default(CellPoint);
            if (inView)
            {
                var front = bootstrap.TowerCamera.ScreenToFront(gate.ScreenPosition);
                ghost.PointerWorld = new Vector2(front.X, front.Y);
                onTower = TryCell(front.X, front.Y, out at);
                if (onTower)
                {
                    if (!hovering || at.Column != hover.Column || at.Level != hover.Level) Move(at);
                }
                else Leave();
            }
            else
            {
                PointerOff();
            }

            if (mouse.leftButton.wasPressedThisFrame && !overUi && !pressed)
            {
                pressed = true;
                pressPanel = gate.PanelPosition;
                gate.DragStartedInWorld = true;
                if (onTower) Press(at);
            }
            if (pressed && !mouse.leftButton.isPressed)
            {
                pressed = false;
                gate.DragStartedInWorld = false;
                Release(onTower ? at : default, onTower);
            }
        }

        void PointerOff()
        {
            ghost.PointerWorld = null;
            Leave();
        }

        void RightClick()
        {
            CancelGesture();
            pressed = false;
            gate.DragStartedInWorld = false;
            // The web's bindBuildInput drops the tool on a right click (onCancelTool); its Topadora keeps it.
            if (build != null || tool == ToolIds.Hand) buildBar.BackToInspect();
        }

        // ---- Feeding the tool ----

        void Press(CellPoint at)
        {
            SetHover(at);
            if (input != null)
            {
                input.Press(at);
                return;
            }
            if (tool == ToolIds.Hand)
            {
                var layout = runningFrame()?.Layout;
                if (layout != null) grab.TryGrab(at, layout);
            }
        }

        void Move(CellPoint at)
        {
            SetHover(at);
            input?.Move(at);
            if (grab.Active) grab.Move(at);
        }

        void Release(CellPoint at, bool onTower)
        {
            if (input != null)
            {
                input.Release(onTower ? at : new CellPoint(0f, 0));
                return;
            }
            if (tool == ToolIds.Hand)
            {
                if (!grab.Active) return;
                if (onTower) grab.Move(at);
                var layout = runningFrame()?.Layout;
                var command = grab.Release();
                handPreview.Visible = false;
                if (command != null) commands.Submit(command, CommandAnchor.Of(command, layout));
                return;
            }
            if (tool == ToolIds.Inspect)
            {
                var panel = gate.PanelPosition;
                if (shotDriven || Vector2.Distance(panel, pressPanel) > ClickMoveLimit) return;
                HideHoverName();
                Inspected?.Invoke(onTower ? PickAt(at) : PickResult.None, panel);
            }
        }

        void Leave()
        {
            if (!hovering) return;
            hovering = false;
            if (input is BuildInput building) building.Leave();
            else if (input is DemolishInput bulldozer) bulldozer.Leave();
        }

        void SetHover(CellPoint at)
        {
            hovering = true;
            hover = at;
        }

        PickResult PickAt(CellPoint at)
        {
            var frame = runningFrame();
            var layout = frame?.Layout;
            return frame == null || layout == null ? PickResult.None : PickOrder.Pick(at, true, layout, frame, renderStep());
        }

        void RefreshOnNewFrame(RenderFrame? frame)
        {
            if (frame == null || frame.Sequence == lastSequence) return;
            lastSequence = frame.Sequence;
            if (demolish != null)
            {
                demolish.Refresh();
                return;
            }
            if (build == null || frame.Phase != HostPhase.Running) return;
            var status = frame.Ui.Status.Version;
            if (frame.Layout == lastLayout && frame.Money == lastMoney && status == lastStatusVersion) return;
            lastLayout = frame.Layout;
            lastMoney = frame.Money;
            lastStatusVersion = status;
            build.Refresh();
        }

        // ---- What the markers show ----

        /// <summary>The Manito's held shaft as a ghost, with its cost label; the price is looked up only when the span changed.</summary>
        void ShowHand()
        {
            if (tool != ToolIds.Hand) return;
            var shown = grab.Preview;
            if (!grab.Active || !shown.Visible)
            {
                handPreview.Visible = false;
                return;
            }
            var changed = !handPreview.Visible || !handPreview.Footprint.Equals(shown.Footprint) || handPreview.Ok != shown.Ok;
            handPreview.Visible = true;
            handPreview.Dragging = true;
            handPreview.TwoLevels = false;
            handPreview.Levels = shown.Levels;
            handPreview.Error = shown.Error;
            if (!changed) return;
            handPreview.Footprint = shown.Footprint;
            handPreview.Ok = shown.Ok;
            resizeScratch.ShaftId = grab.ShaftId!;
            resizeScratch.Bottom = shown.Footprint.Level;
            resizeScratch.Top = WorldMap.LevelOfIndex(WorldMap.LevelIndex(shown.Footprint.Level) + shown.Footprint.Floors - 1);
            handPreview.Cost = Cost(resizeScratch);
        }

        /// <summary>The hover cell frame with a build tool, the Lupa's frame around what it would open.</summary>
        void ShowFrames()
        {
            ghost.HoverCell = build != null && hovering ? hover : (CellPoint?)null;
            if (tool != ToolIds.Inspect || !hovering)
            {
                ghost.InspectFrame = null;
                inspectColumn = int.MinValue;
                HideHoverName();
                return;
            }
            var frame = runningFrame();
            var version = frame?.LayoutVersion ?? -1;
            // Picked again only when the cell or the structure changed: a steady pointer picks nothing.
            if (hover.Column == inspectColumn && hover.Level == inspectLevel && version == inspectLayoutVersion) return;
            inspectColumn = hover.Column;
            inspectLevel = hover.Level;
            inspectLayoutVersion = version;
            var pick = PickAt(hover);
            ghost.InspectFrame = pick.Kind == PickKind.None || pick.Kind == PickKind.Person ? (CellRect?)null : pick.Footprint;
            ShowHoverName(pick);
        }

        /// <summary>The Lupa's name tooltip for a new pick: shown after the delay, moved or hidden when the pick changed.</summary>
        void ShowHoverName(PickResult pick)
        {
            var tooltip = HoverTooltip;
            if (tooltip == null || pressed) return;
            if (pick.Kind == PickKind.None)
            {
                // The Lupa opens nothing here, but the floor, the ruins or a transport still have a name.
                var frame = runningFrame();
                var layout = frame?.Layout;
                if (frame != null && layout != null) pick = PickOrder.Pick(hover, false, layout, frame, renderStep());
            }
            var name = NameOf(pick);
            if (name == null)
            {
                HideHoverName();
                return;
            }
            if (name == hoverName && tooltip.Owner == hoverOwner) return;
            Vector2? at = shotDriven ? (ghost.PointerWorld.HasValue ? WorldToPanel?.Invoke(ghost.PointerWorld.Value) : null) : gate.PanelPosition;
            if (!at.HasValue) return;
            hoverName = name;
            tooltip.ShowAtAfterDelay(hoverOwner, new Rect(at.Value.x, at.Value.y, 1f, 12f), name);
        }

        void HideHoverName()
        {
            if (hoverName == null) return;
            hoverName = null;
            HoverTooltip?.HideFor(hoverOwner);
        }

        /// <summary>The hover name of a pick: the type of a unit, site, transport or shaft, the lobby, the floor or the ruins; null for people and nothing.</summary>
        string? NameOf(PickResult pick)
        {
            switch (pick.Kind)
            {
                case PickKind.Unit:
                case PickKind.Transport:
                case PickKind.Shaft:
                case PickKind.Car:
                    return pick.UnitType != null ? strings.Get("unit." + pick.UnitType) : null;
                case PickKind.Lobby:
                    return strings.Get(StringKeys.HoverLobby);
                case PickKind.Floor:
                    return strings.Get(StringKeys.HoverFloor);
                case PickKind.Ruins:
                    return strings.Get(StringKeys.HoverRuins);
                default:
                    return null;
            }
        }

        // ---- The Topadora's commands and questions ----

        void SendDemolition(DemolishInput from, Command command, string batch)
        {
            // The first command of a batch carries the batch's floating amount; its anchor is taken now, while its target still stands.
            if (batch != lastBatch)
            {
                lastBatch = batch;
                var anchor = CommandAnchor.Of(command, runningFrame()?.Layout);
                if (anchor.HasValue) batchAnchors[command] = anchor.Value;
            }
            commands.Submit(command, null, from.OnResult, SoundGroup(batch));
        }

        string SoundGroup(string batch) => machines + ":" + batch;

        // ---- The build commands ----

        double Money() => runningFrame()?.Money ?? double.MaxValue;

        /// <summary>
        /// One command of a build gesture. A lone command shows its own toast or floating amount. The
        /// commands of a zone go out quiet: the first refusal shows its toast, and once every result is
        /// back the money they cost rises as one amount over the first command. All of them play one
        /// sound between them.
        /// </summary>
        void SendBuild(BuildInput from, Command command, string batch)
        {
            if (!buildBatches.TryGetValue(batch, out var tally))
            {
                commands.Submit(command, CommandAnchor.Of(command, runningFrame()?.Layout), from.OnResult, SoundGroup(batch));
                return;
            }
            if (!tally.Anchored)
            {
                tally.Anchored = true;
                tally.Anchor = CommandAnchor.Of(command, runningFrame()?.Layout);
            }
            commands.Submit(command, null, result =>
            {
                from.OnResult(result);
                BuildResult(batch, tally, result);
            }, SoundGroup(batch), quiet: true);
        }

        void BuildResult(string batch, BuildBatch tally, CommandResult result)
        {
            // A result of a tool or tower that is gone shows nothing.
            if (!buildBatches.TryGetValue(batch, out var current) || current != tally) return;
            if (!result.Ok)
            {
                if (!tally.Toasted) commands.Report(result, null);
                tally.Toasted = true;
            }
            else tally.Cost += result.Cost ?? 0;
            if (--tally.Left > 0) return;
            buildBatches.Remove(batch);
            if (tally.Cost > 0 && tally.Anchor.HasValue) commands.Report(CommandResult.Accepted("", 0, tally.Cost, 0), tally.Anchor);
        }

        void Finished(CommandResult result, Command first)
        {
            if (!batchAnchors.TryGetValue(first, out var anchor)) return;
            batchAnchors.Remove(first);
            // A refusal already showed its toast when it came back.
            if (result.Ok) commands.Report(result, anchor);
        }

        void Ask(Confirmation confirmation, Command first, Action<bool> answer)
        {
            CloseConfirm();
            var keep = confirmation.Kind == ConfirmKind.Rented && confirmation.UnlistIds.Count > 0;
            DialogSpec? spec = null;
            spec = ConfirmSpec(strings, confirmation,
                () => Answered(spec!, () => answer(false)),
                keep ? () => Answered(spec!, () => answer(true)) : (Action?)null,
                () => Answered(spec!, null));
            confirm = spec;
            dialogs.Show(spec);
        }

        void Answered(DialogSpec spec, Action? then)
        {
            if (confirm == spec) confirm = null;
            then?.Invoke();
        }

        void CloseConfirm()
        {
            if (confirm == null) return;
            dialogs.Close(confirm);
            confirm = null;
        }

        /// <summary>
        /// The confirm dialog of a Topadora question, as DemolishConfirm.tsx words it: the title and
        /// body of dialog.&lt;id&gt;, the action button in red (Demoler, Demoler de todas formas, or
        /// Comprar por $X), "No renovar el contrato" for leases still listed, and Cancelar on the right,
        /// the safe choice that Esc picks.
        /// </summary>
        public static DialogSpec ConfirmSpec(StringTable strings, Confirmation confirmation, Action yes, Action? keepContract, Action no)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            if (confirmation == null) throw new ArgumentNullException(nameof(confirmation));
            var id = ConfirmDialogs.DialogId(confirmation);
            var values = new[]
            {
                ("indemnity", UiFormat.Money(confirmation.Indemnity)),
                ("typeName", strings.LowerOf(strings.Get("unit." + confirmation.UnitType))),
                ("price", UiFormat.Money(confirmation.Price)),
                ("count", (confirmation.Units > 0 ? confirmation.Units : 1).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            };
            var actionKey = confirmation.Kind == ConfirmKind.Rented ? StringKeys.DemolishRentedConfirm
                : confirmation.Kind == ConfirmKind.BuyCondo ? StringKeys.BuyBackCondoConfirm
                : StringKeys.Demolish;
            var buttons = new List<DialogButton> { new DialogButton(strings.UpperOf(strings.Format(actionKey, values)), yes, true) };
            if (keepContract != null) buttons.Add(new DialogButton(strings.Upper(StringKeys.DemolishRentedKeep), keepContract));
            buttons.Add(new DialogButton(strings.Upper(StringKeys.Cancel), no));
            return new DialogSpec(id, DialogKind.Confirm,
                strings.UpperOf(strings.Format("dialog." + id + ".title", values)),
                strings.Format("dialog." + id + ".body", values),
                buttons, buttons.Count - 1);
        }

        /// <summary>A sample question for each confirm dialog id, for the shots' <c>ui.dialog</c>.</summary>
        public static Confirmation SampleConfirmation(string id)
        {
            const string Elevator = "standard-elevator";
            Confirmation sample;
            switch (id)
            {
                case ConfirmDialogs.BuyBackCondo: sample = new Confirmation(ConfirmKind.BuyCondo, "condo", BuildPlan.BuildPrice("condo")); break;
                case ConfirmDialogs.BuyBackCondos: sample = new Confirmation(ConfirmKind.BuyCondo, "condo", 3 * BuildPlan.BuildPrice("condo"), 3); break;
                case ConfirmDialogs.DemolishExpensive: sample = new Confirmation(ConfirmKind.Expensive, "cinema", BuildPlan.BuildPrice("cinema")); break;
                case ConfirmDialogs.DemolishShaft: sample = new Confirmation(ConfirmKind.Expensive, Elevator, BuildPlan.BuildPrice(Elevator), shaft: true); break;
                case ConfirmDialogs.DemolishUnits: sample = new Confirmation(ConfirmKind.Expensive, "office", 3 * BuildPlan.BuildPrice("office"), 3); break;
                case ConfirmDialogs.DemolishRented:
                    sample = new Confirmation(ConfirmKind.Rented, "office", BuildPlan.BuildPrice("office"), indemnity: 10000, unlistIds: new[] { "sample" });
                    break;
                case ConfirmDialogs.DemolishRentedUnits:
                    sample = new Confirmation(ConfirmKind.Rented, "office", 3 * BuildPlan.BuildPrice("office"), 3, indemnity: 30000, unlistIds: new[] { "sample" });
                    break;
                case ConfirmDialogs.DemolishLastCar: sample = new Confirmation(ConfirmKind.LastCar, Elevator, BuildPlan.BuildPrice(Elevator), shaft: true); break;
                default: throw new ArgumentException("no confirm dialog " + id, nameof(id));
            }
            if (ConfirmDialogs.DialogId(sample) != id) throw new InvalidOperationException("the sample of " + id + " opens " + ConfirmDialogs.DialogId(sample));
            return sample;
        }

        // ---- The frame ----

        /// <summary>The cell under a world point on the tower front; false off the map.</summary>
        internal static bool TryCell(float x, float y, out CellPoint at)
        {
            at = default;
            var index = Mathf.FloorToInt(y / WorldMap.FloorHeight) + 10;
            if (x < 0f || x >= WorldMap.Columns || index < 0 || index >= LayoutSnapshot.LevelCount) return false;
            at = new CellPoint(x, WorldMap.LevelOfIndex(index));
            return true;
        }

        RenderFrame? RunningFrame()
        {
            var frame = bootstrap.Frame;
            return frame != null && frame.Phase == HostPhase.Running && frame.Layout != null ? frame : null;
        }

        string? Check(Command command)
        {
            var frame = RunningFrame();
            return frame == null ? ErrorCodes.InvalidCommand : PlacementCheck.Check(command, PlacementInput.From(frame));
        }

        double Cost(Command command)
        {
            var frame = RunningFrame();
            return frame == null ? 0 : PlacementCheck.Cost(command, PlacementInput.From(frame));
        }

        int LobbyHeightAt(int level)
        {
            var layout = RunningFrame()?.Layout;
            return layout == null ? 0 : layout.LobbyHeights[WorldMap.LevelIndex(level)];
        }
    }
}

using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>What the Topadora outlines in cloth-red. Written in place by DemolishInput, so reading it allocates nothing.</summary>
    public sealed class DemolishPreview
    {
        internal readonly List<CellRect> List = new List<CellRect>();

        /// <summary>The outlined cells: what a click would remove, the run while dragging, or every swept unit.</summary>
        public IReadOnlyList<CellRect> Cells => List;

        /// <summary>The run being dragged, or the run a press here would start; None over anything else.</summary>
        public RunKind Run;
    }

    /// <summary>
    /// Port of the web's bindDemolishInput.ts as a plain state machine with no timers: frames what a
    /// click would remove and removes it on the release.
    /// <para>
    /// A press on a unit sweeps up every unit the pointer crosses while the button is held. On the
    /// release, condos with owners in the sweep are offered for buyback instead; otherwise one unit
    /// goes at once (a lease still asks about the indemnity) and several ask for a yes first. A press
    /// on floor, lobby or ruins removes a run along one level: one command for floor or lobby, one per
    /// ruined cell. A car, a transport or a shaft end goes on the release, after its question if it
    /// has one. Cancel drops the press without sending anything.
    /// </para>
    /// <para>
    /// Commands go out one at a time, each after the result of the one before (the web's pacing for
    /// the server limit is dropped); the commands of one release share a batch id,
    /// demolish-run-&lt;n&gt;, and Finished reports the batch once with the summed charge and refund,
    /// or its first refusal.
    /// </para>
    /// </summary>
    public sealed class DemolishInput : IToolInput
    {
        enum Pressed
        {
            None,
            Run,
            Sweep,
            Pending,
        }

        struct Outgoing
        {
            public Command Command;
            public string Batch;
            /// <summary>The last command of its batch: its result closes the batch.</summary>
            public bool Last;
        }

        readonly Func<RenderFrame?> frame;
        readonly Func<double> renderStep;
        readonly IUnitDealsSource deals;
        bool dropped;

        bool hovering;
        int hoverX;
        int hoverLevel;
        DemolishPick hoverPick;

        Pressed pressed;
        RunKind runKind;
        int pressX;
        int pressLevel;
        int currentX;
        readonly List<string> sweepIds = new List<string>();
        int lastX;
        int lastLevel;
        DemolishPick pendingPick;

        int batches;
        readonly List<Outgoing> outgoing = new List<Outgoing>();
        int outgoingHead;
        bool inFlight;
        Command? batchFirst;
        readonly List<CommandResult> batchResults = new List<CommandResult>();

        /// <param name="frame">The newest taken frame: its layout, cars and people steps. Only while the host is Running.</param>
        /// <param name="renderStep">RenderClock.RenderStep, so a car is picked where it is drawn.</param>
        /// <param name="deals">Leases and buyback prices; without it nothing counts as rented and a buyback offers 0.</param>
        public DemolishInput(Func<RenderFrame?> frame, Func<double> renderStep, IUnitDeals? deals = null)
            : this(frame, renderStep, new ImmediateDeals(deals))
        {
        }

        /// <param name="frame">The newest taken frame: its layout, cars and people steps. Only while the host is Running.</param>
        /// <param name="renderStep">RenderClock.RenderStep, so a car is picked where it is drawn.</param>
        /// <param name="deals">
        /// Loads the leases and buyback prices of the units a release is about to ask about. A release
        /// over units waits for the answer before it asks or sends; a release over no unit goes at once.
        /// </param>
        public DemolishInput(Func<RenderFrame?> frame, Func<double> renderStep, IUnitDealsSource deals)
        {
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.renderStep = renderStep ?? throw new ArgumentNullException(nameof(renderStep));
            this.deals = deals ?? throw new ArgumentNullException(nameof(deals));
        }

        public DemolishPreview Preview { get; } = new DemolishPreview();

        /// <summary>A command to send now, with the batch id of its release.</summary>
        public event Action<Command, string>? Send;

        /// <summary>
        /// A demolition needs an answer: the question, the first command it would send (for the floating
        /// amount's place) and the answer callback. answer(false) is the yes: it sends the demolition or
        /// the buyback. answer(true) is "No renovar el contrato", offered only for Rented with UnlistIds:
        /// it unlists them and sends no demolition. A no calls nothing.
        /// </summary>
        public event Action<Confirmation, Command, Action<bool>>? Confirm;

        /// <summary>A batch has all its results: the combined result (DemolishPlan.Combine) and its first command.</summary>
        public event Action<CommandResult, Command>? Finished;

        public bool Active => pressed != Pressed.None;

        public void Press(CellPoint at)
        {
            if (at.Level == 0) return;
            SetHover(at);
            var current = frame();
            if (current?.Layout == null) return;
            var pick = DemolishPlan.Pick(at, current, renderStep());
            hoverPick = pick;
            if (pick.Kind == PickKind.None) return;
            if (pick.Run != RunKind.None)
            {
                pressed = Pressed.Run;
                runKind = pick.Run;
                pressX = currentX = at.Column;
                pressLevel = at.Level;
            }
            else if (pick.Kind == PickKind.Unit)
            {
                pressed = Pressed.Sweep;
                sweepIds.Clear();
                sweepIds.Add(pick.Id);
                lastX = at.Column;
                lastLevel = at.Level;
            }
            else
            {
                pressed = Pressed.Pending;
                pendingPick = pick;
            }
            Show(current.Layout);
        }

        public void Move(CellPoint at)
        {
            if (at.Level == 0) return;
            var changed = !hovering || at.Column != hoverX || at.Level != hoverLevel;
            SetHover(at);
            if (!changed) return;
            var current = frame();
            var layout = current?.Layout;
            if (layout == null) return;
            switch (pressed)
            {
                case Pressed.Sweep:
                    ExtendSweep(at, layout);
                    break;
                case Pressed.Run:
                    currentX = at.Column;
                    break;
                case Pressed.None:
                    hoverPick = DemolishPlan.Pick(at, current!, renderStep());
                    break;
            }
            Show(layout);
        }

        public void Release(CellPoint at)
        {
            var current = frame();
            var layout = current?.Layout;
            var state = pressed;
            pressed = Pressed.None;
            if (layout == null || state == Pressed.None)
            {
                ClearPreview();
                return;
            }
            switch (state)
            {
                case Pressed.Sweep:
                    if (at.Level != 0) ExtendSweep(at, layout);
                    ReleaseSweep(layout);
                    break;
                case Pressed.Pending:
                    ReleasePending(layout);
                    break;
                case Pressed.Run:
                    ReleaseRun(at.Level == 0 ? currentX : at.Column, current!, layout);
                    break;
            }
            if (at.Level != 0) SetHover(at);
            Refresh();
        }

        /// <summary>
        /// The input is being thrown away (a new tool or a new tower): a release still waiting for its
        /// deals neither asks nor sends when they arrive.
        /// </summary>
        public void Drop()
        {
            dropped = true;
            pressed = Pressed.None;
            sweepIds.Clear();
        }

        public void Cancel()
        {
            pressed = Pressed.None;
            sweepIds.Clear();
            Refresh();
        }

        /// <summary>The pointer left the tower: nothing is outlined until it comes back.</summary>
        public void Leave()
        {
            hovering = false;
            if (pressed == Pressed.None) ClearPreview();
        }

        /// <summary>Picks again under the pointer, for a new frame: cars move and the tower changes under a still pointer.</summary>
        public void Refresh()
        {
            var current = frame();
            var layout = current?.Layout;
            if (layout == null)
            {
                ClearPreview();
                return;
            }
            if (pressed == Pressed.None)
            {
                hoverPick = hovering ? DemolishPlan.Pick(new CellPoint(hoverX, hoverLevel), current!, renderStep()) : default(DemolishPick);
            }
            Show(layout);
        }

        public void OnResult(CommandResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (!inFlight) return;
            inFlight = false;
            var sent = outgoing[outgoingHead++];
            batchResults.Add(result);
            if (sent.Last)
            {
                var first = batchFirst!;
                var combined = DemolishPlan.Combine(batchResults);
                batchResults.Clear();
                batchFirst = null;
                Finished?.Invoke(combined, first);
            }
            if (outgoingHead >= outgoing.Count)
            {
                outgoing.Clear();
                outgoingHead = 0;
            }
            SendNext();
        }

        // ---- Releases ----

        void ReleaseSweep(LayoutSnapshot layout)
        {
            var units = new List<UnitRef>();
            foreach (var id in sweepIds)
            {
                if (DemolishPlan.TryFindUnit(layout, id, out var unit)) units.Add(unit);
            }
            sweepIds.Clear();
            if (units.Count == 0) return;
            WithDeals(units, deals =>
            {
                // Condos with owners block the demolition: the sweep offers to buy them all instead.
                var condos = units.FindAll(unit => unit.OwnedCondo);
                if (condos.Count > 0)
                {
                    var buyBacks = new List<Command>();
                    var question = DemolishPlan.BuyBackPlan(condos, deals, buyBacks)!;
                    Ask(question, buyBacks);
                    return;
                }
                var commands = units.ConvertAll(unit => DemolishPlan.UnitDemolitionOf(unit.Id));
                var confirmation = units.Count == 1 ? DemolishPlan.SingleUnitConfirmation(units[0], deals) : DemolishPlan.UnitsConfirmation(units, deals);
                if (confirmation != null) Ask(confirmation, commands);
                else Enqueue(commands);
            });
        }

        void ReleasePending(LayoutSnapshot layout)
        {
            var pick = pendingPick;
            pendingPick = default(DemolishPick);
            var units = new List<UnitRef>();
            if (pick.Kind == PickKind.Unit) units.Add(pick.Unit);
            WithDeals(units, deals =>
            {
                var command = DemolishPlan.CommandOf(pick, layout, deals);
                var confirmation = DemolishPlan.ConfirmationOf(pick, layout, deals);
                var commands = new List<Command> { command };
                if (confirmation != null) Ask(confirmation, commands);
                else Enqueue(commands);
            });
        }

        void ReleaseRun(int releaseX, RenderFrame current, LayoutSnapshot layout)
        {
            var row = WorldMap.LevelIndex(pressLevel);
            var structure = row >= 0 && row < layout.Rows.Length ? layout.Rows[row] : null;
            var commands = new List<Command>();
            DemolishPlan.RunCommands(runKind, pressLevel, structure, pressX, releaseX, commands);
            if (commands.Count == 0) return;
            var units = new List<UnitRef>();
            var level = pressLevel;
            var fromX = pressX;
            if (runKind == RunKind.Floor) DemolishPlan.UnitsInSpan(layout, level, fromX, releaseX, units);
            WithDeals(units, deals =>
            {
                var confirmation = units.Count > 0 ? DemolishPlan.FloorRunConfirmation(layout, deals, level, fromX, releaseX) : null;
                if (confirmation != null) Ask(confirmation, commands);
                else Enqueue(commands);
            });
        }

        /// <summary>
        /// Runs then with the deals of the units, at once when there are none, else when the source
        /// answers. A dropped input does nothing with a late answer.
        /// </summary>
        void WithDeals(List<UnitRef> units, Action<IUnitDeals?> then)
        {
            if (units.Count == 0)
            {
                then(null);
                return;
            }
            var ids = units.ConvertAll(unit => unit.Id);
            deals.Load(ids, answer =>
            {
                if (dropped) return;
                then(answer);
            });
        }

        void Ask(Confirmation confirmation, List<Command> commands)
        {
            var answered = false;
            Confirm?.Invoke(confirmation, commands[0], keepContract =>
            {
                if (answered) return;
                answered = true;
                if (!keepContract)
                {
                    Enqueue(commands);
                    return;
                }
                var unlist = DemolishPlan.UnlistCommands(confirmation);
                if (unlist.Count > 0) Enqueue(unlist);
            });
        }

        // ---- Sending ----

        void Enqueue(List<Command> commands)
        {
            var batch = "demolish-run-" + (++batches);
            for (var i = 0; i < commands.Count; i++)
            {
                outgoing.Add(new Outgoing { Command = commands[i], Batch = batch, Last = i == commands.Count - 1 });
            }
            SendNext();
        }

        void SendNext()
        {
            if (inFlight || outgoingHead >= outgoing.Count) return;
            var next = outgoing[outgoingHead];
            batchFirst ??= next.Command;
            inFlight = true;
            Send?.Invoke(next.Command, next.Batch);
        }

        // ---- The sweep and the outline ----

        /// <summary>Adds every unit on the straight line from the last point to this one, so a fast drag skips none (cellsBetween).</summary>
        void ExtendSweep(CellPoint at, LayoutSnapshot layout)
        {
            var toX = at.Column;
            var fromIndex = WorldMap.LevelIndex(lastLevel);
            var toIndex = WorldMap.LevelIndex(at.Level);
            var steps = Math.Max(Math.Abs(toX - lastX), Math.Abs(toIndex - fromIndex));
            for (var step = 0; step <= steps; step++)
            {
                var t = steps == 0 ? 0.0 : step / (double)steps;
                var x = (int)Math.Round(lastX + (toX - lastX) * t, MidpointRounding.AwayFromZero);
                var index = (int)Math.Round(fromIndex + (toIndex - fromIndex) * t, MidpointRounding.AwayFromZero);
                if (!DemolishPlan.TryUnitAt(layout, x, WorldMap.LevelOfIndex(index), out var unit)) continue;
                if (!sweepIds.Contains(unit.Id)) sweepIds.Add(unit.Id);
            }
            lastX = toX;
            lastLevel = at.Level;
        }

        void Show(LayoutSnapshot layout)
        {
            var cells = Preview.List;
            cells.Clear();
            switch (pressed)
            {
                case Pressed.Sweep:
                    Preview.Run = RunKind.None;
                    foreach (var id in sweepIds)
                    {
                        if (DemolishPlan.TryFindUnit(layout, id, out var unit)) cells.Add(unit.Footprint);
                    }
                    break;
                case Pressed.Pending:
                    Preview.Run = RunKind.None;
                    cells.Add(pendingPick.Footprint);
                    break;
                case Pressed.Run:
                    Preview.Run = runKind;
                    cells.Add(DemolishPlan.RunFootprint(pressLevel, pressX, currentX));
                    break;
                default:
                    Preview.Run = hoverPick.Run;
                    if (hovering && hoverPick.Kind != PickKind.None) cells.Add(hoverPick.Footprint);
                    break;
            }
        }

        void ClearPreview()
        {
            Preview.List.Clear();
            Preview.Run = RunKind.None;
        }

        void SetHover(CellPoint at)
        {
            hovering = true;
            hoverX = at.Column;
            hoverLevel = at.Level;
        }
    }
}

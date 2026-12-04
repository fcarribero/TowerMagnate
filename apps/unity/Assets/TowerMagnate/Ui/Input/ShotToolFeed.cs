using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Engine.Shared;
using UnityEngine;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Feeds a shot's pointer and drag to a BuildInput or DemolishInput for the current tool, so the
    /// shots show ghosts, runs and the Topadora's frames without input devices, and hands that tool's
    /// preview to the GhostLabelPresenter. Nothing is released, so nothing is sent. ToolInput (Task 15)
    /// registers the driver's pointer and drag handlers again and replaces this, so there is one state
    /// machine per tool.
    /// </summary>
    internal sealed class ShotToolFeed
    {
        readonly TowerBootstrap bootstrap;
        readonly BuildBarPresenter buildBar;
        readonly GhostLabelPresenter ghost;
        readonly Func<Command, string?> check;
        readonly Func<Command, double> cost;
        readonly Func<int, int> lobbyHeightAt;
        IToolInput? input;

        public ShotToolFeed(TowerBootstrap bootstrap, BuildBarPresenter buildBar, GhostLabelPresenter ghost)
        {
            this.bootstrap = bootstrap != null ? bootstrap : throw new ArgumentNullException(nameof(bootstrap));
            this.buildBar = buildBar ?? throw new ArgumentNullException(nameof(buildBar));
            this.ghost = ghost ?? throw new ArgumentNullException(nameof(ghost));
            check = Check;
            cost = Cost;
            lobbyHeightAt = LobbyHeightAt;
        }

        /// <summary>The state machine of the current tool, or null for the Lupa and the Manito.</summary>
        public IToolInput? Input => input;

        /// <summary>A new state machine for the tool (BuildBarPresenter.ToolChanged).</summary>
        public void UseTool(string toolId)
        {
            input = null;
            BuildPreview? buildPreview = null;
            DemolishPreview? demolishPreview = null;
            switch (BuildPlan.ModeOf(toolId))
            {
                case BuildMode.Drag:
                case BuildMode.Shaft:
                case BuildMode.Click:
                    var build = new BuildInput(toolId, check, () => buildBar.LobbyHeight, cost, lobbyHeightAt);
                    buildPreview = build.Preview;
                    input = build;
                    break;
                case BuildMode.Demolish:
                    var demolish = new DemolishInput(RunningFrame, () => bootstrap.RenderClock.RenderStep);
                    demolishPreview = demolish.Preview;
                    input = demolish;
                    break;
            }
            ghost.Track(buildPreview, demolishPreview);
        }

        /// <summary>Before each shot: a fresh state machine for the tool, and no pointer.</summary>
        public void Reset()
        {
            ghost.PointerWorld = null;
            UseTool(buildBar.CurrentTool);
        }

        /// <summary>The shot's pointer: a hover at the world point (x, y).</summary>
        public void Pointer(float x, float y)
        {
            ghost.PointerWorld = new Vector2(x, y);
            if (input == null) return;
            if (TryCell(x, y, out var at)) input.Move(at);
            else Leave();
        }

        /// <summary>The shot's drag: a press at the first world point, held at the second.</summary>
        public void Drag(float x0, float y0, float x1, float y1)
        {
            ghost.PointerWorld = new Vector2(x1, y1);
            if (input == null || !TryCell(x0, y0, out var from)) return;
            input.Press(from);
            if (TryCell(x1, y1, out var to)) input.Move(to);
        }

        void Leave()
        {
            if (input is BuildInput build) build.Leave();
            else if (input is DemolishInput demolish) demolish.Leave();
        }

        /// <summary>The cell under a world point on the tower front, false outside the map.</summary>
        static bool TryCell(float x, float y, out CellPoint at)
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

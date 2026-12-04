using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The end of a shaft the Manito holds.</summary>
    public enum ShaftEnd
    {
        Top,
        Bottom,
    }

    /// <summary>The shaft as it would be with the grabbed end let go at the pointer. Written in place.</summary>
    public sealed class ShaftPreview
    {
        /// <summary>A shaft is held.</summary>
        public bool Visible;
        /// <summary>The shaft's columns and levels; the levels it has now while the end crosses the other one.</summary>
        public CellRect Footprint;
        /// <summary>How many levels the shaft would serve, level 0 not counted.</summary>
        public int Levels;
        public bool Ok;
        /// <summary>The engine's error code when not Ok; null for a flip, which the engine never sees.</summary>
        public string? Error;
    }

    /// <summary>
    /// The Manito: takes hold of a shaft by the end closer to the press (the spec's "press near a shaft
    /// end"; the web's grabShaft of buildPlan.ts takes only the base or the top level itself), moves
    /// that end up and down by as many levels as the pointer moves, and on release gives the resize
    /// that serves the new levels (commandForResize). A press anywhere on the shaft, its pit under the
    /// base or its machine room over the top counts; the middle level of an odd shaft takes the top. A
    /// one-level shaft has both ends on the same cell, so it grows the way it is dragged. An express
    /// shaft's end goes to the nearest express stop.
    /// </summary>
    public sealed class ShaftGrab
    {
        readonly Func<Command, string?>? check;
        readonly ResizeShaftCommand scratch = new ResizeShaftCommand();
        int releaseLevel;
        /// <summary>The grabbed end's dense index minus the press's: the end keeps this distance from the pointer.</summary>
        int offset;

        /// <param name="check">The placement check of the current frame (PlacementCheck.Check), or null to use the height limit alone.</param>
        public ShaftGrab(Func<Command, string?>? check = null)
        {
            this.check = check;
        }

        public bool Active { get; private set; }
        public string? ShaftId { get; private set; }
        public int ShaftType { get; private set; }
        public int X { get; private set; }
        public int Bottom { get; private set; }
        public int Top { get; private set; }
        public ShaftEnd End { get; private set; }

        public ShaftPreview Preview { get; } = new ShaftPreview();

        /// <summary>Takes hold of the shaft under the point, or whose pit or machine room is under it, by the closer end.</summary>
        public bool TryGrab(CellPoint at, LayoutSnapshot layout)
        {
            Cancel();
            var index = BuildPlan.ShaftIndexAt(layout, at.Column, at.Level, 1);
            if (index < 0) return false;
            var shaft = layout.Shafts[index];
            var pressIndex = WorldMap.LevelIndex(at.Level);
            var bottomIndex = WorldMap.LevelIndex(shaft.Bottom);
            var topIndex = WorldMap.LevelIndex(shaft.Top);
            // Nearer the base takes the base; a tie (and a one-level shaft) takes the top.
            End = pressIndex - bottomIndex < topIndex - pressIndex ? ShaftEnd.Bottom : ShaftEnd.Top;
            var endLevel = End == ShaftEnd.Top ? shaft.Top : shaft.Bottom;
            offset = WorldMap.LevelIndex(endLevel) - pressIndex;
            Active = true;
            ShaftId = shaft.Id;
            ShaftType = shaft.Type;
            X = shaft.X;
            Bottom = shaft.Bottom;
            Top = shaft.Top;
            releaseLevel = endLevel;
            Show();
            return true;
        }

        public void Move(CellPoint at)
        {
            if (!Active || at.Level == 0) return;
            var index = Math.Max(0, Math.Min(LayoutSnapshot.LevelCount - 1, WorldMap.LevelIndex(at.Level) + offset));
            var level = WorldMap.LevelOfIndex(index);
            if (level == releaseLevel) return;
            releaseLevel = level;
            Show();
        }

        /// <summary>The resize for the level last moved to, or null when nothing changes or the end crossed the other one.</summary>
        public ResizeShaftCommand? Release()
        {
            if (!Active) return null;
            var id = ShaftId!;
            var resized = TryResize(out var span);
            Cancel();
            if (!resized) return null;
            return new ResizeShaftCommand { ShaftId = id, Bottom = span.Bottom, Top = span.Top };
        }

        public void Cancel()
        {
            Active = false;
            ShaftId = null;
            Preview.Visible = false;
            Preview.Error = null;
        }

        /// <summary>The span with the grabbed end at the release level; false when it is flipped or unchanged.</summary>
        bool TryResize(out ShaftSpan span)
        {
            if (!ResizedSpan(out span)) return false;
            return span.Bottom != Bottom || span.Top != Top;
        }

        /// <summary>resizedSpan of buildPlan.ts: false when the end crosses the other one.</summary>
        bool ResizedSpan(out ShaftSpan span)
        {
            var level = ShaftType == 2 ? BuildPlan.SnapExpressLevel(releaseLevel) : releaseLevel;
            var oneLevel = Bottom == Top;
            var movesBottom = oneLevel ? WorldMap.LevelIndex(level) < WorldMap.LevelIndex(Bottom) : End == ShaftEnd.Bottom;
            var bottom = movesBottom ? level : Bottom;
            var top = movesBottom ? Top : level;
            var floors = WorldMap.LevelIndex(top) - WorldMap.LevelIndex(bottom) + 1;
            span = new ShaftSpan(bottom, top, floors);
            return floors >= 1;
        }

        void Show()
        {
            var flipped = !ResizedSpan(out var span);
            var shown = flipped ? BuildPlan.SpanOf(Bottom, Top) : span;
            Preview.Visible = true;
            Preview.Footprint = new CellRect(X, shown.Bottom, BuildPlan.ShaftWidth(ShaftType), shown.Floors);
            Preview.Levels = shown.Floors;
            if (flipped)
            {
                Preview.Ok = false;
                Preview.Error = null;
                return;
            }
            var max = BuildPlan.ShaftMaxFloors(ShaftType);
            string? error = max > 0 && span.Floors > max ? ErrorCodes.ShaftTooTall : null;
            if (error == null && check != null && (span.Bottom != Bottom || span.Top != Top))
            {
                scratch.ShaftId = ShaftId!;
                scratch.Bottom = span.Bottom;
                scratch.Top = span.Top;
                error = check(scratch);
            }
            Preview.Ok = error == null;
            Preview.Error = error;
        }
    }
}

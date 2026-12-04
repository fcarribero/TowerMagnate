using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>How a tool is used on the tower (BuildMode of buildPlan.ts).</summary>
    public enum BuildMode
    {
        /// <summary>The Lupa and anything that sends nothing.</summary>
        None,
        /// <summary>Floor and lobby: press, drag along the level, release.</summary>
        Drag,
        /// <summary>Elevators: press on one end level, drag to the other.</summary>
        Shaft,
        /// <summary>The Manito: grab a shaft end and drag it.</summary>
        Hand,
        /// <summary>Units, stairs and escalators: a click builds one.</summary>
        Click,
        /// <summary>The Topadora.</summary>
        Demolish,
    }

    /// <summary>The levels a shaft serves, bottom first, and how many there are with level 0 not counted.</summary>
    public readonly struct ShaftSpan : IEquatable<ShaftSpan>
    {
        public readonly int Bottom;
        public readonly int Top;
        public readonly int Floors;

        public ShaftSpan(int bottom, int top, int floors)
        {
            Bottom = bottom;
            Top = top;
            Floors = floors;
        }

        public bool Equals(ShaftSpan other) => Bottom == other.Bottom && Top == other.Top && Floors == other.Floors;

        public override bool Equals(object? obj) => obj is ShaftSpan other && Equals(other);

        public override int GetHashCode() => (Bottom * 397 ^ Top) * 397 ^ Floors;

        public override string ToString() => Bottom + ".." + Top + " (" + Floors + ")";
    }

    /// <summary>
    /// Port of the web's buildPlan.ts: which commands a build tool sends for a click, a drag or a shaft
    /// drag, and the catalog facts the tools need (widths, shaft limits and prices). Shaft types are
    /// indexes into Units.ShaftTypes (0 standard, 1 service, 2 express), as ShaftVisual.Type.
    /// </summary>
    public static class BuildPlan
    {
        const int ExpressType = 2;
        const int MainLobbyLevel = 1;

        static readonly int[] ShaftWidths = new int[Units.ShaftTypes.Length];
        static readonly int[] ShaftMaxLevels = new int[Units.ShaftTypes.Length];
        static readonly double[] ShaftPrices = new double[Units.ShaftTypes.Length];
        static readonly double[] SkyLobbyLevels = Balance.TowerLayout.SkyLobbyFloors;

        static BuildPlan()
        {
            for (var type = 0; type < Units.ShaftTypes.Length; type++)
            {
                var definition = Balance.UnitCatalog[Units.ShaftUnitTypes[Units.ShaftTypes[type]]];
                ShaftWidths[type] = (int)definition.Width;
                ShaftMaxLevels[type] = definition.Height is ShaftHeight height && height.MaxFloorsServed.HasValue ? (int)height.MaxFloorsServed.Value : 0;
                ShaftPrices[type] = definition.Cost is ShaftCost cost ? cost.ShaftAmount + cost.PerCarAmount : 0;
            }
        }

        public static BuildMode ModeOf(string tool)
        {
            if (tool == ToolIds.Floor || tool == ToolIds.Lobby) return BuildMode.Drag;
            if (ShaftTypeOfTool(tool) >= 0) return BuildMode.Shaft;
            if (tool == ToolIds.Hand) return BuildMode.Hand;
            if (tool == ToolIds.Bulldozer) return BuildMode.Demolish;
            if (tool == ToolIds.Inspect) return BuildMode.None;
            return Balance.UnitCatalog.ContainsKey(tool) ? BuildMode.Click : BuildMode.None;
        }

        /// <summary>The shaft type an elevator tool builds, or -1 for any other tool.</summary>
        public static int ShaftTypeOfTool(string tool)
        {
            for (var type = 0; type < Units.ShaftTypes.Length; type++)
            {
                if (Units.ShaftUnitTypes[Units.ShaftTypes[type]] == tool) return type;
            }
            return -1;
        }

        /// <summary>Stairs and escalators, which a click builds as transport.</summary>
        public static bool IsTransportTool(string tool) => tool == "stairs" || tool == "escalator";

        /// <summary>True for the click tools that place a unit (not stairs or escalators), which a held drag repeats.</summary>
        public static bool RepeatsOnDrag(string tool) => ModeOf(tool) == BuildMode.Click && !IsTransportTool(tool);

        public static Command? CommandForClick(string tool, int x, int level)
        {
            if (ModeOf(tool) != BuildMode.Click) return null;
            if (IsTransportTool(tool)) return new BuildTransportCommand { TransportType = tool, X = x, Level = level };
            return new BuildUnitCommand { UnitType = tool, X = x, Level = level };
        }

        /// <summary>The slot of the unit-width grid that starts at pressX and holds column x; negative to the left.</summary>
        public static int SlotIndex(int pressX, int x, int width) => (int)Math.Floor((x - pressX) / (double)width);

        /// <summary>
        /// The columns where the next units go when the pointer reaches currentX while a drag that began
        /// at pressX has built the slots builtMin..builtMax (0 is the pressed one), added to `into` in the
        /// order they are reached. Slots are exactly adjacent; nothing is added for slots already built.
        /// </summary>
        public static void AdjacentSlots(int pressX, int currentX, int width, int builtMin, int builtMax, List<int> into)
        {
            var target = SlotIndex(pressX, currentX, width);
            for (var k = builtMax + 1; k <= target; k++) into.Add(pressX + k * width);
            for (var k = builtMin - 1; k >= target; k--) into.Add(pressX + k * width);
        }

        /// <summary>One run on the level where the press happened, from the press column to the release column.</summary>
        public static Command? CommandForDrag(string tool, int lobbyHeight, int pressX, int level, int releaseX)
        {
            var x0 = Math.Min(pressX, releaseX);
            var x1 = Math.Max(pressX, releaseX);
            if (tool == ToolIds.Floor) return new BuildFloorCommand { Level = level, X0 = x0, X1 = x1 };
            if (tool == ToolIds.Lobby) return new BuildLobbyCommand { Level = level, X0 = x0, X1 = x1, Height = lobbyHeight };
            return null;
        }

        /// <summary>The levels from the press to the release, bottom first, with level 0 not counted.</summary>
        public static ShaftSpan SpanOf(int pressLevel, int releaseLevel)
        {
            var pressedLower = WorldMap.LevelIndex(pressLevel) <= WorldMap.LevelIndex(releaseLevel);
            var bottom = pressedLower ? pressLevel : releaseLevel;
            var top = pressedLower ? releaseLevel : pressLevel;
            return new ShaftSpan(bottom, top, WorldMap.LevelIndex(top) - WorldMap.LevelIndex(bottom) + 1);
        }

        /// <summary>The most levels a shaft of this type serves, 0 when there is no limit.</summary>
        public static int ShaftMaxFloors(int shaftType) => ShaftMaxLevels[shaftType];

        /// <summary>What the engine charges for a new shaft: the empty shaft plus its first car.</summary>
        public static double ShaftCost(int shaftType) => ShaftPrices[shaftType];

        public static int ShaftWidth(int shaftType) => ShaftWidths[shaftType];

        /// <summary>A new shaft from the press level to the release level; an express shaft's ends go to its nearest stops.</summary>
        public static BuildShaftCommand? CommandForShaftDrag(string tool, int x, int pressLevel, int releaseLevel)
        {
            var type = ShaftTypeOfTool(tool);
            if (type < 0) return null;
            var span = ShaftDragSpan(type, pressLevel, releaseLevel);
            return new BuildShaftCommand { ShaftType = Units.ShaftTypes[type], X = x, Bottom = span.Bottom, Top = span.Top };
        }

        /// <summary>The span of a shaft drag: SpanOf, with both ends snapped to express stops for an express shaft.</summary>
        public static ShaftSpan ShaftDragSpan(int shaftType, int pressLevel, int releaseLevel) =>
            shaftType == ExpressType ? SpanOf(SnapExpressLevel(pressLevel), SnapExpressLevel(releaseLevel)) : SpanOf(pressLevel, releaseLevel);

        /// <summary>C-38: express cars stop only in basements, the main lobby and the sky lobbies.</summary>
        public static bool IsExpressStop(int level) =>
            (level < 0 && level > WorldMap.LowestLevel) || level == MainLobbyLevel || Array.IndexOf(SkyLobbyLevels, (double)level) >= 0;

        /// <summary>
        /// The express stop nearest to a level (the spec's "express ends snap to allowed stops"),
        /// counted in levels with level 0 skipped; the lower one on a tie. The subway level is not a stop.
        /// </summary>
        public static int SnapExpressLevel(int level)
        {
            if (IsExpressStop(level)) return level;
            var index = WorldMap.LevelIndex(level);
            var best = MainLobbyLevel;
            var bestDistance = int.MaxValue;
            for (var candidate = WorldMap.LowestLevel + 1; candidate <= WorldMap.HighestLevel; candidate++)
            {
                if (candidate == 0 || !IsExpressStop(candidate)) continue;
                var distance = Math.Abs(WorldMap.LevelIndex(candidate) - index);
                if (distance < bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>The id of the shaft whose columns and levels include the cell, or null.</summary>
        public static string? ShaftIdAt(LayoutSnapshot layout, int column, int level)
        {
            var index = ShaftIndexAt(layout, column, level, 0);
            return index < 0 ? null : layout.Shafts[index].Id;
        }

        /// <summary>
        /// The index in layout.Shafts of the shaft drawn on the cell, or -1. `margin` widens the levels at
        /// both ends: 1 takes in the pit under the bottom and the machine room over the top.
        /// </summary>
        internal static int ShaftIndexAt(LayoutSnapshot layout, int column, int level, int margin)
        {
            if (level == 0) return -1;
            var index = WorldMap.LevelIndex(level);
            var shafts = layout.Shafts;
            for (var i = 0; i < shafts.Length; i++)
            {
                var shaft = shafts[i];
                if (column < shaft.X || column >= shaft.X + ShaftWidths[shaft.Type]) continue;
                if (index >= WorldMap.LevelIndex(shaft.Bottom) - margin && index <= WorldMap.LevelIndex(shaft.Top) + margin) return i;
            }
            return -1;
        }

        /// <summary>The price paid to build a thing, as the catalog states it: a shaft without its car.</summary>
        public static double BuildPrice(string unitType)
        {
            if (!Balance.UnitCatalog.TryGetValue(unitType, out var definition)) return 0;
            return definition.Cost switch
            {
                ShaftCost shaft => shaft.ShaftAmount,
                PerUnitCost perUnit => perUnit.Amount,
                PerCellCost perCell => perCell.Amount,
                _ => 0,
            };
        }

        public static int WidthOf(string unitType) => Balance.UnitCatalog.TryGetValue(unitType, out var definition) ? (int)definition.Width : 1;

        public static int FloorsOf(string unitType) =>
            Balance.UnitCatalog.TryGetValue(unitType, out var definition) && definition.Height is FixedHeight height ? (int)height.Floors : 1;
    }
}

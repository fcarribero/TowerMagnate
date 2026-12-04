using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Port of the web's placementCheck.ts: the build checks of the engine, in the engine's order, read
    /// from a frame's layout so a ghost can be drawn green or red before the click. The answer is the
    /// engine's own error code, or null when the engine would accept. The engine still decides; this
    /// only predicts it, and PlacementParityTests holds it to the engine's answers.
    /// <para>
    /// Allocates nothing once warm: the cells of a layout are indexed on the first check against it,
    /// into a buffer the calling thread keeps (the main thread in the game, the test thread in tests).
    /// </para>
    /// </summary>
    public static class PlacementCheck
    {
        const int Columns = WorldMap.Columns;
        const int LevelCount = LayoutSnapshot.LevelCount;
        const int MainLobbyLevel = 1;
        const int LowestLevel = WorldMap.LowestLevel;
        const int HighestLevel = WorldMap.HighestLevel;
        const int MaxRamps = 9;
        const int MinShaftGap = 8;

        static readonly int LowestBuildableLevel = (int)Engine.Shared.Levels.LowestBuildableLevel;
        static readonly int TopFloorLevel = (int)Engine.Shared.Levels.TopFloorLevel;
        static readonly int CathedralBottomLevel = (int)Engine.Shared.Levels.CathedralBottomLevel;
        static readonly double[] SkyLobbyLevels = Balance.TowerLayout.SkyLobbyFloors;
        static readonly int TransportLimit = (int)Balance.TowerLimits["stairs-and-escalators"];
        static readonly int ShaftLimit = (int)Balance.TowerLimits["elevator-shafts"];
        static readonly double FloorPrice = PriceOf(Balance.UnitCatalog["floor"]);
        static readonly double LobbyPrice = PriceOf(Balance.UnitCatalog["lobby"]);
        static readonly double MinStairsGap = StairsSpacing.MinStairsGap;

        /// <summary>By ShaftVisual.Type (the order of Units.ShaftTypes): width, the most levels served (0 for no limit), and the price of a new shaft with its car.</summary>
        static readonly int[] ShaftWidths = new int[Engine.Shared.Units.ShaftTypes.Length];
        static readonly int[] ShaftMaxLevels = new int[Engine.Shared.Units.ShaftTypes.Length];
        static readonly double[] ShaftPrices = new double[Engine.Shared.Units.ShaftTypes.Length];

        // Cell marks of the index: the structure under the cell, ruins, then what covers the cell. A ruin
        // keeps the floor or lobby it stands on, as the engine does (structure and occupants are apart).
        const byte FloorMark = 1;
        const byte LobbyMark = 2;
        const byte RuinsMark = 4;
        const byte UnitMark = 8;
        const byte FootprintMark = 16;
        const byte LandingMark = 32;
        /// <summary>Grid.StructureAt is not null: floor or lobby, ruined or not.</summary>
        const byte RowMarks = FloorMark | LobbyMark;
        /// <summary>Structure.HasStructure: floor, lobby, or a unit or site over the cell.</summary>
        const byte StructureMarks = RowMarks | UnitMark;
        /// <summary>backOccupied: ruins or a unit or site.</summary>
        const byte BackMarks = RuinsMark | UnitMark;

        static PlacementCheck()
        {
            for (var type = 0; type < Engine.Shared.Units.ShaftTypes.Length; type++)
            {
                var definition = Balance.UnitCatalog[Engine.Shared.Units.ShaftUnitTypes[Engine.Shared.Units.ShaftTypes[type]]];
                ShaftWidths[type] = (int)definition.Width;
                ShaftMaxLevels[type] = definition.Height is ShaftHeight height && height.MaxFloorsServed.HasValue ? (int)height.MaxFloorsServed.Value : 0;
                ShaftPrices[type] = definition.Cost is ShaftCost cost ? cost.ShaftAmount + cost.PerCarAmount : 0;
            }
        }

        /// <summary>Tools that place one fixed-size thing with a click: units, stairs and escalators (isGhostTool).</summary>
        public static bool IsGhostTool(string type) =>
            Balance.UnitCatalog.TryGetValue(type, out var definition) &&
            definition.Height is FixedHeight && definition.Category != "structure" && definition.Cost is PerUnitCost;

        /// <summary>
        /// The engine's answer to a build command on this frame: null when it would accept, else its
        /// error code. Covers buildUnit, buildTransport, buildFloor, buildLobby, buildShaft and
        /// resizeShaft; any other command gives null.
        /// </summary>
        public static string? Check(Command command, in PlacementInput input)
        {
            switch (command)
            {
                case BuildUnitCommand unit: return UnitProblem(unit, input);
                case BuildTransportCommand transport: return TransportProblem(transport, input);
                case BuildFloorCommand floor: return FloorProblem(floor, input);
                case BuildLobbyCommand lobby: return LobbyProblem(lobby, input);
                case BuildShaftCommand shaft: return NewShaftProblem(shaft, input);
                case ResizeShaftCommand resize: return ResizeProblem(resize, input);
                default: return null;
            }
        }

        /// <summary>
        /// What the engine would charge for a build command on this frame, the amount its funds check
        /// compares with the cash: a unit with the floor it lays under itself, the new cells of a floor
        /// run, the new cells of a lobby run times its height, a new shaft with its first car, stairs or
        /// an escalator. 0 for anything else and for a command off the grid.
        /// </summary>
        public static double Cost(Command command, in PlacementInput input)
        {
            switch (command)
            {
                case BuildUnitCommand unit:
                    {
                        var definition = PlaceableDefinition(unit.UnitType);
                        if (definition == null || !IsInteger(unit.Level) || !IsInteger(unit.X) || !IsLevel(unit.Level)) return 0;
                        var row = WorldMap.LevelIndex((int)unit.Level);
                        var x0 = (int)unit.X;
                        var x1 = x0 + (int)definition.Width - 1;
                        var index = IndexOf(input.Layout);
                        var newFloor = 0;
                        for (var x = Math.Max(0, x0); x <= Math.Min(Columns - 1, x1); x++)
                        {
                            if (!index.HasStructure(row, x)) newFloor++;
                        }
                        return PriceOf(definition) + newFloor * FloorPrice;
                    }
                case BuildTransportCommand transport:
                    return transport.TransportType != null && Balance.UnitCatalog.TryGetValue(transport.TransportType, out var stairs) ? PriceOf(stairs) : 0;
                case BuildFloorCommand floor:
                    {
                        if (!IsInteger(floor.Level) || !IsLevel(floor.Level) || !IsInteger(floor.X0) || !IsInteger(floor.X1)) return 0;
                        var row = WorldMap.LevelIndex((int)floor.Level);
                        var index = IndexOf(input.Layout);
                        var count = 0;
                        for (var x = Math.Max(0, (int)floor.X0); x <= Math.Min(Columns - 1, (int)floor.X1); x++)
                        {
                            if (!index.Has(row, x, StructureMarks | RuinsMark)) count++;
                        }
                        return count * FloorPrice;
                    }
                case BuildLobbyCommand lobby:
                    {
                        if (!IsInteger(lobby.Level) || !IsLevel(lobby.Level) || !IsInteger(lobby.X0) || !IsInteger(lobby.X1)) return 0;
                        var row = WorldMap.LevelIndex((int)lobby.Level);
                        var topRow = Math.Min(row + (int)lobby.Height - 1, LevelCount - 1);
                        var index = IndexOf(input.Layout);
                        var count = 0;
                        for (var x = Math.Max(0, (int)lobby.X0); x <= Math.Min(Columns - 1, (int)lobby.X1); x++)
                        {
                            if (!index.Has(row, x, LobbyMark)) count++;
                        }
                        return count * (topRow - row + 1) * LobbyPrice;
                    }
                case BuildShaftCommand shaft:
                    {
                        var type = shaft.ShaftType == null ? -1 : Array.IndexOf(Engine.Shared.Units.ShaftTypes, shaft.ShaftType);
                        return type < 0 ? 0 : ShaftPrices[type];
                    }
                default:
                    return 0;
            }
        }

        // ---- Units ----

        /// <summary>The unit types buildUnit takes (PlaceableDefinition of BuildUnit): a fixed height and a price per unit, not structure or transport.</summary>
        static UnitDefinition? PlaceableDefinition(string? type)
        {
            if (type == null || !Balance.UnitCatalog.TryGetValue(type, out var definition)) return null;
            switch (type)
            {
                case "floor":
                case "lobby":
                case "stairs":
                case "escalator":
                case "standard-elevator":
                case "service-elevator":
                case "express-elevator":
                    return null;
            }
            return definition.Height is FixedHeight && definition.Cost is PerUnitCost ? definition : null;
        }

        static string? UnitProblem(BuildUnitCommand build, in PlacementInput input)
        {
            var definition = PlaceableDefinition(build.UnitType);
            if (definition == null || !IsInteger(build.X) || !IsInteger(build.Level)) return ErrorCodes.InvalidCommand;
            if (input.Money < 0) return ErrorCodes.NegativeBalance;
            if (input.Stars < definition.UnlockStars) return ErrorCodes.StarLocked;
            if (definition.Type == "security" && input.BombActive) return ErrorCodes.BombEventActive;
            var index = IndexOf(input.Layout);
            if (index.LimitReached(definition)) return ErrorCodes.LimitReached;
            var bounds = LevelProblem(build.Level);
            if (bounds != null) return bounds;

            var width = (int)definition.Width;
            if (!IsColumn(build.X) || !IsColumn(build.X + width - 1)) return ErrorCodes.OutOfBounds;
            var x0 = (int)build.X;
            var x1 = x0 + width - 1;
            var bottom = (int)build.Level;
            var bottomRow = WorldMap.LevelIndex(bottom);
            var topRow = bottomRow + FloorsOf(definition) - 1;
            if (topRow >= LevelCount) return ErrorCodes.OutOfBounds;
            var top = WorldMap.LevelOfIndex(topRow);

            var zone = ZoneProblem(definition.Placement.Zone, bottom, top, bottomRow, topRow);
            if (zone != null) return zone;
            for (var row = bottomRow; row <= topRow; row++)
            {
                if (index.Any(row, x0, x1, BackMarks | LobbyMark)) return ErrorCodes.CellOccupied;
            }
            if (definition.Placement.Zone == "rooftop")
            {
                // The level right above the top row (top + 1, as the engine's IsOpenAbove counts it).
                var aboveRow = WorldMap.LevelIndex(top + 1);
                if (index.Any(aboveRow, x0, x1, 0xff) || ShaftAt(input.Layout, aboveRow, x0, x1, null)) return ErrorCodes.RooftopOnly;
            }
            var anchorRow = bottom < 0 ? topRow : bottomRow;
            for (var x = x0; x <= x1; x++)
            {
                if (!index.IsSupported(anchorRow, x)) return ErrorCodes.NoSupport;
            }
            var rule = BasementRuleProblem(definition.Type, x0, bottomRow, index);
            if (rule != null) return rule;
            var newFloor = 0;
            for (var x = x0; x <= x1; x++)
            {
                if (!index.HasStructure(bottomRow, x)) newFloor++;
            }
            return FundsProblem(PriceOf(definition) + newFloor * FloorPrice, input.Money);
        }

        /// <summary>C-50 first, then C-06, C-07, C-08 and C-24 to C-26, as the engine orders them.</summary>
        static string? ZoneProblem(string zone, int bottom, int top, int bottomRow, int topRow)
        {
            if (zone == "lowest-basement") return bottom == LowestBuildableLevel ? null : ErrorCodes.SubwayPosition;
            if (bottom < 0 && top > 0) return ErrorCodes.SpansGround;
            var lobbyRow = WorldMap.LevelIndex(MainLobbyLevel);
            if (bottomRow <= lobbyRow && lobbyRow <= topRow) return ErrorCodes.LobbyLevelOnly;
            switch (zone)
            {
                case "above-ground":
                case "rooftop":
                    if (bottom < 0 || top > TopFloorLevel) return ErrorCodes.AboveGroundOnly;
                    break;
                case "basement":
                    if (bottom > 0) return ErrorCodes.BasementOnly;
                    break;
                case "above-top-floor":
                    return bottom == CathedralBottomLevel ? null : ErrorCodes.CathedralPosition;
            }
            return top >= CathedralBottomLevel ? ErrorCodes.CathedralLevelOnly : null;
        }

        /// <summary>Parking ramp and recycling center rules of construction.md 6.2 to 6.4 (BasementRules).</summary>
        static string? BasementRuleProblem(string type, int x, int bottomRow, LayoutIndex index)
        {
            if (type == "parking-ramp") return index.Ramps < MaxRamps ? null : ErrorCodes.LimitReached;
            if (type != "recycling-center" || index.RecyclingCount == 0) return null;
            for (var center = 0; center < index.RecyclingCount; center++)
            {
                if (RecyclingAdjacent(index.RecyclingX[center], index.RecyclingRow[center], x, bottomRow)) return null;
            }
            return ErrorCodes.RecyclingNotAdjacent;
        }

        /// <summary>C-49: two recycling center footprints that meet side by side or one right above the other.</summary>
        static bool RecyclingAdjacent(int ax, int aRow, int bx, int bRow)
        {
            var definition = Balance.UnitCatalog["recycling-center"];
            var width = (int)definition.Width;
            var floors = FloorsOf(definition);
            int aEnd = ax + width - 1, bEnd = bx + width - 1;
            int aTop = aRow + floors - 1, bTop = bRow + floors - 1;
            var sharesLevel = aRow <= bTop && bRow <= aTop;
            var sharesColumn = ax <= bEnd && bx <= aEnd;
            var sideBySide = sharesLevel && (aEnd + 1 == bx || bEnd + 1 == ax);
            var stacked = sharesColumn && (aTop + 1 == bRow || bTop + 1 == aRow);
            return sideBySide || stacked;
        }

        // ---- Stairs and escalators ----

        /// <summary>
        /// Stairs and escalators are in the front layer: they pass over units and lobby rows, but not over
        /// another footprint or a shaft. Floor on both levels, a landing that is not another transport's
        /// landing, and stairs keep a gap from other stairs on their level (BuildTransport).
        /// </summary>
        static string? TransportProblem(BuildTransportCommand build, in PlacementInput input)
        {
            var type = build.TransportType;
            if ((type != "stairs" && type != "escalator") || !IsInteger(build.X) || !IsInteger(build.Level)) return ErrorCodes.InvalidCommand;
            if (input.Money < 0) return ErrorCodes.NegativeBalance;
            var layout = input.Layout;
            if (layout.Transports.Length >= TransportLimit) return ErrorCodes.LimitReached;
            var bounds = LevelProblem(build.Level);
            if (bounds != null) return bounds;
            var definition = Balance.UnitCatalog[type];
            var width = (int)definition.Width;
            if (!IsColumn(build.X) || !IsColumn(build.X + width - 1)) return ErrorCodes.OutOfBounds;
            var level = (int)build.Level;
            var row = WorldMap.LevelIndex(level);
            if (row + 1 >= LevelCount) return ErrorCodes.OutOfBounds;
            var x0 = (int)build.X;
            var x1 = x0 + width - 1;

            var index = IndexOf(layout);
            if (index.Any(row, x0, x1, FootprintMark) || ShaftAt(layout, row, x0, x1, null)) return ErrorCodes.CellOccupied;
            if (!index.All(row, x0, x1, RowMarks)) return ErrorCodes.NoFloor;
            var landing = row + 1;
            if (!index.All(landing, x0, x1, RowMarks) || ShaftAt(layout, landing, x0, x1, null) || index.Any(landing, x0, x1, LandingMark))
            {
                return ErrorCodes.TransportLanding;
            }
            if (type == "stairs" && StairsTooClose(layout.Transports, x0, width, level)) return ErrorCodes.StairsTooClose;
            return FundsProblem(PriceOf(definition), input.Money);
        }

        /// <summary>StairsSpacing.StairsTooClose over the stairs of the layout.</summary>
        static bool StairsTooClose(TransportVisual[] transports, int x, int width, int level)
        {
            foreach (var other in transports)
            {
                if (other.Type != 0 || other.Level != level) continue;
                var gap = x < other.X ? other.X - (x + width) : x - (other.X + width);
                if (gap < MinStairsGap) return true;
            }
            return false;
        }

        // ---- Floor and lobby ----

        /// <summary>The floor tool dragged over x0..x1 of a level (BuildFloor).</summary>
        static string? FloorProblem(BuildFloorCommand build, in PlacementInput input)
        {
            if (!IsInteger(build.Level) || !IsInteger(build.X0) || !IsInteger(build.X1) || build.X1 < build.X0) return ErrorCodes.InvalidCommand;
            if (input.Money < 0) return ErrorCodes.NegativeBalance;
            var bounds = SpanProblem(build.Level, build.X0, build.X1);
            if (bounds != null) return bounds;
            var level = (int)build.Level;
            if (level == MainLobbyLevel) return ErrorCodes.LobbyLevelOnly;
            if (level > CathedralBottomLevel) return ErrorCodes.CathedralLevelOnly;

            var index = IndexOf(input.Layout);
            var row = WorldMap.LevelIndex(level);
            int x0 = (int)build.X0, x1 = (int)build.X1;
            // BuildFloor's new columns: no structure and nothing in the back layer (a unit, a site or ruins).
            var count = 0;
            for (var x = x0; x <= x1; x++)
            {
                if (!index.Has(row, x, StructureMarks | RuinsMark)) count++;
            }
            if (count == 0) return ErrorCodes.NothingToBuild;
            for (var x = x0; x <= x1; x++)
            {
                if (!index.Has(row, x, StructureMarks | RuinsMark) && !index.IsSupported(row, x)) return ErrorCodes.NoSupport;
            }
            return FundsProblem(count * FloorPrice, input.Money);
        }

        /// <summary>The lobby tool dragged over x0..x1 of a level with a height (BuildLobby).</summary>
        static string? LobbyProblem(BuildLobbyCommand build, in PlacementInput input)
        {
            var height = build.Height;
            if (!IsInteger(build.Level) || !IsInteger(build.X0) || !IsInteger(build.X1) || build.X1 < build.X0 ||
                (height != 1 && height != 2 && height != 3))
            {
                return ErrorCodes.InvalidCommand;
            }
            if (input.Money < 0) return ErrorCodes.NegativeBalance;
            var bounds = SpanProblem(build.Level, build.X0, build.X1);
            if (bounds != null) return bounds;
            var level = (int)build.Level;
            var isMain = level == MainLobbyLevel;
            if (!isMain && Array.IndexOf(SkyLobbyLevels, build.Level) < 0) return ErrorCodes.LobbyFloorNotAllowed;

            var index = IndexOf(input.Layout);
            var row = WorldMap.LevelIndex(level);
            var topRow = Math.Min(row + (int)height - 1, LevelCount - 1);
            int x0 = (int)build.X0, x1 = (int)build.X1;
            var count = 0;
            for (var x = x0; x <= x1; x++)
            {
                if (index.Has(row, x, LobbyMark)) continue;
                count++;
                for (var lobbyRow = row; lobbyRow <= topRow; lobbyRow++)
                {
                    if (index.Has(lobbyRow, x, BackMarks)) return ErrorCodes.CellOccupied;
                }
            }
            if (count == 0) return ErrorCodes.NothingToBuild;
            for (var x = x0; x <= x1; x++)
            {
                if (!index.Has(row, x, LobbyMark) && !index.IsSupported(row, x)) return ErrorCodes.NoSupport;
            }
            var existing = row < input.LobbyHeights.Count ? input.LobbyHeights[row] : 0;
            if (existing != 0 && existing != height) return ErrorCodes.LobbyHeightMismatch;
            if (isMain && index.MainLobbyFirst >= 0 && !(x0 <= index.MainLobbyLast + 1 && x1 >= index.MainLobbyFirst - 1))
            {
                return ErrorCodes.LobbyNotContiguous;
            }
            return FundsProblem(count * (topRow - row + 1) * LobbyPrice, input.Money);
        }

        // ---- Elevator shafts ----

        static string? NewShaftProblem(BuildShaftCommand build, in PlacementInput input)
        {
            var type = build.ShaftType == null ? -1 : Array.IndexOf(Engine.Shared.Units.ShaftTypes, build.ShaftType);
            if (type < 0 || !IsInteger(build.X) || !IsInteger(build.Bottom) || !IsInteger(build.Top) || build.Bottom > build.Top)
            {
                return ErrorCodes.InvalidCommand;
            }
            if (input.Money < 0) return ErrorCodes.NegativeBalance;
            if (input.Layout.Shafts.Length >= ShaftLimit) return ErrorCodes.LimitReached;
            return ShaftRangeProblem(type, build.X, build.Bottom, build.Top, input, null) ?? FundsProblem(ShaftPrices[type], input.Money);
        }

        static string? ResizeProblem(ResizeShaftCommand resize, in PlacementInput input)
        {
            if (resize.ShaftId == null || !IsInteger(resize.Bottom) || !IsInteger(resize.Top) || resize.Bottom > resize.Top) return ErrorCodes.InvalidCommand;
            if (input.Money < 0) return ErrorCodes.NegativeBalance;
            var shafts = input.Layout.Shafts;
            var found = -1;
            for (var i = 0; i < shafts.Length; i++)
            {
                if (shafts[i].Id == resize.ShaftId) found = i;
            }
            if (found < 0) return ErrorCodes.UnknownEntity;
            var shaft = shafts[found];
            var range = ShaftRangeProblem(shaft.Type, shaft.X, resize.Bottom, resize.Top, input, shaft.Id);
            if (range != null) return range;
            return StrandsRiders(shaft.Id, (int)resize.Bottom, (int)resize.Top, input) ? ErrorCodes.ShaftInUse : null;
        }

        /// <summary>
        /// Shafts.ShaftRangeError: both end levels, the express stops, free cells, floor behind a new
        /// shaft, the height cap and the spacing. `self` is the shaft being resized, null for a new one.
        /// </summary>
        static string? ShaftRangeProblem(int type, double x, double bottomLevel, double topLevel, in PlacementInput input, string? self)
        {
            var width = ShaftWidths[type];
            var bounds = LevelProblem(bottomLevel) ?? LevelProblem(topLevel);
            if (bounds != null) return bounds;
            if (bottomLevel < LowestBuildableLevel || topLevel > CathedralBottomLevel) return ErrorCodes.OutOfBounds;
            if (!IsColumn(x) || !IsColumn(x + width - 1)) return ErrorCodes.OutOfBounds;
            int bottom = (int)bottomLevel, top = (int)topLevel;
            if (type == 2 && !(IsExpressStop(bottom) && IsExpressStop(top))) return ErrorCodes.ExpressStopNotAllowed;

            var layout = input.Layout;
            var index = IndexOf(layout);
            var x0 = (int)x;
            var x1 = x0 + width - 1;
            int bottomRow = WorldMap.LevelIndex(bottom), topRow = WorldMap.LevelIndex(top);
            for (var row = bottomRow; row <= topRow; row++)
            {
                if (ShaftAt(layout, row, x0, x1, self) || index.Any(row, x0, x1, FootprintMark | LandingMark)) return ErrorCodes.CellOccupied;
            }
            // A resize may reach levels with no floor yet; only a new shaft needs structure (C-34).
            if (self == null)
            {
                for (var row = bottomRow; row <= topRow; row++)
                {
                    if (!index.All(row, x0, x1, RowMarks)) return ErrorCodes.NoFloor;
                }
            }
            var maxLevels = ShaftMaxLevels[type];
            if (maxLevels > 0 && topRow - bottomRow + 1 > maxLevels) return ErrorCodes.ShaftTooTall;
            foreach (var other in layout.Shafts)
            {
                if (self != null && other.Id == self) continue;
                if (bottom > other.Top || other.Bottom > top) continue;
                var gap = x0 < other.X ? other.X - (x0 + width) : x0 - (other.X + ShaftWidths[other.Type]);
                if (gap < MinShaftGap) return ErrorCodes.ShaftTooClose;
            }
            return null;
        }

        /// <summary>C-38: express cars stop only in basements, the main lobby and the sky lobbies.</summary>
        static bool IsExpressStop(int level) => level < 0 || level == MainLobbyLevel || Array.IndexOf(SkyLobbyLevels, (double)level) >= 0;

        /// <summary>A car of the shaft with riders that would end up outside bottom..top.</summary>
        static bool StrandsRiders(string shaftId, int bottom, int top, in PlacementInput input)
        {
            var number = PeopleViews.EntityNumber(shaftId, 's');
            var key = (uint)(number < 0 ? 0 : number);
            for (var i = 0; i < input.CarCount; i++)
            {
                var car = input.Cars[i];
                if (car.carKey / 16u != key || car.load == 0) continue;
                var level = WorldMap.LevelOfIndex((int)Math.Round(car.toY / WorldMap.FloorHeight) + 10);
                if (level < bottom || level > top) return true;
            }
            return false;
        }

        /// <summary>A shaft other than `self` over columns x0..x1 of the row.</summary>
        static bool ShaftAt(LayoutSnapshot layout, int row, int x0, int x1, string? self)
        {
            foreach (var shaft in layout.Shafts)
            {
                if (self != null && shaft.Id == self) continue;
                if (shaft.X > x1 || shaft.X + ShaftWidths[shaft.Type] - 1 < x0) continue;
                if (row >= WorldMap.LevelIndex(shaft.Bottom) && row <= WorldMap.LevelIndex(shaft.Top)) return true;
            }
            return false;
        }

        // ---- Shared ----

        static bool IsInteger(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && Math.Floor(value) == value;

        static bool IsColumn(double x) => IsInteger(x) && x >= 0 && x <= Columns - 1;

        static bool IsLevel(double level) => IsInteger(level) && level != 0 && level >= LowestLevel && level <= HighestLevel;

        /// <summary>Grid.LevelError: the subway tunnel level is reserved, anything off the grid is out of bounds.</summary>
        static string? LevelProblem(double level)
        {
            if (level == LowestLevel) return ErrorCodes.LevelReserved;
            return IsLevel(level) ? null : ErrorCodes.OutOfBounds;
        }

        /// <summary>Grid.SpanError for a run of cells on one level (x0 &lt;= x1 is checked before).</summary>
        static string? SpanProblem(double level, double x0, double x1) =>
            LevelProblem(level) ?? (IsColumn(x0) && IsColumn(x1) ? null : ErrorCodes.OutOfBounds);

        /// <summary>C-55: the last check of a construction command.</summary>
        static string? FundsProblem(double cost, double money) => cost > money ? ErrorCodes.InsufficientFunds : null;

        static double PriceOf(UnitDefinition definition) => definition.Cost switch
        {
            PerUnitCost perUnit => perUnit.Amount,
            PerCellCost perCell => perCell.Amount,
            _ => 0,
        };

        static int FloorsOf(UnitDefinition definition) => definition.Height is FixedHeight height ? (int)height.Floors : 1;

        // ---- The index of a layout ----

        [ThreadStatic] static LayoutIndex? lastIndex;

        /// <summary>The calling thread's index, brought up to date with the layout when it is another one.</summary>
        static LayoutIndex IndexOf(LayoutSnapshot layout)
        {
            var index = lastIndex ??= new LayoutIndex();
            if (!ReferenceEquals(index.Layout, layout)) index.Fill(layout);
            return index;
        }

        /// <summary>
        /// The marks of every cell of a layout (what WorldView of placementCheck.ts keeps by level), the
        /// standing units of each limit group, the ramps and recycling centers, and the main lobby's
        /// extent. Filled again in place for each new layout.
        /// </summary>
        sealed class LayoutIndex
        {
            public LayoutSnapshot? Layout;
            readonly byte[] cells = new byte[LevelCount * Columns];
            readonly Dictionary<string, int> groups = new Dictionary<string, int>(StringComparer.Ordinal);
            public int Ramps;
            public int RecyclingCount;
            public int[] RecyclingX = new int[4];
            public int[] RecyclingRow = new int[4];
            public int MainLobbyFirst;
            public int MainLobbyLast;

            public void Fill(LayoutSnapshot layout)
            {
                Layout = layout;
                Array.Clear(cells, 0, cells.Length);
                for (var row = 0; row < LevelCount && row < layout.Rows.Length; row++)
                {
                    var structureRow = layout.Rows[row];
                    if (structureRow == null) continue;
                    var text = structureRow.Cells;
                    // Without the structure alone, a ruin stands on floor: the engine lays floor under
                    // every cell it ruins (Bomb.DestroyUnit, RuinEmptyCells, FireCells.BurnCell).
                    var under = structureRow.Structure ?? text;
                    var start = row * Columns;
                    var end = Math.Min(Math.Min(text.Length, under.Length), Columns);
                    for (var x = 0; x < end; x++)
                    {
                        byte mark = under[x] switch
                        {
                            'f' => FloorMark,
                            'l' => LobbyMark,
                            'r' => FloorMark,
                            _ => (byte)0,
                        };
                        if (text[x] == 'r') mark |= RuinsMark;
                        cells[start + x] = mark;
                    }
                }

                groups.Clear();
                Ramps = 0;
                RecyclingCount = 0;
                foreach (var unit in layout.Units)
                {
                    Cover(unit.X, unit.Level, unit.Width, unit.Height);
                    if (!Balance.UnitCatalog.TryGetValue(unit.Type, out var definition)) continue;
                    var group = definition.LimitGroup;
                    if (group != null) groups[group] = groups.TryGetValue(group, out var standing) ? standing + 1 : 1;
                    if (unit.Type == "parking-ramp") Ramps++;
                    if (unit.Type == "recycling-center") AddRecycling(unit.X, WorldMap.LevelIndex(unit.Level));
                }
                // A construction site holds its cells but is not a standing unit yet.
                foreach (var site in layout.Sites) Cover(site.X, site.Level, site.Width, site.Height);

                foreach (var transport in layout.Transports)
                {
                    var width = TransportWidth(transport.Type);
                    Mark(WorldMap.LevelIndex(transport.Level), transport.X, transport.X + width - 1, FootprintMark);
                }
                // The landing is the level above a footprint, minus cells another footprint took over.
                foreach (var transport in layout.Transports)
                {
                    var row = WorldMap.LevelIndex(transport.Level) + 1;
                    if (row >= LevelCount) continue;
                    var width = TransportWidth(transport.Type);
                    for (var x = Math.Max(transport.X, 0); x <= Math.Min(transport.X + width - 1, Columns - 1); x++)
                    {
                        var cell = row * Columns + x;
                        if ((cells[cell] & FootprintMark) == 0) cells[cell] |= LandingMark;
                    }
                }

                MainLobbyFirst = -1;
                MainLobbyLast = -1;
                var lobbyRow = WorldMap.LevelIndex(MainLobbyLevel);
                for (var x = 0; x < Columns; x++)
                {
                    if (!Has(lobbyRow, x, LobbyMark)) continue;
                    if (MainLobbyFirst < 0) MainLobbyFirst = x;
                    MainLobbyLast = x;
                }
            }

            static int TransportWidth(byte type) => (int)Balance.UnitCatalog[type == 0 ? "stairs" : "escalator"].Width;

            void Cover(int x, int level, int width, int height)
            {
                var bottom = WorldMap.LevelIndex(level);
                for (var row = bottom; row < bottom + Math.Max(height, 1) && row < LevelCount; row++) Mark(row, x, x + width - 1, UnitMark);
            }

            void Mark(int row, int x0, int x1, byte mark)
            {
                if (row < 0 || row >= LevelCount) return;
                for (var x = Math.Max(x0, 0); x <= Math.Min(x1, Columns - 1); x++) cells[row * Columns + x] |= mark;
            }

            void AddRecycling(int x, int row)
            {
                if (RecyclingCount == RecyclingX.Length)
                {
                    Array.Resize(ref RecyclingX, RecyclingCount * 2);
                    Array.Resize(ref RecyclingRow, RecyclingCount * 2);
                }
                RecyclingX[RecyclingCount] = x;
                RecyclingRow[RecyclingCount] = row;
                RecyclingCount++;
            }

            /// <summary>C-52 and C-53: the standing units of the type's limit group reach the tower limit.</summary>
            public bool LimitReached(UnitDefinition definition)
            {
                var group = definition.LimitGroup;
                if (group == null) return false;
                groups.TryGetValue(group, out var standing);
                return standing >= Balance.TowerLimits[group];
            }

            public bool Has(int row, int x, byte marks) =>
                row >= 0 && row < LevelCount && x >= 0 && x < Columns && (cells[row * Columns + x] & marks) != 0;

            public bool Any(int row, int x0, int x1, byte marks)
            {
                for (var x = x0; x <= x1; x++)
                {
                    if (Has(row, x, marks)) return true;
                }
                return false;
            }

            public bool All(int row, int x0, int x1, byte marks)
            {
                for (var x = x0; x <= x1; x++)
                {
                    if (!Has(row, x, marks)) return false;
                }
                return true;
            }

            /// <summary>Floor, lobby, or a unit or site over the cell (Structure.HasStructure).</summary>
            public bool HasStructure(int row, int x) => Has(row, x, StructureMarks);

            /// <summary>C-03 and C-04: above ground a cell rests on the one below, a basement hangs from the one above.</summary>
            public bool IsSupported(int row, int x)
            {
                var level = WorldMap.LevelOfIndex(row);
                if (level == MainLobbyLevel) return true;
                var neighbour = level > 0 ? row - 1 : row + 1;
                return neighbour >= 0 && neighbour < LevelCount && HasStructure(neighbour, x);
            }
        }
    }
}

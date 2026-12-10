using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>What a pick found, in the order the picks are tried.</summary>
    public enum PickKind
    {
        None,
        Person,
        Car,
        Unit,
        Ruins,
        Transport,
        Shaft,
        Lobby,
        Floor,
    }

    /// <summary>The thing under the pointer.</summary>
    public struct PickResult
    {
        public PickKind Kind;
        /// <summary>
        /// The person ("p12"), the unit or site, the transport, the shaft (also for a car) or, for the
        /// Lupa, the lobby as the engine names it (l&lt;base level&gt;x&lt;first column&gt;). Empty for
        /// ruins, floor, a Topadora lobby pick and None.
        /// </summary>
        public string Id;
        /// <summary>A car's index in its shaft.</summary>
        public int CarIndex;
        /// <summary>The cell picked.</summary>
        public int X;
        public int Level;
        /// <summary>
        /// What is picked: the whole unit, transport or shaft, a car's shaft on the car's level, one
        /// cell for ruins, lobby, floor and a person.
        /// </summary>
        public CellRect Footprint;
        /// <summary>The catalog type of a unit, site, transport or shaft ("standard-elevator"); null otherwise.</summary>
        public string? UnitType;
        /// <summary>A unit or site pick: its index in layout.Units or, with IsSite, in layout.Sites.</summary>
        public int Index;
        public bool IsSite;

        public static PickResult None => new PickResult { Kind = PickKind.None, Id = "" };
    }

    /// <summary>
    /// What the Lupa and the Topadora pick under the pointer, in the web's order.
    /// <para>
    /// Topadora (pickDemolition of demolishPlan.ts): elevator car, unit or site, then ruins, then
    /// stairs or escalator, then a shaft on its base or top level, then lobby, then floor. Ruins come
    /// before a transport or shaft because they can lie behind one. The middle levels of a shaft give
    /// nothing, not even the floor behind it.
    /// </para>
    /// <para>
    /// Lupa (bindUnitClicks of unitClick.ts): a person drawn on the floor (not riding, not inside a
    /// unit), then an elevator car, then a shaft on any of its levels or its pit or machine room, then
    /// a unit or site, then a lobby with nothing in front. Nothing else.
    /// </para>
    /// <para>
    /// People and cars are read from the frame's records at the position the shaders draw them at the
    /// render step: People.shader and Car.shader lerp from "from" to "to" by _LerpT, which
    /// RenderClock.Update sets to (renderStep - PeopleFromStep) / max(1, PeopleStep - PeopleFromStep),
    /// clamped to 0..1; riders and departing cars wait with CarRecord.BoxT, and a person landing off a
    /// flight goes to the flight's exit first. A person is hit inside the 12 art pixel wide frame
    /// around the feet, its left edge rounded to an art pixel as the shader does, on the level of the
    /// feet (the 24 pixel frame stands inside one level).
    /// </para>
    /// Allocates nothing, except the person's id and the Lupa's lobby id.
    /// </summary>
    public static class PickOrder
    {
        /// <summary>FRAME_WIDTH_PX of People.shader.</summary>
        const float FrameWidthPx = 12f;

        public static PickResult Pick(CellPoint at, bool lupa, LayoutSnapshot layout, RenderFrame frame, double renderStep)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            if (at.Level == 0 || at.Level < WorldMap.LowestLevel || at.Level > WorldMap.HighestLevel) return PickResult.None;
            var t = LerpT(frame, renderStep);
            return lupa ? PickForLupa(at, layout, frame, t) : PickForTopadora(at, layout, frame, t);
        }

        /// <summary>_LerpT of the shaders at a render step: RenderClock.T for the frame's people span.</summary>
        public static float LerpT(RenderFrame frame, double renderStep)
        {
            var span = Math.Max(1, frame.PeopleStep - frame.PeopleFromStep);
            return (float)Math.Min(Math.Max((renderStep - frame.PeopleFromStep) / span, 0), 1);
        }

        /// <summary>The dense level index of a car's floor at lerp factor t, as Car.shader places it.</summary>
        public static int CarLevelIndex(in CarRecord car, float t)
        {
            var floorY = car.fromY + (car.toY - car.fromY) * CarRecord.BoxT(car, t);
            return (int)Math.Round(floorY / WorldMap.FloorHeight) + 10;
        }

        /// <summary>A person's feet at lerp factor t, as People.shader places them outside a unit.</summary>
        public static void FeetOf(in PersonRecord person, float t, out float x, out float y)
        {
            if ((person.bits & PersonRecord.LandingBit) != 0)
            {
                var exitX = BitConverter.Int32BitsToSingle(unchecked((int)person.span));
                var share = (person.bits >> 24) / 255f;
                if (t < share)
                {
                    var k = t / share;
                    x = person.fromX + (exitX - person.fromX) * k;
                    y = person.fromY + (person.toY - person.fromY) * k;
                }
                else
                {
                    var k = Math.Min(Math.Max((t - share) / Math.Max(1f - share, 1e-6f), 0f), 1f);
                    x = exitX + (person.toX - exitX) * k;
                    y = person.toY;
                }
                return;
            }
            x = person.fromX + (person.toX - person.fromX) * t;
            y = person.fromY + (person.toY - person.fromY) * t;
        }

        static PickResult PickForLupa(CellPoint at, LayoutSnapshot layout, RenderFrame frame, float t)
        {
            var result = PickPerson(at, frame, t);
            if (result.Kind != PickKind.None) return result;
            result = PickCar(at, layout, frame, t);
            if (result.Kind != PickKind.None) return result;
            var column = at.Column;
            var shaft = BuildPlan.ShaftIndexAt(layout, column, at.Level, 1);
            if (shaft >= 0) return ShaftResult(layout.Shafts[shaft], column, at.Level);
            if (TryUnitAt(layout, column, at.Level, out result)) return result;
            var lobbyId = LobbyIdAt(layout, column, at.Level);
            if (lobbyId != null) return Cell(PickKind.Lobby, column, at.Level, lobbyId);
            return PickResult.None;
        }

        static PickResult PickForTopadora(CellPoint at, LayoutSnapshot layout, RenderFrame frame, float t)
        {
            var column = at.Column;
            var level = at.Level;
            var mark = CellMark(layout, column, level);
            var result = PickCar(at, layout, frame, t);
            if (result.Kind != PickKind.None) return result;
            if (TryUnitAt(layout, column, level, out result)) return result;
            if (mark == 'r') return Cell(PickKind.Ruins, column, level, "");
            if (TryTransportAt(layout, column, level, out result)) return result;
            var shaft = BuildPlan.ShaftIndexAt(layout, column, level, 0);
            if (shaft >= 0)
            {
                var visual = layout.Shafts[shaft];
                // A shaft is demolished from its base or its top; its middle offers nothing.
                return level == visual.Bottom || level == visual.Top ? ShaftResult(visual, column, level) : PickResult.None;
            }
            if (mark == 'l') return Cell(PickKind.Lobby, column, level, "");
            if (mark == 'f') return Cell(PickKind.Floor, column, level, "");
            return PickResult.None;
        }

        /// <summary>The nearest person drawn on the floor whose frame holds the point.</summary>
        static PickResult PickPerson(CellPoint at, RenderFrame frame, float t)
        {
            var people = frame.People;
            var count = Math.Min(frame.PeopleCount, people.Length);
            var row = WorldMap.LevelIndex(at.Level);
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var mode = people[i].Mode;
                if (mode == PeopleViews.ModeRide || mode == PeopleViews.ModeInside) continue;
                FeetOf(people[i], t, out var feetX, out var feetY);
                if ((int)Math.Floor(feetY / WorldMap.FloorHeight) + 10 != row) continue;
                // The frame's left edge in art pixels, rounded as People.shader rounds it.
                var leftPx = Math.Floor(feetX / WorldMap.ArtPixel - FrameWidthPx * 0.5f + 0.5f);
                var left = (float)(leftPx * WorldMap.ArtPixel);
                if (at.X < left || at.X >= left + FrameWidthPx * WorldMap.ArtPixel) continue;
                var distance = Math.Abs(feetX - at.X);
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            if (best < 0) return PickResult.None;
            var result = Cell(PickKind.Person, at.Column, at.Level, "p" + people[best].id);
            return result;
        }

        /// <summary>An elevator car on the cell's level inside its shaft's columns.</summary>
        static PickResult PickCar(CellPoint at, LayoutSnapshot layout, RenderFrame frame, float t)
        {
            var column = at.Column;
            var shaftIndex = BuildPlan.ShaftIndexAt(layout, column, at.Level, 0);
            if (shaftIndex < 0) return PickResult.None;
            var shaft = layout.Shafts[shaftIndex];
            var number = PeopleViews.EntityNumber(shaft.Id, 's');
            if (number < 0) return PickResult.None;
            var key = (uint)number;
            var row = WorldMap.LevelIndex(at.Level);
            var cars = frame.Cars;
            var count = Math.Min(frame.CarCount, cars.Length);
            for (var i = 0; i < count; i++)
            {
                if (cars[i].carKey / 16u != key || CarLevelIndex(cars[i], t) != row) continue;
                var result = ShaftResult(shaft, column, at.Level);
                result.Kind = PickKind.Car;
                result.CarIndex = (int)(cars[i].carKey % 16u);
                result.Footprint = new CellRect(shaft.X, at.Level, BuildPlan.ShaftWidth(shaft.Type), 1);
                return result;
            }
            return PickResult.None;
        }

        static PickResult ShaftResult(in ShaftVisual shaft, int column, int level) => new PickResult
        {
            Kind = PickKind.Shaft,
            Id = shaft.Id,
            X = column,
            Level = level,
            Footprint = ShaftFootprint(shaft),
            UnitType = Units.ShaftUnitTypes[Units.ShaftTypes[shaft.Type]],
        };

        public static CellRect ShaftFootprint(in ShaftVisual shaft) =>
            new CellRect(shaft.X, shaft.Bottom, BuildPlan.ShaftWidth(shaft.Type), WorldMap.LevelIndex(shaft.Top) - WorldMap.LevelIndex(shaft.Bottom) + 1);

        static PickResult Cell(PickKind kind, int column, int level, string id) => new PickResult
        {
            Kind = kind,
            Id = id,
            X = column,
            Level = level,
            Footprint = new CellRect(column, level, 1, 1),
        };

        /// <summary>The unit or site whose footprint covers the cell (sites after units).</summary>
        internal static bool TryUnitAt(LayoutSnapshot layout, int column, int level, out PickResult result)
        {
            var row = WorldMap.LevelIndex(level);
            var units = layout.Units;
            for (var i = 0; i < units.Length; i++)
            {
                if (!Covers(units[i].X, units[i].Level, units[i].Width, units[i].Height, column, row)) continue;
                result = UnitResult(units[i].Id, units[i].Type, units[i].X, units[i].Level, units[i].Width, units[i].Height, column, level, i, false);
                return true;
            }
            var sites = layout.Sites;
            for (var i = 0; i < sites.Length; i++)
            {
                if (!Covers(sites[i].X, sites[i].Level, sites[i].Width, sites[i].Height, column, row)) continue;
                result = UnitResult(sites[i].Id, sites[i].Type, sites[i].X, sites[i].Level, sites[i].Width, sites[i].Height, column, level, i, true);
                return true;
            }
            result = PickResult.None;
            return false;
        }

        static PickResult UnitResult(string id, string type, int x, int bottom, int width, int floors, int column, int level, int index, bool site) => new PickResult
        {
            Kind = PickKind.Unit,
            Id = id,
            X = column,
            Level = level,
            Footprint = new CellRect(x, bottom, width, floors),
            UnitType = type,
            Index = index,
            IsSite = site,
        };

        static bool TryTransportAt(LayoutSnapshot layout, int column, int level, out PickResult result)
        {
            var row = WorldMap.LevelIndex(level);
            var transports = layout.Transports;
            for (var i = 0; i < transports.Length; i++)
            {
                var type = transports[i].Type == 0 ? "stairs" : "escalator";
                var width = BuildPlan.WidthOf(type);
                var floors = BuildPlan.FloorsOf(type);
                if (!Covers(transports[i].X, transports[i].Level, width, floors, column, row)) continue;
                result = new PickResult
                {
                    Kind = PickKind.Transport,
                    Id = transports[i].Id,
                    X = column,
                    Level = level,
                    Footprint = new CellRect(transports[i].X, transports[i].Level, width, floors),
                    UnitType = type,
                };
                return true;
            }
            result = PickResult.None;
            return false;
        }

        static bool Covers(int x, int bottomLevel, int width, int floors, int column, int row)
        {
            var bottom = WorldMap.LevelIndex(bottomLevel);
            return column >= x && column < x + width && row >= bottom && row < bottom + floors;
        }

        /// <summary>The row mark of a cell: 'f', 'l', 'r' or '.' (also off the grid).</summary>
        internal static char CellMark(LayoutSnapshot layout, int column, int level)
        {
            if (column < 0 || level == 0) return '.';
            var row = WorldMap.LevelIndex(level);
            if (row < 0 || row >= layout.Rows.Length) return '.';
            var cells = layout.Rows[row]?.Cells;
            return cells == null || column >= cells.Length ? '.' : cells[column];
        }

        /// <summary>
        /// lobbyIdAt of unitClick.ts: the lobby a cell belongs to, as the engine names it. A cell on an
        /// upper row of a tall lobby belongs to the lobby run below it on the base level.
        /// </summary>
        public static string? LobbyIdAt(LayoutSnapshot layout, int column, int level)
        {
            if (CellMark(layout, column, level) != 'l') return null;
            var heights = layout.LobbyHeights;
            for (var row = 0; row < heights.Count; row++)
            {
                var height = heights[row];
                if (height == 0) continue;
                var baseLevel = WorldMap.LevelOfIndex(row);
                if (level < baseLevel || WorldMap.LevelIndex(level) >= row + height) continue;
                if (CellMark(layout, column, baseLevel) != 'l') continue;
                var x0 = column;
                while (x0 > 0 && CellMark(layout, x0 - 1, baseLevel) == 'l') x0--;
                return "l" + baseLevel + "x" + x0;
            }
            return null;
        }
    }
}

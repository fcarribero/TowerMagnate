using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// A hand-made tower for the tool tests: structure rows, units, sites, transports, shafts, cars and
    /// people, turned into a layout and a render frame.
    /// </summary>
    internal sealed class UiTestTower
    {
        public readonly Dictionary<int, string> Rows = new Dictionary<int, string>();
        public readonly List<UnitVisual> Units = new List<UnitVisual>();
        public readonly List<SiteVisual> Sites = new List<SiteVisual>();
        public readonly List<TransportVisual> Transports = new List<TransportVisual>();
        public readonly List<ShaftVisual> Shafts = new List<ShaftVisual>();
        public readonly List<CarRecord> Cars = new List<CarRecord>();
        public readonly List<PersonRecord> People = new List<PersonRecord>();
        public readonly byte[] SkyHeights = new byte[LayoutSnapshot.LevelCount];
        public int MainLobbyHeight;
        public double PeopleFromStep = 100;
        public double PeopleStep = 106;

        /// <summary>Writes the cells into the row of a level, starting at column `from`.</summary>
        public UiTestTower Row(int level, int from, string cells)
        {
            var row = Rows.TryGetValue(level, out var text) ? text.ToCharArray() : Enumerable.Repeat('.', WorldMap.Columns).ToArray();
            for (var offset = 0; offset < cells.Length; offset++) row[from + offset] = cells[offset];
            Rows[level] = new string(row);
            return this;
        }

        public UiTestTower Unit(string id, string type, int x, int level, bool occupied = false, bool listed = true)
        {
            var definition = Balance.UnitCatalog[type];
            Units.Add(new UnitVisual
            {
                Id = id,
                Type = type,
                X = x,
                Level = level,
                Width = (int)definition.Width,
                Height = definition.Height is FixedHeight height ? (int)height.Floors : 1,
                Occupied = occupied,
                Listed = listed,
            });
            return this;
        }

        public UiTestTower Site(string id, string type, int x, int level)
        {
            var definition = Balance.UnitCatalog[type];
            Sites.Add(new SiteVisual
            {
                Id = id,
                Type = type,
                X = x,
                Level = level,
                Width = (int)definition.Width,
                Height = definition.Height is FixedHeight height ? (int)height.Floors : 1,
            });
            return this;
        }

        public UiTestTower Transport(string id, string type, int x, int level)
        {
            Transports.Add(new TransportVisual { Id = id, Type = (byte)(type == "stairs" ? 0 : 1), X = x, Level = level });
            return this;
        }

        public UiTestTower Shaft(string id, string type, int x, int bottom, int top)
        {
            Shafts.Add(new ShaftVisual { Id = id, Type = (byte)Array.IndexOf(Engine.Shared.Units.ShaftTypes, type), X = x, Bottom = bottom, Top = top, Stops = new int[0] });
            return this;
        }

        /// <summary>A car of shaft `s<number>` moving from one level to another over the frame.</summary>
        public UiTestTower Car(int shaftNumber, int index, int x, int fromLevel, int toLevel, uint load = 0)
        {
            Cars.Add(new CarRecord
            {
                x = x,
                fromY = WorldMap.FloorY(fromLevel),
                toY = WorldMap.FloorY(toLevel),
                carKey = (uint)shaftNumber * 16u + (uint)index,
                load = load,
            });
            return this;
        }

        /// <summary>A person walking with their feet from one point to another over the frame (feet row of the level).</summary>
        public UiTestTower Person(uint id, float fromX, float toX, int level, byte mode = 0)
        {
            var y = WorldMap.FloorY(level) + 0.5f;
            People.Add(new PersonRecord { id = id, fromX = fromX, fromY = y, toX = toX, toY = y, bits = mode });
            return this;
        }

        public LayoutSnapshot Layout()
        {
            var rows = new StructureRow?[LayoutSnapshot.LevelCount];
            foreach (var entry in Rows)
            {
                var cells = entry.Value;
                var structure = cells.IndexOf('r') >= 0 ? cells.Replace('r', 'f') : null;
                rows[WorldMap.LevelIndex(entry.Key)] = new StructureRow(cells, structure);
            }
            return new LayoutSnapshot(1, rows, MainLobbyHeight, SkyHeights, Units.ToArray(), Sites.ToArray(), Transports.ToArray(),
                Shafts.ToArray(), new HashSet<string>());
        }

        public RenderFrame Frame()
        {
            var cars = Cars.OrderBy(car => car.carKey).ToArray();
            var people = People.OrderBy(person => person.id).ToArray();
            return new RenderFrame
            {
                Layout = Layout(),
                Money = 1e12,
                Cars = cars,
                CarCount = cars.Length,
                People = people,
                PeopleCount = people.Length,
                PeopleFromStep = PeopleFromStep,
                PeopleStep = PeopleStep,
            };
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Ports of placementCheck.test.ts, plus the edges the web tests leave out.</summary>
    public sealed class PlacementCheckTests
    {
        /// <summary>A hand-made tower for one test: structure rows, units, sites, transports and shafts.</summary>
        sealed class World
        {
            public readonly Dictionary<int, string> Rows = new Dictionary<int, string>();
            /// <summary>The structure alone of a row with ruins (StructureRow.Structure).</summary>
            public readonly Dictionary<int, string> Under = new Dictionary<int, string>();
            public readonly List<UnitVisual> Units = new List<UnitVisual>();
            public readonly List<SiteVisual> Sites = new List<SiteVisual>();
            public readonly List<TransportVisual> Transports = new List<TransportVisual>();
            public readonly List<ShaftVisual> Shafts = new List<ShaftVisual>();
            public readonly byte[] SkyHeights = new byte[LayoutSnapshot.LevelCount];
            public int MainLobbyHeight;
            public double Money = 1e12;
            public int Stars = 6;
            public bool Bomb;
            public CarRecord[]? Cars;

            public World Row(int level, int from, string cells)
            {
                var row = Rows.TryGetValue(level, out var text) ? text.ToCharArray() : Enumerable.Repeat('.', WorldMap.Columns).ToArray();
                for (var offset = 0; offset < cells.Length; offset++) row[from + offset] = cells[offset];
                Rows[level] = new string(row);
                return this;
            }

            public World Unit(string type, int x, int level)
            {
                var definition = Balance.UnitCatalog[type];
                Units.Add(new UnitVisual
                {
                    Id = "u" + (Units.Count + 1),
                    Type = type,
                    X = x,
                    Level = level,
                    Width = (int)definition.Width,
                    Height = definition.Height is FixedHeight height ? (int)height.Floors : 1,
                });
                return this;
            }

            public World Site(string type, int x, int level)
            {
                var definition = Balance.UnitCatalog[type];
                Sites.Add(new SiteVisual
                {
                    Id = "u" + (900 + Sites.Count),
                    Type = type,
                    X = x,
                    Level = level,
                    Width = (int)definition.Width,
                    Height = definition.Height is FixedHeight height ? (int)height.Floors : 1,
                });
                return this;
            }

            public World Transport(string type, int x, int level)
            {
                Transports.Add(new TransportVisual { Id = "t" + (Transports.Count + 1), Type = (byte)(type == "stairs" ? 0 : 1), X = x, Level = level });
                return this;
            }

            public World Shaft(string type, int x, int bottom, int top, string id = "s1")
            {
                Shafts.Add(new ShaftVisual { Id = id, Type = (byte)Array.IndexOf(Engine.Shared.Units.ShaftTypes, type), X = x, Bottom = bottom, Top = top, Stops = new int[0] });
                return this;
            }

            public PlacementInput Input()
            {
                var rows = new StructureRow?[LayoutSnapshot.LevelCount];
                foreach (var entry in Rows) rows[WorldMap.LevelIndex(entry.Key)] = new StructureRow(entry.Value, Under.TryGetValue(entry.Key, out var under) ? under : null);
                var layout = new LayoutSnapshot(1, rows, MainLobbyHeight, SkyHeights, Units.ToArray(), Sites.ToArray(), Transports.ToArray(),
                    Shafts.ToArray(), new HashSet<string>());
                return new PlacementInput(layout, Money, Stars, Bomb, layout.LobbyHeights, Cars, Cars?.Length ?? 0);
            }
        }

        static World Plain() => new World().Row(2, 10, new string('f', 30));

        static World TwoFloors() => new World().Row(3, 10, new string('f', 40)).Row(4, 10, new string('f', 40));

        static string? Build(string type, int x, int level, World world)
        {
            Command command = type == "stairs" || type == "escalator"
                ? new BuildTransportCommand { TransportType = type, X = x, Level = level }
                : (Command)new BuildUnitCommand { UnitType = type, X = x, Level = level };
            return PlacementCheck.Check(command, world.Input());
        }

        static string? Floor(int level, int x0, int x1, World world) =>
            PlacementCheck.Check(new BuildFloorCommand { Level = level, X0 = x0, X1 = x1 }, world.Input());

        static string? Lobby(int level, int x0, int x1, int height, World world) =>
            PlacementCheck.Check(new BuildLobbyCommand { Level = level, X0 = x0, X1 = x1, Height = height }, world.Input());

        static string? NewShaft(string type, int x, int bottom, int top, World world) =>
            PlacementCheck.Check(new BuildShaftCommand { ShaftType = type, X = x, Bottom = bottom, Top = top }, world.Input());

        static double PriceOf(string type) => Balance.UnitCatalog[type].Cost switch
        {
            PerUnitCost perUnit => perUnit.Amount,
            PerCellCost perCell => perCell.Amount,
            _ => 0,
        };

        [Test]
        public void AcceptsAFootprintRestingOnAFloor() => Assert.IsNull(Build("office", 10, 3, Plain()));

        [Test]
        public void RejectsAFootprintWithNoStructureUnderPartOfIt() => Assert.AreEqual(ErrorCodes.NoSupport, Build("office", 35, 3, Plain()));

        [Test]
        public void AcceptsAFootprintRestingOnAnotherUnit() => Assert.IsNull(Build("office", 10, 3, new World().Unit("office", 10, 2)));

        [Test]
        public void RejectsOverlapWithAUnitIncludingATallOneOnItsUpperLevel()
        {
            var world = new World().Row(2, 10, new string('f', 30)).Row(3, 10, new string('f', 30)).Unit("cinema", 12, 2);
            Assert.AreEqual(ErrorCodes.CellOccupied, Build("office", 14, 3, world));
        }

        [Test]
        public void LetsStairsPassOverAUnitButNotOverOtherStairs()
        {
            Assert.IsNull(Build("stairs", 10, 3, TwoFloors().Unit("office", 12, 3)));
            Assert.AreEqual(ErrorCodes.CellOccupied, Build("escalator", 12, 3, TwoFloors().Transport("stairs", 10, 3)));
        }

        [Test]
        public void RejectsStairsWhereAnElevatorShaftStands() =>
            Assert.AreEqual(ErrorCodes.CellOccupied, Build("stairs", 10, 3, TwoFloors().Shaft("standard", 12, 1, 10)));

        [Test]
        public void NeedsFloorOnBothLevelsOfTheStairs()
        {
            Assert.AreEqual(ErrorCodes.TransportLanding, Build("stairs", 10, 3, new World().Row(3, 10, new string('f', 40))));
            Assert.AreEqual(ErrorCodes.NoFloor, Build("stairs", 10, 3, new World()));
        }

        [Test]
        public void KeepsStairsOfTheSameLevelApart()
        {
            Assert.AreEqual(ErrorCodes.StairsTooClose, Build("stairs", 20, 3, TwoFloors().Transport("stairs", 10, 3)));
            Assert.IsNull(Build("stairs", 22, 3, TwoFloors().Transport("stairs", 10, 3)));
        }

        [Test]
        public void LetsAUnitGoBehindStairs() => Assert.IsNull(Build("office", 12, 3, Plain().Transport("stairs", 10, 3)));

        [Test]
        public void RejectsBuildingOverRuins()
        {
            var world = new World().Row(1, 10, new string('l', 30)).Row(2, 10, new string('f', 5) + "rr" + new string('f', 23));
            Assert.AreEqual(ErrorCodes.CellOccupied, Build("office", 14, 2, world));
        }

        [Test]
        public void RejectsBuildingOverLobbyCells()
        {
            var world = new World().Row(1, 10, new string('f', 30)).Row(2, 10, new string('l', 30));
            Assert.AreEqual(ErrorCodes.CellOccupied, Build("office", 10, 2, world));
        }

        [Test]
        public void KeepsUnitsOffTheMainLobbyLevel() => Assert.AreEqual(ErrorCodes.LobbyLevelOnly, Build("office", 10, 1, new World()));

        [Test]
        public void HangsABasementUnitFromTheRowAbove()
        {
            var world = new World().Row(-1, 10, new string('f', 30));
            Assert.IsNull(Build("housekeeping", 10, -2, world));
            Assert.AreEqual(ErrorCodes.NoSupport, Build("housekeeping", 10, -3, world));
        }

        [Test]
        public void RejectsAFootprintOutsideTheSite()
        {
            Assert.AreEqual(ErrorCodes.OutOfBounds, Build("office", WorldMap.Columns - 2, 3, Plain()));
            Assert.AreEqual(ErrorCodes.OutOfBounds, Build("office", -1, 3, Plain()));
        }

        [Test]
        public void RejectsAFootprintThatRunsPastTheTopLevel() => Assert.AreEqual(ErrorCodes.OutOfBounds, Build("cinema", 10, 104, Plain()));

        [Test]
        public void GhostToolsAreUnitsStairsAndEscalatorsButNotStructureOrShafts()
        {
            Assert.IsTrue(PlacementCheck.IsGhostTool("office"));
            Assert.IsTrue(PlacementCheck.IsGhostTool("escalator"));
            Assert.IsFalse(PlacementCheck.IsGhostTool("floor"));
            Assert.IsFalse(PlacementCheck.IsGhostTool("standard-elevator"));
        }

        [Test]
        public void MoneyExactlyEqualToThePriceIsAllowed()
        {
            // An office on level 3 over the floor of level 2 also pays for the floor under its own cells.
            var width = (int)Balance.UnitCatalog["office"].Width;
            var price = PriceOf("office") + width * PriceOf("floor");
            var world = Plain();
            world.Money = price;
            Assert.IsNull(Build("office", 10, 3, world));
            world.Money = price - 1;
            Assert.AreEqual(ErrorCodes.InsufficientFunds, Build("office", 10, 3, world));

            var floors = new World().Row(1, 0, new string('l', 20));
            floors.Money = 5 * PriceOf("floor");
            Assert.IsNull(Floor(2, 0, 4, floors));
            Assert.AreEqual(ErrorCodes.InsufficientFunds, Floor(2, 0, 5, floors));

            var stairs = TwoFloors();
            stairs.Money = PriceOf("stairs");
            Assert.IsNull(Build("stairs", 10, 3, stairs));
            stairs.Money = PriceOf("stairs") - 1;
            Assert.AreEqual(ErrorCodes.InsufficientFunds, Build("stairs", 10, 3, stairs));
        }

        [Test]
        public void ANegativeBalanceComesFirst()
        {
            var world = Plain();
            world.Money = -1;
            world.Stars = 0;
            Assert.AreEqual(ErrorCodes.NegativeBalance, Build("office", 10, 3, world));
            Assert.AreEqual(ErrorCodes.NegativeBalance, Build("stairs", 10, 3, world));
            Assert.AreEqual(ErrorCodes.NegativeBalance, Floor(3, 10, 12, world));
            Assert.AreEqual(ErrorCodes.NegativeBalance, NewShaft("standard", 10, 1, 2, world));
        }

        [Test]
        public void StarsAndTheBombThreatLockUnits()
        {
            var world = Plain();
            world.Stars = 0;
            Assert.AreEqual(ErrorCodes.StarLocked, Build("security", 10, 3, world));
            world.Stars = 6;
            world.Bomb = true;
            Assert.AreEqual(ErrorCodes.BombEventActive, Build("security", 10, 3, world));
            Assert.IsNull(Build("office", 10, 3, world));
        }

        [Test]
        public void LevelMinusOneAndLevelOneEdges()
        {
            // Level -1 hangs from level 1, and the level above -1 is 1: there is no level 0.
            var world = new World().Row(1, 0, new string('l', 40)).Row(-1, 0, new string('f', 40));
            Assert.IsNull(Build("housekeeping", 10, -1, new World().Row(1, 0, new string('l', 40))));
            Assert.IsNull(Floor(-1, 0, 4, new World().Row(1, 0, new string('l', 40))));
            Assert.AreEqual(ErrorCodes.NoSupport, Floor(-1, 0, 4, new World()));
            Assert.AreEqual(ErrorCodes.LobbyLevelOnly, Floor(1, 0, 4, new World()));
            Assert.AreEqual(ErrorCodes.OutOfBounds, Floor(0, 0, 4, new World()));
            Assert.AreEqual(ErrorCodes.OutOfBounds, Build("office", 10, 0, world));
            // Stairs from -1 land on level 1.
            Assert.IsNull(Build("stairs", 10, -1, world));
            Assert.AreEqual(ErrorCodes.TransportLanding, Build("stairs", 10, -1, new World().Row(-1, 0, new string('f', 40))));
            // The main lobby rests on the ground; any lobby run on level 1 is supported.
            Assert.IsNull(Lobby(1, 50, 60, 1, new World()));
            // A shaft from -1 to 1 serves two levels.
            Assert.IsNull(NewShaft("standard", 10, -1, 1, world));
            Assert.AreEqual(ErrorCodes.OutOfBounds, NewShaft("standard", 10, 0, 1, world));
            Assert.AreEqual(ErrorCodes.LevelReserved, NewShaft("standard", 10, -10, 1, world));
            Assert.AreEqual(ErrorCodes.LevelReserved, Build("office", 10, -10, world));
        }

        [Test]
        public void LobbyHeightLockedOnALevelWithLobby()
        {
            var world = new World().Row(1, 10, new string('l', 30)).Row(2, 10, new string('l', 30));
            world.MainLobbyHeight = 2;
            Assert.AreEqual(ErrorCodes.LobbyHeightMismatch, Lobby(1, 40, 50, 3, world));
            Assert.AreEqual(ErrorCodes.LobbyHeightMismatch, Lobby(1, 40, 50, 1, world));
            Assert.IsNull(Lobby(1, 40, 50, 2, world));
            Assert.AreEqual(ErrorCodes.LobbyNotContiguous, Lobby(1, 60, 70, 2, world));
            Assert.AreEqual(ErrorCodes.NothingToBuild, Lobby(1, 10, 20, 2, world));

            var sky = new World().Row(14, 0, new string('f', 60)).Row(15, 0, new string('l', 20));
            sky.SkyHeights[WorldMap.LevelIndex(15)] = 1;
            Assert.AreEqual(ErrorCodes.LobbyHeightMismatch, Lobby(15, 20, 30, 2, sky));
            Assert.IsNull(Lobby(15, 40, 50, 1, sky));
            Assert.AreEqual(ErrorCodes.LobbyFloorNotAllowed, Lobby(16, 40, 50, 1, sky));
        }

        [Test]
        public void AResizeThatWouldStrandRidersIsRefused()
        {
            var world = new World().Shaft("standard", 20, 1, 10, "s4");
            var level = 9;
            world.Cars = new[] { new CarRecord { carKey = 4u * 16u, load = 2, toY = WorldMap.FloorY(level), fromY = WorldMap.FloorY(level) } };
            Assert.AreEqual(ErrorCodes.ShaftInUse, PlacementCheck.Check(new ResizeShaftCommand { ShaftId = "s4", Bottom = 1, Top = 8 }, world.Input()));
            Assert.IsNull(PlacementCheck.Check(new ResizeShaftCommand { ShaftId = "s4", Bottom = 1, Top = 9 }, world.Input()));
            Assert.AreEqual(ErrorCodes.UnknownEntity, PlacementCheck.Check(new ResizeShaftCommand { ShaftId = "s5", Bottom = 1, Top = 9 }, world.Input()));
            world.Cars[0].load = 0;
            Assert.IsNull(PlacementCheck.Check(new ResizeShaftCommand { ShaftId = "s4", Bottom = 1, Top = 8 }, world.Input()));
        }

        [Test]
        public void ASiteHoldsItsCellsButIsNotCountedAsBuilt()
        {
            var world = Plain().Site("office", 10, 3);
            Assert.AreEqual(ErrorCodes.CellOccupied, Build("office", 12, 3, world));
            Assert.IsNull(Build("office", 10, 4, world));
        }

        [Test]
        public void InvalidCommandsAreRefusedFirst()
        {
            var world = Plain();
            world.Money = -1;
            Assert.AreEqual(ErrorCodes.InvalidCommand, Build("floor", 10, 3, world));
            Assert.AreEqual(ErrorCodes.InvalidCommand, Build("not-a-unit", 10, 3, world));
            Assert.AreEqual(ErrorCodes.InvalidCommand, PlacementCheck.Check(new BuildUnitCommand { UnitType = "office", X = 10.5, Level = 3 }, world.Input()));
            Assert.AreEqual(ErrorCodes.InvalidCommand, Floor(3, 12, 10, world));
            Assert.AreEqual(ErrorCodes.InvalidCommand, Lobby(1, 10, 12, 4, world));
            Assert.AreEqual(ErrorCodes.InvalidCommand, NewShaft("standard", 10, 5, 2, world));
            Assert.AreEqual(ErrorCodes.InvalidCommand, NewShaft("freight", 10, 1, 2, world));
        }

        [Test]
        public void RuinsKeepTheStructureTheyStandOn()
        {
            // A sky lobby on 15 over columns 0..40 with columns 20..30 ruined by a blast.
            var world = new World().Row(14, 0, new string('f', 60)).Row(15, 0, new string('l', 41));
            world.Under[15] = world.Rows[15];
            world.Row(15, 20, new string('r', 11));
            world.SkyHeights[WorldMap.LevelIndex(15)] = 1;
            Assert.IsNull(Lobby(15, 0, 50, 1, world), "the ruined lobby columns are lobby already");
            Assert.AreEqual(ErrorCodes.NothingToBuild, Lobby(15, 20, 30, 1, world));
            // Stairs stand on the ruined lobby, and a unit cannot go over the ruins.
            Assert.IsNull(Build("stairs", 20, 14, world));
            Assert.AreEqual(ErrorCodes.CellOccupied, Build("office", 18, 15, world));
            // Ruins are not new floor; the floor under them is structure.
            Assert.AreEqual(ErrorCodes.NothingToBuild, Floor(15, 20, 30, world));
        }

        [Test]
        public void AWarmCheckAllocatesNothing()
        {
            var world = TwoFloors().Unit("office", 30, 3).Transport("stairs", 10, 3).Shaft("standard", 60, 1, 10, "s2");
            world.Row(1, 0, new string('l', 40));
            world.Cars = new[] { new CarRecord { carKey = 2u * 16u, load = 1, toY = WorldMap.FloorY(5) } };
            var input = world.Input();
            var commands = new Command[]
            {
                new BuildUnitCommand { UnitType = "office", X = 20, Level = 4 },
                new BuildUnitCommand { UnitType = "recycling-center", X = 20, Level = -2 },
                new BuildTransportCommand { TransportType = "escalator", X = 40, Level = 3 },
                new BuildFloorCommand { Level = 5, X0 = 10, X1 = 49 },
                new BuildLobbyCommand { Level = 1, X0 = 40, X1 = 60, Height = 2 },
                new BuildShaftCommand { ShaftType = "express", X = 100, Bottom = 1, Top = 15 },
                new ResizeShaftCommand { ShaftId = "s2", Bottom = 1, Top = 4 },
            };
            foreach (var command in commands) PlacementCheck.Check(command, input);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var round = 0; round < 50; round++)
            {
                foreach (var command in commands) PlacementCheck.Check(command, input);
            }
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        [Test]
        public void TheInputOfAFrameReadsTheStatusBlockAndTheCars()
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-bomb-search.json")));
            var frame = new RenderFrame { Layout = LayoutBuilder.Build(state, 1, null), Money = state.Money };
            new UiStateRefresher().Refresh(state, 0, true, false, frame.Ui);
            Assert.IsEmpty(frame.Ui.Status.Decisions, "the bomb threat's choice is made");
            var input = PlacementInput.From(frame);
            Assert.IsTrue(input.BombActive, "a chosen bomb threat still locks the security office");
            Assert.AreEqual((int)state.Stars, input.Stars);
            Assert.AreEqual(state.Money, input.Money);
            Assert.AreSame(frame.Layout, input.Layout);
            Assert.AreSame(frame.Cars, input.Cars);
            Assert.AreEqual(frame.Layout!.MainLobbyHeight, input.LobbyHeights[WorldMap.LevelIndex(1)]);
        }
    }
}

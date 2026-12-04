using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// Port of placementParity.test.ts: the placement check must give the engine's own answer. Each
    /// tower is swept with the web's probe sets (unit tools over sampled columns and levels, floor and
    /// lobby spans, new shafts and resizes); every probe is checked on the layout built from the
    /// state and run through the engine on a clone of it. The test thread owns its states.
    /// </summary>
    [Category("Slow")]
    public sealed class PlacementParityTests
    {
        static readonly int[] Levels = { -4, -3, -2, -1, 1, 2, 3, 5, 6, 7, 8, 9, 10, 15, 16 };
        static readonly int[] TopLevels = { 100, 103, 104 };
        static readonly int[] Columns =
        {
            -1, 0, 3, 8, 12, 14, 17, 20, 24, 30, 40, 44, 50, 56, 60, 70, 90, 100, 104, 112, 120, 126, 130, 374,
        };

        static readonly int[][] FloorSpans =
        {
            new[] { 0, 0 }, new[] { 5, 12 }, new[] { 10, 40 }, new[] { 36, 44 }, new[] { 70, 90 }, new[] { 78, 82 },
            new[] { 370, 374 }, new[] { 374, 376 }, new[] { 20, 10 },
        };

        static readonly int[][] LobbySpans =
        {
            new[] { 0, 10 }, new[] { 10, 40 }, new[] { 40, 90 }, new[] { 90, 100 }, new[] { 78, 82 }, new[] { 20, 30 },
        };

        static readonly int[] LobbyLevels = { 1, 2, 15, 16, 30, 3, -1 };
        static readonly int[] ShaftColumns = { -1, 0, 10, 20, 30, 36, 40, 45, 50, 60, 76, 78, 79 };

        static readonly int[][] ShaftRanges =
        {
            new[] { 1, 1 }, new[] { 1, 8 }, new[] { 2, 6 }, new[] { -2, 1 }, new[] { -3, 15 }, new[] { 1, 15 }, new[] { 1, 30 },
            new[] { 3, 20 }, new[] { -4, 2 }, new[] { 14, 16 }, new[] { 5, 5 },
        };

        static readonly int[] ResizeBottoms = { -4, -3, -1, 1, 2, 5, 8, 10 };
        static readonly int[] ResizeTops = { 1, 2, 4, 8, 10, 15, 16, 30, 40 };

        static readonly string[] UnitTools = Engine.Shared.Units.UnitTypes.Where(PlacementCheck.IsGhostTool).ToArray();

        public static IEnumerable<string> Towers => new[] { "hundred-floor", "every-unit", "vertical-slice", "ten-floor-office" };

        sealed class Probe
        {
            public Probe(string tool, string cell, Command command)
            {
                Tool = tool;
                Cell = cell;
                Command = command;
            }

            public string Tool { get; }
            public string Cell { get; }
            public Command Command { get; }
        }

        /// <summary>Units, stairs, escalators, floor, lobby, new shafts and resizes.</summary>
        static string FamilyOf(string tool)
        {
            if (tool == "stairs" || tool == "escalator" || tool == "floor") return tool;
            if (tool.StartsWith("lobby", StringComparison.Ordinal)) return "lobby";
            if (tool.StartsWith("resize", StringComparison.Ordinal)) return "resize";
            if (tool.EndsWith(" shaft", StringComparison.Ordinal)) return "shaft";
            return "unit";
        }

        static TowerState LoadState(string name)
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            PlaceFlightsOnTheGrid(state);
            return state;
        }

        /// <summary>
        /// The hundred-floor fixture adds its stairs to the transport list only (addFlight of the engine's
        /// test helpers), so its grid has no footprint or landing under them, which no built tower has.
        /// Each such flight gets the cells buildTransport would give it: the footprint on its level and
        /// the landing on the level above where no other footprint is.
        /// </summary>
        static void PlaceFlightsOnTheGrid(TowerState state)
        {
            var placed = new HashSet<string>();
            foreach (var row in state.Grid.Levels.Values)
            {
                foreach (var span in row.Occupants)
                {
                    if (span.Occupant is TransportOccupant transport) placed.Add(transport.Id);
                }
            }
            var missing = state.Transports.Values.Where(flight => !placed.Contains(flight.Id)).ToList();
            foreach (var flight in missing)
            {
                var width = Balance.UnitCatalog[flight.Type].Width;
                Grid.AddOccupant(state.Grid, flight.Level, flight.X, flight.X + width - 1, new TransportOccupant { Id = flight.Id, Part = "footprint" });
            }
            foreach (var flight in missing)
            {
                var width = Balance.UnitCatalog[flight.Type].Width;
                var above = Engine.Shared.Levels.LevelAbove(flight.Level);
                if (above == null) continue;
                for (var x = flight.X; x < flight.X + width; x++)
                {
                    if (Grid.OverlappingOccupants(state.Grid, above.Value, x, x).Any(span => Grid.IsOverlay(span.Occupant))) continue;
                    Grid.AddOccupant(state.Grid, above.Value, x, x, new TransportOccupant { Id = flight.Id, Part = "landing" });
                }
            }
        }

        /// <summary>The input a frame of this state would carry: its layout, status block and cars.</summary>
        static PlacementInput InputOf(TowerState state)
        {
            var frame = new RenderFrame { Layout = LayoutBuilder.Build(state, 1, null), Money = state.Money };
            new UiStateRefresher().Refresh(state, 0, true, false, frame.Ui);
            var cars = new List<CarView>();
            CarViews.Collect(state.Shafts.Values.ToList(), cars);
            CarFrameBuilder.Fill(cars, frame, null);
            return PlacementInput.From(frame);
        }

        static IEnumerable<Probe> UnitProbes(IEnumerable<int> levels)
        {
            foreach (var type in UnitTools)
            {
                var transport = type == "stairs" || type == "escalator";
                foreach (var level in levels)
                {
                    foreach (var x in Columns)
                    {
                        Command command = transport
                            ? new BuildTransportCommand { TransportType = type, X = x, Level = level }
                            : (Command)new BuildUnitCommand { UnitType = type, X = x, Level = level };
                        yield return new Probe(type, x + "," + level, command);
                    }
                }
            }
        }

        static IEnumerable<Probe> FloorProbes()
        {
            foreach (var level in Levels.Concat(TopLevels).Concat(new[] { 0, 105, 106 }))
            {
                foreach (var span in FloorSpans)
                {
                    yield return new Probe("floor", span[0] + ".." + span[1] + "," + level, new BuildFloorCommand { Level = level, X0 = span[0], X1 = span[1] });
                }
            }
        }

        static IEnumerable<Probe> LobbyProbes()
        {
            foreach (var level in LobbyLevels)
            {
                for (var height = 1; height <= 3; height++)
                {
                    foreach (var span in LobbySpans)
                    {
                        yield return new Probe("lobby h" + height, span[0] + ".." + span[1] + "," + level,
                            new BuildLobbyCommand { Level = level, X0 = span[0], X1 = span[1], Height = height });
                    }
                }
            }
        }

        static IEnumerable<Probe> ShaftProbes(TowerState state)
        {
            foreach (var type in Engine.Shared.Units.ShaftTypes)
            {
                foreach (var x in ShaftColumns)
                {
                    foreach (var range in ShaftRanges)
                    {
                        yield return new Probe(type + " shaft", x + "," + range[0] + ".." + range[1],
                            new BuildShaftCommand { ShaftType = type, X = x, Bottom = range[0], Top = range[1] });
                    }
                }
            }
            foreach (var shaft in state.Shafts.Values.ToList())
            {
                foreach (var bottom in ResizeBottoms)
                {
                    foreach (var top in ResizeTops)
                    {
                        yield return new Probe("resize " + shaft.Id, bottom + ".." + top,
                            new ResizeShaftCommand { ShaftId = shaft.Id, Bottom = bottom, Top = top });
                    }
                }
            }
        }

        static List<Probe> AllProbes(TowerState state) =>
            UnitProbes(Levels.Concat(TopLevels)).Concat(FloorProbes()).Concat(LobbyProbes()).Concat(ShaftProbes(state)).ToList();

        /// <summary>
        /// Runs every probe through the check and the engine. A rejected command leaves the tower as it
        /// was (the engine works on a draft), so the clone is kept until a command is accepted and made
        /// again after it.
        /// </summary>
        static List<string> Mismatches(TowerState state, IReadOnlyList<Probe> probes, out int greens) =>
            Mismatches(state, probes, out greens, null, null);

        static List<string> Mismatches(TowerState state, IReadOnlyList<Probe> probes, out int greens, Dictionary<string, int[]>? byFamily, Dictionary<string, int>? codes)
        {
            var input = InputOf(state);
            var found = new List<string>();
            greens = 0;
            var clone = state.Clone();
            var queue = new QueuedCommand[1];
            foreach (var probe in probes)
            {
                var expected = EngineSays(ref clone, state, probe.Command, queue);
                var actual = PlacementCheck.Check(probe.Command, input);
                if (expected == null) greens++;
                if (byFamily != null)
                {
                    var family = FamilyOf(probe.Tool);
                    if (!byFamily.TryGetValue(family, out var counts)) byFamily[family] = counts = new int[2];
                    counts[expected == null ? 0 : 1]++;
                }
                if (codes != null)
                {
                    codes.TryGetValue(expected ?? "ok", out var seen);
                    codes[expected ?? "ok"] = seen + 1;
                }
                if (expected != actual)
                {
                    found.Add(probe.Tool + " at " + probe.Cell + ": expected " + (expected ?? "ok") + ", check said " + (actual ?? "ok"));
                }
            }
            return found;
        }

        static string? EngineSays(ref TowerState clone, TowerState state, Command command, QueuedCommand[] queue)
        {
            queue[0] = new QueuedCommand { Id = "c1", Command = command };
            var result = EngineApi.Step(clone, queue, 0).Results.Single();
            if (!result.Ok) return result.Error ?? ErrorCodes.InvalidCommand;
            clone = state.Clone();
            return null;
        }

        static void Sweep(string name, TowerState state, List<Probe>? only = null, bool everyFamilyBothWays = false)
        {
            var watch = Stopwatch.StartNew();
            var probes = only ?? AllProbes(state);
            var byFamily = new Dictionary<string, int[]>();
            var codes = new Dictionary<string, int>();
            var mismatches = Mismatches(state, probes, out var greens, byFamily, codes);
            watch.Stop();
            TestContext.WriteLine(name + ": " + probes.Count + " probes, " + greens + " accepted by the engine, " +
                mismatches.Count + " mismatches, " + watch.Elapsed.TotalSeconds.ToString("0.0") + " s; accepted/refused by family: " +
                string.Join(", ", byFamily.OrderBy(entry => entry.Key).Select(entry => entry.Key + " " + entry.Value[0] + "/" + entry.Value[1])) +
                "; engine answers: " + string.Join(", ", codes.OrderByDescending(entry => entry.Value).Select(entry => entry.Key + " " + entry.Value)));
            if (everyFamilyBothWays)
            {
                // As the web's "exercises both green and red for every kind of tool".
                foreach (var family in new[] { "unit", "stairs", "escalator", "floor", "lobby", "shaft", "resize" })
                {
                    Assert.IsTrue(byFamily.TryGetValue(family, out var counts) && counts[0] > 0 && counts[1] > 0,
                        name + ": " + family + " has both an accepted and a refused probe");
                }
            }
            if (mismatches.Count == 0) return;
            var text = new StringBuilder();
            text.AppendLine(name + ": " + mismatches.Count + " of " + probes.Count + " probes differ from the engine");
            foreach (var line in mismatches.Take(80)) text.AppendLine(line);
            Assert.Fail(text.ToString());
        }

        [TestCaseSource(nameof(Towers))]
        [Timeout(1200000)]
        public void ParityOn(string tower)
        {
            Sweep(tower, LoadState(tower));
            // The same tower with every unit unlocked and cash to spare, so the later rules get their turn.
            var open = LoadState(tower);
            open.Stars = 6;
            open.Money = 50000000;
            Sweep(tower + " open", open, everyFamilyBothWays: tower == "hundred-floor");
        }

        /// <summary>hundred-floor with 6 stars and cash to spare: the base of the web's poor, broke and ruined towers.</summary>
        static TowerState RichTower()
        {
            var state = LoadState("hundred-floor");
            state.Stars = 6;
            state.Money = 50000000;
            return state;
        }

        [Test]
        [Timeout(1200000)]
        public void ParityOnAPoorTower()
        {
            var state = RichTower();
            state.Money = 12000;
            state.Stars = 2;
            Sweep("poor", state);
        }

        [Test]
        [Timeout(1200000)]
        public void ParityOnABrokeTower()
        {
            var state = RichTower();
            state.Money = -500;
            Sweep("broke", state);
        }

        /// <summary>
        /// Ruins on floor cells of four levels, a sky lobby two levels high on 15 with ruins on both of its
        /// rows (a bomb or a fire leaves the lobby structure under them), and a construction site.
        /// </summary>
        [Test]
        [Timeout(1200000)]
        public void ParityOnARuinedTower()
        {
            var state = RichTower();
            Grid.AddOccupant(state.Grid, 3, 20, 22, new RuinsOccupant());
            Grid.AddOccupant(state.Grid, 2, 50, 53, new RuinsOccupant());
            Grid.AddOccupant(state.Grid, 4, 14, 16, new RuinsOccupant());
            Grid.AddOccupant(state.Grid, 9, 30, 34, new RuinsOccupant());
            Grid.SetStructure(state.Grid, 15, 0, 40, "lobby");
            Grid.SetStructure(state.Grid, 16, 0, 40, "lobby");
            state.Grid.SkyLobbyHeights.Set("15", 2);
            Grid.AddOccupant(state.Grid, 15, 20, 30, new RuinsOccupant());
            Grid.AddOccupant(state.Grid, 16, 5, 8, new RuinsOccupant());
            var restaurant = Balance.UnitCatalog["restaurant"];
            state.Sites.Set("u900", new ConstructionSite { Id = "u900", Type = "restaurant", X = 70, Level = 11, Paid = 0, PlacedAtStep = 0, Points = 0 });
            Grid.AddOccupant(state.Grid, 11, 70, 70 + restaurant.Width - 1, new UnitOccupant { Id = "u900" });
            Sweep("ruined", state);
        }

        /// <summary>The 64 stairs and escalators and the 24 shafts of the tower limits, built through the engine.</summary>
        [Test]
        [Timeout(1200000)]
        public void ParityWithTheTowerLimitsReached()
        {
            var state = RichTower();
            var queue = new QueuedCommand[1];
            void Build(Command command)
            {
                queue[0] = new QueuedCommand { Id = "c1", Command = command };
                var result = EngineApi.Step(state, queue, 0).Results.Single();
                Assert.IsTrue(result.Ok, command.Type + ": " + result.Error);
            }
            for (var level = 20; state.Transports.Count < Balance.TowerLimits["stairs-and-escalators"]; level += 2)
            {
                Build(new BuildTransportCommand { TransportType = "stairs", X = 360, Level = level });
            }
            for (var x = 20; state.Shafts.Count < Balance.TowerLimits["elevator-shafts"]; x += 30)
            {
                Build(new BuildShaftCommand { ShaftType = "standard", X = x, Bottom = 92, Top = 99 });
            }
            var probes = UnitProbes(new[] { 2, 3, 4, 5, 50, 93 }).Where(probe => probe.Tool == "stairs" || probe.Tool == "escalator")
                .Concat(ShaftProbes(state).Where(probe => !probe.Tool.StartsWith("resize", StringComparison.Ordinal)))
                .ToList();
            Sweep("limits", state, probes);
        }

        [Test]
        [Timeout(1200000)]
        public void ParityWithAChosenBombThreat()
        {
            var state = LoadState("bomb-search");
            state.Stars = 6;
            state.Money = 50000000;
            var probes = UnitProbes(new[] { 1, 2, 3, 4, 5 }).Where(probe => probe.Tool == "security").ToList();
            var mismatches = Mismatches(state, probes, out _);
            Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
        }

        [Test]
        public void ParityWhenAResizeWouldStrandRiders()
        {
            var state = LoadState("vertical-slice");
            var shaft = state.Shafts.Values.First();
            shaft.Cars[0].Riders = new List<string> { "p1" };
            shaft.Cars[0].Level = shaft.Top;
            var probes = new[] { shaft.Bottom, shaft.Top - 1 }
                .Select(top => new Probe("resize " + shaft.Id, shaft.Bottom + ".." + top,
                    new ResizeShaftCommand { ShaftId = shaft.Id, Bottom = shaft.Bottom, Top = top }))
                .ToList();
            var input = InputOf(state);
            foreach (var probe in probes) Assert.AreEqual(ErrorCodes.ShaftInUse, PlacementCheck.Check(probe.Command, input), probe.Cell);
            // A resize that keeps the loaded car inside is fine.
            var keeps = new Probe("resize " + shaft.Id, shaft.Bottom + ".." + shaft.Top,
                new ResizeShaftCommand { ShaftId = shaft.Id, Bottom = shaft.Bottom, Top = shaft.Top });
            Assert.IsNull(PlacementCheck.Check(keeps.Command, input), keeps.Cell);
            probes.Add(keeps);
            var mismatches = Mismatches(state, probes, out _);
            Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
        }
    }
}

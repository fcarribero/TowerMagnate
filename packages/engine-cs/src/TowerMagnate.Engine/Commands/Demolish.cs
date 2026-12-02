using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/demolish.ts.</summary>
    public static class Demolish
    {
        /// <summary>
        /// A plan is a rejection or a deferred change: `Apply` returns the amount paid back, which only a
        /// construction site with no work done yet has.
        /// </summary>
        private sealed class Plan
        {
            private Plan(string? error, Func<double>? apply)
            {
                Error = error;
                Apply = apply;
            }

            public string? Error { get; }
            public Func<double>? Apply { get; }
            public bool Ok => Error == null;

            public static Plan Reject(string error) => new Plan(error, null);
            public static Plan Of(Func<double> apply) => new Plan(null, apply);
        }

        private static readonly Plan Nothing = Plan.Reject(ErrorCodes.NothingToDemolish);

        private static bool IsMainLobbyRow(GridState grid, double level, double x)
        {
            var height = grid.MainLobbyHeight;
            if (height == null || Grid.StructureAt(grid, level, x) != "lobby") return false;
            return BuildLobby.LobbyRows(Balance.TowerLayout.MainLobbyFloor, height.Value).Contains(level);
        }

        public static List<double> UnitLevels(Unit unit) => UnitLevels(unit.Type, unit.Level);

        public static List<double> UnitLevels(ConstructionSite site) => UnitLevels(site.Type, site.Level);

        public static List<double> UnitLevels(string type, double level)
        {
            var definition = Balance.UnitCatalog[type];
            var floors = definition.Height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
            var levels = new List<double> { level };
            while (levels.Count < floors)
            {
                var next = Shared.Levels.LevelAbove(levels[levels.Count - 1]);
                if (next == null) break;
                levels.Add(next.Value);
            }
            return levels;
        }

        /// <summary>
        /// What demolishing these units costs in indemnities: each rented office or shop owes its tenant
        /// the rent locked in the lease for DEMOLITION_INDEMNITY_WEEKS week. Like a condo buyback it is
        /// charged in full even into a negative balance. Unknown ids and unrented units cost nothing.
        /// </summary>
        public static double DemolitionIndemnity(TowerState state, IEnumerable<string> unitIds)
        {
            double total = 0;
            foreach (var id in new HashSet<string>(unitIds, StringComparer.Ordinal))
            {
                if (state.Units.TryGetValue(id, out var unit) && unit.Lease != null)
                {
                    total += unit.Lease.Rent * Balance.DemolitionIndemnityWeeks;
                }
            }
            return total;
        }

        /// <summary>A site with no work done yet is paid back in full; once work has started, nothing (construction 8.4).</summary>
        private static Plan PlanSite(TowerState state, string siteId)
        {
            if (!state.Sites.TryGetValue(siteId, out var site)) return Nothing;
            return Plan.Of(() =>
            {
                var x1 = site.X + Balance.UnitCatalog[site.Type].Width - 1;
                foreach (var level in UnitLevels(site))
                {
                    Grid.RemoveOccupant(state.Grid, level, new UnitOccupant { Id = site.Id });
                    Grid.SetStructure(state.Grid, level, site.X, x1, "floor");
                }
                state.Sites.Remove(site.Id);
                if (Construction.SiteProgress(site) > 0 || site.Paid <= 0) return 0;
                return Money.CreditMoney(state, "construction", site.Paid);
            });
        }

        private static Plan PlanUnit(TowerState state, string unitId)
        {
            if (!state.Units.TryGetValue(unitId, out var unit)) return Nothing;
            // Owned condos are bought back first (buyBackCondo), which empties them.
            if (unit.Sale != null) return Plan.Reject(ErrorCodes.CondoOwned);

            return Plan.Of(() =>
            {
                var width = Balance.UnitCatalog[unit.Type].Width;
                var x1 = unit.X + width - 1;
                var indemnity = DemolitionIndemnity(state, new[] { unit.Id });
                if (indemnity > 0) Money.ChargeMoney(state, "rent", indemnity);
                // The crew of an obrador or a cleaning room is not sent away at once: with the unit gone they
                // walk out (construction.ts, cleaning.ts).
                if (unit.Type != "obrador" && unit.Type != "cleaning-room") People.RemovePeopleOfUnit(state, unit.Id);
                foreach (var level in UnitLevels(unit))
                {
                    Grid.RemoveOccupant(state.Grid, level, new UnitOccupant { Id = unit.Id });
                    Grid.SetStructure(state.Grid, level, unit.X, x1, "floor");
                }
                state.Units.Remove(unit.Id);
                UnitEvaluation.ClearUnitLedger(state, unit.Id);
                return 0;
            });
        }

        private static Plan PlanTransport(TowerState state, string transportId)
        {
            if (!state.Transports.TryGetValue(transportId, out var transport)) return Nothing;

            return Plan.Of(() =>
            {
                var landingLevel = Shared.Levels.LevelAbove(transport.Level);
                Grid.RemoveOccupant(state.Grid, transport.Level, new TransportOccupant { Id = transport.Id, Part = "footprint" });
                if (landingLevel != null)
                {
                    Grid.RemoveOccupant(state.Grid, landingLevel.Value, new TransportOccupant { Id = transport.Id, Part = "landing" });
                }
                state.Transports.Remove(transport.Id);
                return 0;
            });
        }

        private static Plan PlanShaft(TowerState state, string shaftId)
        {
            if (!state.Shafts.TryGetValue(shaftId, out var shaft)) return Nothing;
            if (shaft.Cars.Exists(car => car.Riders.Count > 0)) return Plan.Reject(ErrorCodes.ShaftInUse);

            return Plan.Of(() =>
            {
                var waiting = new List<QueueEntry>();
                foreach (var stop in shaft.Queues.Values)
                {
                    waiting.AddRange(stop.Up);
                    waiting.AddRange(stop.Down);
                }
                for (double? level = shaft.Bottom; level != null && level.Value <= shaft.Top;)
                {
                    Grid.RemoveOccupant(state.Grid, level.Value, new ShaftOccupant { Id = shaft.Id });
                    level = Shared.Levels.LevelAbove(level.Value);
                }
                state.Shafts.Remove(shaft.Id);
                foreach (var entry in waiting)
                {
                    var personId = People.ParsePersonId(entry.Person);
                    if (personId != null) People.SetDueStep(state.People, personId.Value, state.Step + 1);
                }
                return 0;
            });
        }

        /// <summary>C-61: above ground the cell above rests on this one; in a basement the cell below hangs from it.</summary>
        private static bool RestsOnFloor(GridState grid, double level, double x)
        {
            var dependent = level > 0 ? Shared.Levels.LevelAbove(level) : Shared.Levels.LevelBelow(level);
            return dependent != null && Structure.HasStructure(grid, dependent.Value, x);
        }

        /// <summary>
        /// Walls and units are never demolished together: a floor run that covers units removes only those
        /// units (and their sites) and leaves the floor as it is. Anything else standing in the span (a shaft,
        /// a transport, ruins) still refuses the run. Null when the span holds no unit.
        /// </summary>
        private static Plan? PlanUnitsInSpan(TowerState state, double level, IReadOnlyList<double> columns)
        {
            var ids = new List<string>();
            var blocked = false;
            foreach (var x in columns)
            {
                var occupant = Grid.OccupantAt(state.Grid, level, x);
                if (occupant == null) continue;
                if (occupant is UnitOccupant unitOccupant)
                {
                    if (!ids.Contains(unitOccupant.Id)) ids.Add(unitOccupant.Id);
                }
                else
                {
                    blocked = true;
                }
            }
            if (ids.Count == 0) return null;
            if (blocked) return Plan.Reject(ErrorCodes.CellOccupied);
            var plans = new List<Plan>();
            foreach (var id in ids)
            {
                var plan = state.Sites.ContainsKey(id) ? PlanSite(state, id) : PlanUnit(state, id);
                if (!plan.Ok) return plan;
                plans.Add(plan);
            }
            return Plan.Of(() =>
            {
                double refund = 0;
                foreach (var plan in plans)
                {
                    if (plan.Ok) refund += plan.Apply!();
                }
                return refund;
            });
        }

        private static Plan PlanFloor(TowerState state, double level, double x0, double x1)
        {
            var grid = state.Grid;
            var all = Structure.ColumnsBetween(x0, x1);
            if (all.Exists(x => IsMainLobbyRow(grid, level, x))) return Plan.Reject(ErrorCodes.MainLobbyProtected);
            var unitPlan = PlanUnitsInSpan(state, level, all);
            if (unitPlan != null) return unitPlan;
            var floorColumns = all.Where(x => Grid.StructureAt(grid, level, x) == "floor").ToList();
            if (floorColumns.Count == 0) return Nothing;
            if (floorColumns.Exists(x => Grid.OccupantAt(grid, level, x) != null)) return Plan.Reject(ErrorCodes.CellOccupied);
            if (floorColumns.Exists(x => RestsOnFloor(grid, level, x))) return Plan.Reject(ErrorCodes.SupportsStructure);

            return Plan.Of(() =>
            {
                foreach (var run in Structure.ColumnRuns(floorColumns)) Grid.ClearStructure(grid, level, run.X0, run.X1);
                return 0;
            });
        }

        private static (double Base, double Height)? BaseLevelOfLobby(GridState grid, double level)
        {
            foreach (var baseLevel in BuildLobby.SkyLobbyLevels)
            {
                var height = BuildLobby.HeightOnLevel(grid, baseLevel);
                if (height != null && BuildLobby.LobbyRows(baseLevel, height.Value).Contains(level)) return (baseLevel, height.Value);
            }
            return null;
        }

        /// <summary>
        /// The main lobby can go when nothing is built above it in the columns removed, and only from
        /// the ends of its run, so it is never split. Its columns become empty ground.
        /// </summary>
        private static Plan PlanMainLobby(TowerState state, List<double> columns)
        {
            var grid = state.Grid;
            var height = grid.MainLobbyHeight!.Value;
            var rows = BuildLobby.LobbyRows(Balance.TowerLayout.MainLobbyFloor, height);
            var first = rows[0];
            bool IsLobby(double x) => Grid.StructureAt(grid, first, x) == "lobby";
            var sorted = new List<double>(columns);
            JsArray.StableSort(sorted, (a, b) => a < b ? -1 : a > b ? 1 : 0);
            var left = sorted[0];
            var right = sorted[sorted.Count - 1];
            var runStart = left;
            while (IsLobby(runStart - 1)) runStart -= 1;
            var runEnd = right;
            while (IsLobby(runEnd + 1)) runEnd += 1;
            var contiguous = true;
            for (var index = 1; index < sorted.Count; index++)
            {
                if (sorted[index] != sorted[index - 1] + 1) contiguous = false;
            }
            if (!contiguous || (left != runStart && right != runEnd)) return Plan.Reject(ErrorCodes.MainLobbyInner);
            var above = Shared.Levels.LevelAbove(rows[rows.Count - 1]);
            for (; above != null; above = Shared.Levels.LevelAbove(above.Value))
            {
                foreach (var x in sorted)
                {
                    if (Grid.StructureAt(grid, above.Value, x) != null || Grid.OccupantAt(grid, above.Value, x) != null)
                    {
                        return Plan.Reject(ErrorCodes.MainLobbyCovered);
                    }
                }
            }
            foreach (var row in rows)
            {
                if (sorted.Exists(x => Grid.OccupantAt(grid, row, x) != null)) return Plan.Reject(ErrorCodes.CellOccupied);
            }

            return Plan.Of(() =>
            {
                foreach (var row in rows)
                {
                    foreach (var run in Structure.ColumnRuns(sorted)) Grid.ClearStructure(grid, row, run.X0, run.X1);
                }
                SendPeopleToStreet(state, first, sorted);
                var stillThere = grid.Levels.TryGetValue(JsNumber.ToJsString(first), out var row0) && row0.Structure.Exists(span => span.Kind == "lobby");
                if (!stillThere) grid.MainLobbyHeight = null;
                return 0;
            });
        }

        /// <summary>People standing on demolished lobby cells are outside now: they come back in from the edge of the map.</summary>
        private static void SendPeopleToStreet(TowerState state, double level, List<double> columns)
        {
            var pool = state.People;
            var first = columns[0];
            var last = columns[columns.Count - 1];
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Level[slot] != level) continue;
                var column = pool.Column[slot];
                if (column >= first && column <= last) Trek.SendToStreet(state, slot);
            }
        }

        /// <summary>C-21 and 8.3: the main lobby goes only from its ends with nothing above it (PlanMainLobby); sky lobby columns turn into floor on every row.</summary>
        private static Plan PlanLobby(TowerState state, double level, double x0, double x1)
        {
            var grid = state.Grid;
            var lobbyColumns = Structure.ColumnsBetween(x0, x1).Where(x => Grid.StructureAt(grid, level, x) == "lobby").ToList();
            if (lobbyColumns.Count == 0) return Nothing;
            if (lobbyColumns.Exists(x => IsMainLobbyRow(grid, level, x))) return PlanMainLobby(state, lobbyColumns);
            var sky = BaseLevelOfLobby(grid, level);
            if (sky == null) return Nothing;
            var skyBase = sky.Value.Base;
            var skyHeight = sky.Value.Height;

            return Plan.Of(() =>
            {
                foreach (var row in BuildLobby.LobbyRows(skyBase, skyHeight))
                {
                    foreach (var run in Structure.ColumnRuns(lobbyColumns)) Grid.SetStructure(grid, row, run.X0, run.X1, "floor");
                }
                return 0;
            });
        }

        private static Plan PlanRuins(TowerState state, double level, double x)
        {
            if (Grid.OccupantAt(state.Grid, level, x)?.Kind != "ruins") return Nothing;
            return Plan.Of(() =>
            {
                Grid.ClearRuinsAt(state.Grid, level, x);
                return 0;
            });
        }

        private static Plan PlanTarget(TowerState state, DemolishTarget target)
        {
            switch (target)
            {
                case DemolishUnit unit:
                    return state.Sites.ContainsKey(unit.Id) ? PlanSite(state, unit.Id) : PlanUnit(state, unit.Id);
                case DemolishTransport transport:
                    return PlanTransport(state, transport.Id);
                case DemolishShaft shaft:
                    return PlanShaft(state, shaft.Id);
                case DemolishFloor floor:
                    return PlanFloor(state, floor.Level, floor.X0, floor.X1);
                case DemolishLobby lobby:
                    return PlanLobby(state, lobby.Level, lobby.X0, lobby.X1);
                case DemolishRuins ruins:
                    return PlanRuins(state, ruins.Level, ruins.X);
                default:
                    return Plan.Reject(ErrorCodes.InvalidCommand);
            }
        }

        private static bool IsWellFormed(DemolishTarget target)
        {
            switch (target)
            {
                case DemolishUnit unit:
                    return unit.Id != null;
                case DemolishTransport transport:
                    return transport.Id != null;
                case DemolishShaft shaft:
                    return shaft.Id != null;
                case DemolishFloor floor:
                    return Structure.IsInteger(floor.Level) && Structure.IsInteger(floor.X0) && Structure.IsInteger(floor.X1) && floor.X0 <= floor.X1;
                case DemolishLobby lobby:
                    return Structure.IsInteger(lobby.Level) && Structure.IsInteger(lobby.X0) && Structure.IsInteger(lobby.X1) && lobby.X0 <= lobby.X1;
                case DemolishRuins ruins:
                    return Structure.IsInteger(ruins.Level) && Structure.IsInteger(ruins.X);
                default:
                    return false;
            }
        }

        /// <summary>Section 8.3 to 8.5. Every check runs before anything changes, so a rejection leaves the tower as it was.</summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var target = ((DemolishCommand)command).Target;
            if (target == null || !IsWellFormed(target)) return Structure.Reject(ErrorCodes.InvalidCommand);
            var plan = PlanTarget(context.State, target);
            if (!plan.Ok) return Structure.Reject(plan.Error!);
            // Only a construction site with no work done yet pays anything back (construction 8.4).
            var refund = plan.Apply!();
            return Structure.Accept(0, refund);
        }
    }
}

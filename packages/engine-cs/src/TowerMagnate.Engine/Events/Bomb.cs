using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Opens the 09:00 bomb threat, or not. Scenarios swap the daily roll for their own.</summary>
    public delegate void BombRoll(StepContext context);

    /// <summary>Port of events/bomb.ts.</summary>
    public static class Bomb
    {
        private const double RollStepOfDay = Balance.BombRollHour * Calendar.StepsPerHour;
        private const double ExplodeStepOfDay = Balance.BombExplodeHour * Calendar.StepsPerHour;

        public static double UnitNumber(Unit unit) => People.ParseUnitNumber(unit.Id) ?? 0;

        /// <summary>Units a bomb can be hidden in, in increasing unit id: every unit but lobbies and the cathedral.</summary>
        public static List<Unit> BombCandidates(TowerState state)
        {
            var candidates = state.Units.Values.Where(unit => unit.Type != "lobby" && unit.Type != "cathedral").ToList();
            JsArray.StableSort(candidates, (a, b) => UnitNumber(a).CompareTo(UnitNumber(b)));
            return candidates;
        }

        private static BombCell DrawBombCell(TowerState state, List<Unit> candidates)
        {
            var unit = candidates[(int)Rng.NextInt(state.Rng, 0, candidates.Count - 1)];
            var x = Rng.NextInt(state.Rng, unit.X, unit.X + Balance.UnitCatalog[unit.Type].Width - 1);
            return new BombCell { X = x, Level = unit.Level };
        }

        /// <summary>
        /// Opens a bomb threat without the daily roll: draws the unit and the column, fixes the ransom
        /// for the current rating and emits the alert. Null while a disaster is active or with no unit
        /// to hide the bomb in.
        /// </summary>
        public static BombThreat? OpenRandomBombThreat(StepContext context)
        {
            var state = context.State;
            if (Decisions.HasActiveDisaster(state)) return null;
            var candidates = BombCandidates(state);
            if (candidates.Count == 0) return null;
            var ransom = Balance.BombRansom(state.Stars);
            var threat = Decisions.OpenBombThreat(context, ransom, DrawBombCell(state, candidates))!;
            context.Events.AddRange(News.EmitNews(state, "news.bombThreat", new NewsTarget { EventId = threat.Id }));
            return threat;
        }

        /// <summary>Whether a threat could open now: 2 stars or more, no disaster active and a unit to hide it in.</summary>
        public static bool CanOpenBombThreat(TowerState state) =>
            state.Stars >= Balance.BombMinStars && !Decisions.HasActiveDisaster(state) && BombCandidates(state).Count > 0;

        /// <summary>Events phase item 3: the 09:00 roll, made only when every condition holds.</summary>
        public static void RollBombThreat(StepContext context)
        {
            var state = context.State;
            if (!CanOpenBombThreat(state)) return;
            if (Rng.NextInt(state.Rng, 0, Balance.BombDailyOdds - 1) != 0) return;
            OpenRandomBombThreat(context);
        }

        /// <summary>Ends a threat whose ransom was just paid. Guards have not left their offices yet.</summary>
        public static void EndPaidBombThreat(TowerState state, string eventId)
        {
            state.ActiveEvents = state.ActiveEvents.FindAll(active => active.Id != eventId);
        }

        /// <summary>The search starts once the decision closed with `refuse`, by answer or at the deadline.</summary>
        private static void StartSearchAfterRefusal(StepContext context, BombThreat threat)
        {
            if (threat.Search != null || threat.Decision.Choice != "refuse") return;
            context.Events.AddRange(News.EmitNews(context.State, "news.bombSearch", new NewsTarget { EventId = threat.Id }));
            BombSearch.StartBombSearch(context, threat, threat.Bomb.Level);
        }

        private static List<double> StepsAway(double from, double count, Func<double, double?> next)
        {
            var levels = new List<double>();
            double? level = from;
            for (var step = 0; step < count; step++)
            {
                level = level == null ? null : next(level.Value);
                if (level != null) levels.Add(level.Value);
            }
            return levels;
        }

        /// <summary>Levels of the blast box in level order, cut to the site; level 1 is never in it.</summary>
        public static List<double> BlastLevels(double bombLevel)
        {
            var below = StepsAway(bombLevel, Balance.BombBlastLevelsBelow, Levels.LevelBelow);
            below.Reverse();
            var above = StepsAway(bombLevel, Balance.BombBlastLevelsAbove, Levels.LevelAbove);
            return below.Concat(new[] { bombLevel }).Concat(above)
                .Where(level =>
                    level >= Levels.LowestBuildableLevel &&
                    level <= Levels.TopFloorLevel &&
                    level != Balance.TowerLayout.MainLobbyFloor)
                .ToList();
        }

        public static ColumnSpan BlastColumns(double bombX) => new ColumnSpan
        {
            X0 = JsMath.Max(Levels.FirstColumn, bombX - Balance.BombBlastColumnsLeft),
            X1 = JsMath.Min(Levels.LastColumn, bombX + Balance.BombBlastColumnsRight),
        };

        private static List<Unit> UnitsInBox(TowerState state, List<double> levels, double x0, double x1)
        {
            // A JS Set keeps insertion order; the list does the same and the set only answers membership.
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var level in levels)
            {
                foreach (var span in Grid.OverlappingOccupants(state.Grid, level, x0, x1))
                {
                    if (span.Occupant is UnitOccupant unit && seen.Add(unit.Id)) ids.Add(unit.Id);
                }
            }
            var units = new List<Unit>();
            foreach (var id in ids)
            {
                if (state.Units.TryGetValue(id, out var unit) && unit.Type != "cathedral") units.Add(unit);
            }
            JsArray.StableSort(units, (a, b) => UnitNumber(a).CompareTo(UnitNumber(b)));
            return units;
        }

        /// <summary>Like a demolition, with no refund and no condo buyback; every cell of the unit turns to ruins.</summary>
        public static List<CellRange> DestroyUnit(TowerState state, Unit unit)
        {
            var x1 = unit.X + Balance.UnitCatalog[unit.Type].Width - 1;
            var ruined = new List<CellRange>();
            People.RemovePeopleOfUnit(state, unit.Id);
            var grid = state.Grid;
            foreach (var level in Demolish.UnitLevels(unit))
            {
                Grid.RemoveOccupant(grid, level, new UnitOccupant { Id = unit.Id });
                Grid.SetStructure(grid, level, unit.X, x1, "floor");
                Grid.AddOccupant(grid, level, unit.X, x1, new RuinsOccupant());
                ruined.Add(new CellRange { Level = level, X0 = unit.X, X1 = x1 });
            }
            // A new units record, so the memos kept by units record drop the unit at once.
            var units = state.Units.Copy(kept => kept);
            units.Remove(unit.Id);
            state.Units = units;
            UnitEvaluation.ClearUnitLedger(state, unit.Id);
            Parking.ReleaseParkingSpace(state, UnitNumber(unit));
            return ruined;
        }

        /// <summary>Cells of the box with structure and nothing on them turn to ruins.</summary>
        private static List<CellRange> RuinEmptyCells(TowerState state, double level, double x0, double x1)
        {
            var empty = Structure.ColumnsBetween(x0, x1)
                .Where(x => Grid.StructureAt(state.Grid, level, x) != null && Grid.OccupantAt(state.Grid, level, x) == null)
                .ToList();
            return Structure.ColumnRuns(empty).Select(run =>
            {
                Grid.AddOccupant(state.Grid, level, run.X0, run.X1, new RuinsOccupant());
                return new CellRange { Level = level, X0 = run.X0, X1 = run.X1 };
            }).ToList();
        }

        /// <summary>Ruins the blast box around the bomb and returns every cell that became ruins.</summary>
        public static List<CellRange> RuinBlastBox(TowerState state, BombCell bomb)
        {
            var levels = BlastLevels(bomb.Level);
            var columns = BlastColumns(bomb.X);
            var ruined = new List<CellRange>();
            foreach (var unit in UnitsInBox(state, levels, columns.X0, columns.X1)) ruined.AddRange(DestroyUnit(state, unit));
            foreach (var level in levels) ruined.AddRange(RuinEmptyCells(state, level, columns.X0, columns.X1));
            return ruined;
        }

        /// <summary>Events phase item 4: an unfound bomb explodes at 13:00 and the threat ends.</summary>
        private static void Explode(StepContext context, BombThreat threat)
        {
            var state = context.State;
            var cells = RuinBlastBox(state, threat.Bomb);
            context.Graph?.Rebuild(state);
            context.Events.Add(new DisasterEvent { Step = state.Step, Kind = "bomb", Cells = cells });
            var target = new NewsTarget { EventId = threat.Id, Params = new NoticeParams { Level = threat.Bomb.Level } };
            context.Events.AddRange(News.EmitNews(state, "news.bombExploded", target));
            Decisions.EndDisaster(context, threat.Id);
        }

        private static BombThreat? ActiveBombThreat(TowerState state) =>
            state.ActiveEvents.OfType<BombThreat>().FirstOrDefault();

        /// <summary>Bomb work of the events phase that is not the search itself: refusal, roll and explosion.</summary>
        public static void RunBombSchedule(StepContext context, BombRoll? roll = null)
        {
            var threat = ActiveBombThreat(context.State);
            if (threat != null) StartSearchAfterRefusal(context, threat);
            var stepOfDay = context.State.Step % Clock.StepsPerDay;
            if (stepOfDay == RollStepOfDay) (roll ?? RollBombThreat)(context);
            var current = ActiveBombThreat(context.State);
            if (stepOfDay == ExplodeStepOfDay && current != null) Explode(context, current);
        }
    }
}

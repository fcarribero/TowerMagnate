using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class LongRunCommand
    {
        public LongRunCommand(double day, Command command)
        {
            Day = day;
            Command = command;
        }

        /// <summary>Whole days after the start; the command goes in at 00:00.</summary>
        public double Day { get; }
        public Command Command { get; }
    }

    internal sealed class LongRunResult
    {
        /// <summary>Hash of the state at the end of each day played, in day order.</summary>
        public List<string> DailyHashes { get; } = new List<string>();
        public List<CommandResult> Results { get; } = new List<CommandResult>();
        public TowerState State { get; set; } = null!;
        /// <summary>The state saved at the end of `LongRunSnapshotDay`, when the run got that far.</summary>
        public string? Snapshot { get; set; }
    }

    /// <summary>Port of testing/long-run.ts.</summary>
    internal static class LongRun
    {
        public const double LongRunSeed = 35;
        public const int LongRunDays = 35;
        public const int LongRunSnapshotDay = 14;

        private const double TopLevel = 100;
        private const double TowerX0 = 0;
        private const double TowerX1 = 199;
        private static readonly double[] ShaftColumns = { 20, 60, 100, 140 };
        private const double ShaftTop = 30;
        private const double ShaftCars = 2;
        /// <summary>Office columns between the shafts, 20 per floor.</summary>
        private static readonly double[] OfficeColumns =
        {
            0, 9, 24, 33, 42, 51, 64, 73, 82, 91, 104, 113, 122, 131, 144, 153, 162, 171, 180, 189,
        };
        /// <summary>Condo columns between the shafts, 9 per floor.</summary>
        private static readonly double[] CondoColumns = { 0, 24, 40, 64, 80, 104, 120, 144, 160 };

        /// <summary>100 floors with four standard shafts serving levels 1 to 30; everything else is built by the script.</summary>
        public static TowerState LongRunTower(double seed = LongRunSeed)
        {
            var plan = TowerBuilder.PlainTowerPlan(TopLevel, TowerX0, TowerX1);
            plan.Seed = seed;
            plan.Shafts = ShaftColumns.Select(x => new PlannedShaft { Type = "standard", X = x, Bottom = 1, Top = ShaftTop, Cars = ShaftCars }).ToList();
            return TowerBuilder.BuildTower(plan).State;
        }

        private static IEnumerable<LongRunCommand> Offices(double day, double level, IEnumerable<double> columns) =>
            columns.Select(x => new LongRunCommand(day, new BuildUnitCommand { UnitType = "office", X = x, Level = level }));

        private static IEnumerable<LongRunCommand> Condos(double day, double level, IEnumerable<double> columns) =>
            columns.Select(x => new LongRunCommand(day, new BuildUnitCommand { UnitType = "condo", X = x, Level = level }));

        /// <summary>The tower grows over the 5 weeks, on both sides of the snapshot day.</summary>
        public static List<LongRunCommand> LongRunScript()
        {
            var script = new List<LongRunCommand>();
            script.AddRange(Offices(0, 2, OfficeColumns));
            script.AddRange(Offices(0, 3, OfficeColumns.Take(10)));
            script.AddRange(Offices(7, 3, OfficeColumns.Skip(10)));
            script.AddRange(Condos(10, 12, CondoColumns.Take(3)));
            script.Add(new LongRunCommand(17, new BuildTransportCommand { TransportType = "stairs", X = 64, Level = 12 }));
            script.AddRange(Condos(17, 13, CondoColumns.Take(3)));
            script.AddRange(Offices(24, 4, OfficeColumns.Take(6)));
            script.AddRange(Offices(31, 5, OfficeColumns.Take(4)));
            return script;
        }

        /// <summary>
        /// Plays days `fromDay` up to `toDay` (exclusive) of the script on `tower`, hashing each day. The
        /// tower is played in place.
        /// </summary>
        public static LongRunResult PlayLongRun(TowerState tower, int fromDay, int toDay = LongRunDays, IReadOnlyList<LongRunCommand>? script = null)
        {
            script ??= LongRunScript();
            var run = new LongRunResult();
            var state = tower;
            for (var day = fromDay; day < toDay; day++)
            {
                var commands = Listing.ListingCommands(state);
                commands.AddRange(script.Where(entry => entry.Day == day).Select(entry => entry.Command));
                var queued = commands.Select((command, index) => new QueuedCommand { Id = "d" + day + "." + index, Command = command }).ToList();
                var outcome = AcceptStars.StepAcceptingStars(state, queued, (int)Clock.StepsPerDay);
                state = outcome.State;
                run.Results.AddRange(outcome.Results);
                run.DailyHashes.Add(Hash.HashState(state));
                if (day + 1 == LongRunSnapshotDay) run.Snapshot = Serialization.SerializeState(state);
            }
            run.State = state;
            return run;
        }

        /// <summary>Loads a saved snapshot and plays the rest of the 5 weeks from it.</summary>
        public static LongRunResult ResumeLongRun(string snapshot) =>
            PlayLongRun(Serialization.DeserializeState(snapshot), LongRunSnapshotDay);
    }
}

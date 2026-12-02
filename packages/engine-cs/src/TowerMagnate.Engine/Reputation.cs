using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of reputation.ts. Segments are their TS strings.</summary>
    public static class Reputation
    {
        /// <summary>The reputation of a segment, 0 to 100; 50 until anything moved it.</summary>
        public static double ReputationOf(TowerState state, string segment)
        {
            var reputation = state.Progress?.Reputation;
            return reputation != null && reputation.TryGetValue(segment, out var value) ? value : Shared.Progress.ReputationStart;
        }

        private static double ClampReputation(double value) =>
            JsMath.Min(Shared.Progress.ReputationMax, JsMath.Max(0, JsMath.Round(value)));

        /// <summary>Moves a segment's reputation by `amount` points, staying within 0 and 100.</summary>
        public static void AddReputation(TowerState state, string segment, double amount)
        {
            var progress = Milestones.ProgressOf(state);
            progress.Reputation ??= new JsRecord<double>();
            progress.Reputation.Set(segment, ClampReputation(ReputationOf(state, segment) + amount));
        }

        /// <summary>
        /// How much more often interested people come to a unit of `type`: 0.5 at reputation 0, 1 at 50
        /// and 1.5 at 100. Units outside the segments are not affected.
        /// </summary>
        public static double ReputationDemandFactor(TowerState state, string type)
        {
            var segment = Shared.Progress.ReputationSegmentOf(type);
            if (segment == null) return 1;
            return 0.5 + ReputationOf(state, segment) / Shared.Progress.ReputationMax;
        }

        /// <summary>
        /// Where the grades of a segment point: 50 with no graded unit, 100 with all graded good and 0
        /// with all graded poor.
        /// </summary>
        public static double ReputationTarget(TowerState state, string segment)
        {
            double graded = 0;
            double score = 0;
            foreach (var unit in state.Units.Values)
            {
                if (unit.Evaluation == null || Shared.Progress.ReputationSegmentOf(unit.Type) != segment) continue;
                graded += 1;
                if (unit.Evaluation == "good") score += 1;
                if (unit.Evaluation == "poor") score -= 1;
            }
            var start = Shared.Progress.ReputationStart;
            return graded == 0 ? start : start + (start * score) / graded;
        }

        /// <summary>
        /// Every day at 00:00 each segment moves a share of the way toward where its grades point, at
        /// least one point while it is not there, so a week of steady grades brings it most of the way.
        /// </summary>
        public static readonly ScheduledHook ReputationHook = new ScheduledHook(
            "reputation",
            HookSchedule.EveryDay(0, 0),
            (context, _) =>
            {
                var state = context.State;
                foreach (var segment in Shared.Progress.ReputationSegments)
                {
                    var current = ReputationOf(state, segment);
                    var gap = ReputationTarget(state, segment) - current;
                    if (Math.Abs(gap) < 1) continue;
                    var move = gap * Shared.Progress.ReputationDailyShare;
                    AddReputation(state, segment, Math.Abs(move) < 1 ? JsMath.Sign(gap) : move);
                }
            });
    }
}

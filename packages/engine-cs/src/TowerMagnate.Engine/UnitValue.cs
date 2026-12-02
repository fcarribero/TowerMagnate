using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    public sealed class UnitValueResult
    {
        public UnitValueResult(double own, double value, string? pulledBy)
        {
            Own = own;
            Value = value;
            PulledBy = pulledBy;
        }

        /// <summary>The unit's own value, fair price over price.</summary>
        public double Own { get; }
        /// <summary>The value after the pull of the worst neighbor.</summary>
        public double Value { get; }
        /// <summary>The neighbor that pulled the value down, or null.</summary>
        public string? PulledBy { get; }
    }

    /// <summary>Port of unit-value.ts.</summary>
    public static class UnitValue
    {
        /// <summary>Score of the average of every trip filed in the tower; 3, the neutral point, with none.</summary>
        public static double TowerScore(TowerState state)
        {
            double sum = 0;
            double count = 0;
            foreach (var flat in state.TripLedger.Values)
            {
                for (var at = 1; at < flat.Count; at += 2)
                {
                    sum += flat[at];
                    count += 1;
                }
            }
            return count == 0 ? Balance.TowerScoreDefault : StressScore.Score(sum / count);
        }

        /// <summary>
        /// The stress score of a unit's occupants: the score of its base stress, or the tower score when
        /// it has no trips in its window, plus 1 with a noise source close by, never past 10. `noisy` and
        /// `tower` are worked out when left out (null).
        /// </summary>
        public static double OccupantScore(TowerState state, Unit unit, bool? noisy = null, double? tower = null)
        {
            var isNoisy = noisy ?? Noise.IsNoisy(state, unit);
            var average = UnitEvaluation.WindowAverage(state, unit);
            var score = average == null
                ? (tower ?? TowerScore(state))
                : StressScore.Score(UnitEvaluation.GuardedBase(state, unit, average.Value));
            return JsMath.Min(Balance.StressScoreMax, score + (isNoisy ? Balance.EvalNoiseScore : 0));
        }

        /// <summary>Percent the occupants' score adds to the fair price: +30 at 0, 0 at 3, -50 at 10.</summary>
        public static double OccupantPercent(double score)
        {
            var values = Balance.FairPriceStressPercent;
            if (score <= values.NeutralAt) return values.Best * (1 - score / values.NeutralAt);
            return values.Worst * (score - values.NeutralAt) / (Balance.StressScoreMax - values.NeutralAt);
        }

        /// <summary>
        /// True while a unit has someone who pays for it: an office or shop with a lease, a sold condo, a
        /// hotel room with a stay in progress. Only these pull their neighbors down.
        /// </summary>
        public static bool HasOccupants(Unit unit)
        {
            if (unit.Type == "condo") return unit.Sale != null;
            if (unit.Type == "office" || unit.Type == "retail-shop") return unit.Lease != null;
            return unit.Hotel?.StayEndStep != null;
        }

        /// <summary>What the occupants pay: the stay's nightly rate for a room, the unit's price otherwise.</summary>
        public static double PaidPrice(Unit unit) => unit.Hotel?.StayRate ?? unit.Price;

        /// <summary>
        /// The price a unit's value is measured against: what the occupants pay for a rented unit, and
        /// the condo base price for a condo, so a condo's grade never depends on what it sold for.
        /// </summary>
        public static double GradedPrice(Unit unit) =>
            unit.Type == "condo" ? Shared.Pricing.BasePrice("condo") : PaidPrice(unit);

        /// <summary>
        /// Fair price over the graded price (`GradedPrice`); infinite when nothing is paid. `factors` carries the
        /// tower-wide numbers when many units are valued at once; with `noisy` set it overrides the noise check.
        /// With `factors.OwnValues` the value is worked out once per unit and reused, which the 00:00
        /// pass relies on: there the noise flag always agrees with `factors.Noisy`.
        /// </summary>
        public static double OwnValue(TowerState state, Unit unit, bool? noisy = null, AppraisalFactors? factors = null)
        {
            var used = factors ?? Appraisal.AppraisalFactorsOf(state);
            if (used.OwnValues != null && used.OwnValues.TryGetValue(unit.Id, out var known)) return known;
            var paid = GradedPrice(unit);
            var applied = noisy == null
                ? used
                : used.WithNoisy(noisy.Value ? new HashSet<string> { unit.Id } : new HashSet<string>());
            var value = paid <= 0 ? double.PositiveInfinity : Appraisal.ComputeAppraisal(state, unit, applied) / paid;
            if (used.OwnValues != null) used.OwnValues[unit.Id] = value;
            return value;
        }

        /// <summary>
        /// The unit's value for its grade: its own value, pulled 15% of the way toward the lowest own value
        /// among the occupied units that touch it when that one is lower. Neighbors count with their own
        /// value, before any pull of theirs, so a poor unit lowers the units around it and no further.
        /// </summary>
        public static UnitValueResult Of(TowerState state, Unit unit, bool? noisy = null, AppraisalFactors? factors = null)
        {
            var used = factors ?? Appraisal.AppraisalFactorsOf(state);
            var own = OwnValue(state, unit, noisy, used);
            Unit? worst = null;
            var lowest = own;
            foreach (var neighbor in Neighbors.TouchingUnits(state, unit, used.Levels))
            {
                if (!HasOccupants(neighbor)) continue;
                var value = OwnValue(state, neighbor, null, used);
                if (value < lowest)
                {
                    lowest = value;
                    worst = neighbor;
                }
            }
            if (worst == null || double.IsPositiveInfinity(own)) return new UnitValueResult(own, own, null);
            return new UnitValueResult(own, own - Balance.NeighborPull * (own - lowest), worst.Id);
        }
    }
}

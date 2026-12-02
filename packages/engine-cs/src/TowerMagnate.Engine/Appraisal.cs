using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Tower-wide numbers every appraisal of one day shares. TS spreads this record (`{ ...factors, noisy }`);
    /// `With...` make the same copy. The sets and maps are only looked up, never enumerated.
    /// </summary>
    public sealed class AppraisalFactors
    {
        public double Amenities { get; set; }
        /// <summary>Stress score of the whole tower, used by units with no trips of their own.</summary>
        public double TowerScore { get; set; }
        /// <summary>Units with a noise source close by; worked out per unit when left out (null).</summary>
        public HashSet<string>? Noisy { get; set; }
        /// <summary>Own values already worked out in this pass, so a unit's neighbors do not redo them.</summary>
        public Dictionary<string, double>? OwnValues { get; set; }
        /// <summary>Evaluated units by level, so neighbor lookups do not scan every unit.</summary>
        public LevelIndex? Levels { get; set; }
        /// <summary>The parking each unit asks for, by unit number; worked out when left out.</summary>
        public Dictionary<double, string>? Parking { get; set; }

        public AppraisalFactors Copy() => (AppraisalFactors)MemberwiseClone();

        public AppraisalFactors WithNoisy(HashSet<string>? noisy)
        {
            var copy = Copy();
            copy.Noisy = noisy;
            return copy;
        }

        public AppraisalFactors WithOwnValues(Dictionary<string, double>? ownValues)
        {
            var copy = Copy();
            copy.OwnValues = ownValues;
            return copy;
        }
    }

    /// <summary>Port of appraisal.ts.</summary>
    public static class Appraisal
    {
        public static AppraisalFactors AppraisalFactorsOf(TowerState state)
        {
            double amenities = 0;
            foreach (var unit in state.Units.Values)
            {
                if (Array.IndexOf(Balance.AppraisalAmenityTypes, unit.Type) >= 0) amenities += 1;
            }
            return new AppraisalFactors
            {
                Amenities = amenities,
                TowerScore = UnitValue.TowerScore(state),
                Parking = UnitParking.ParkingByUnit(state),
            };
        }

        /// <summary>-10 for a unit of the tower whose people ask for parking and miss it, otherwise 0.</summary>
        private static double ParkingPercent(TowerState state, Unit? unit, AppraisalFactors factors)
        {
            if (unit == null || !state.Units.ContainsKey(unit.Id)) return 0;
            var parking = factors.Parking ?? UnitParking.ParkingByUnit(state);
            return parking.TryGetValue(Units.UnitNumber(unit.Id), out var asked) && asked == UnitParking.Missing
                ? Balance.FairPriceNoParkingPercent
                : 0;
        }

        private static double ScoreOf(TowerState state, Unit? unit, AppraisalFactors factors)
        {
            if (unit == null || !state.Units.ContainsKey(unit.Id)) return factors.TowerScore;
            bool? noisy = factors.Noisy != null ? factors.Noisy.Contains(unit.Id) : (bool?)null;
            return UnitValue.OccupantScore(state, unit, noisy, factors.TowerScore);
        }

        /// <summary>
        /// The fair price of a priced unit: its base price moved by the tower's stars, the amenities in
        /// the tower, the stress score of the unit's occupants (the tower's for a unit still to be
        /// built) and parking its people ask for and miss, kept inside the appraisal range. Whole money;
        /// 0 for a unit with no price.
        /// </summary>
        public static double ComputeAppraisal(TowerState state, Unit unit, AppraisalFactors? factors = null) =>
            Compute(state, unit.Type, unit, factors ?? AppraisalFactorsOf(state));

        /// <summary>The fair price a unit still to be built, given only by type, would start at.</summary>
        public static double ComputeAppraisal(TowerState state, string unitType, AppraisalFactors? factors = null) =>
            Compute(state, unitType, null, factors ?? AppraisalFactorsOf(state));

        private static double Compute(TowerState state, string type, Unit? unit, AppraisalFactors factors)
        {
            var basePrice = Shared.Pricing.BasePrice(type);
            if (basePrice == 0) return 0;
            var stars = (state.Stars - 1) * Balance.AppraisalStarPercent;
            var amenities = JsMath.Min(
                factors.Amenities * Balance.AppraisalAmenityPercentEach,
                Balance.AppraisalAmenityPercentCap);
            var synergy = unit != null ? Synergies.SynergyPercent(state, unit) : Synergies.SynergyPercent(state, type);
            var percent =
                100 +
                stars +
                amenities +
                UnitValue.OccupantPercent(ScoreOf(state, unit, factors)) +
                ParkingPercent(state, unit, factors) +
                synergy;
            var clamped = JsMath.Min(
                Balance.AppraisalRangePercent.Max,
                JsMath.Max(Balance.AppraisalRangePercent.Min, percent));
            return JsMath.Round(basePrice * clamped / 100);
        }

        /// <summary>Starts a new unit at its current appraisal, with the price set to it.</summary>
        public static void StartAtAppraisal(TowerState state, Unit unit)
        {
            var appraisal = ComputeAppraisal(state, unit);
            unit.Appraisal = appraisal;
            unit.Price = appraisal;
        }

        private static int CompareNumbers(double a, double b)
        {
            var difference = a - b;
            return difference < 0 ? -1 : difference > 0 ? 1 : 0;
        }

        /// <summary>The units of the tower in unit order.</summary>
        internal static List<Unit> UnitsInOrder(TowerState state)
        {
            var units = new List<Unit>(state.Units.Values);
            JsArray.StableSort(units, (a, b) => CompareNumbers(Units.UnitNumber(a.Id), Units.UnitNumber(b.Id)));
            return units;
        }

        /// <summary>Recomputes the appraisal of every priced unit, in unit order. Runs at 00:00 after the grades.</summary>
        public static void StoreDailyAppraisals(TowerState state)
        {
            var factors = AppraisalFactorsOf(state).WithNoisy(Noise.NoisyUnitIds(state));
            foreach (var unit in UnitsInOrder(state))
            {
                var appraisal = ComputeAppraisal(state, unit, factors);
                if (appraisal == unit.Appraisal) continue;
                StepCopy.WritableUnit(state, unit);
                unit.Appraisal = appraisal;
            }
        }
    }
}

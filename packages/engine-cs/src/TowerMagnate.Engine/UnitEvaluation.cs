using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of unit-evaluation.ts.</summary>
    public static class UnitEvaluation
    {
        private static readonly string[] EvaluatedTypes =
        {
            "office",
            "retail-shop",
            "condo",
            "single-room",
            "double-room",
            "suite",
        };

        private static readonly string[] HotelRoomTypes = { "single-room", "double-room", "suite" };

        public static bool IsEvaluatedUnit(Unit unit) => Array.IndexOf(EvaluatedTypes, unit.Type) >= 0;

        private static bool IsHotelRoom(Unit unit) => Array.IndexOf(HotelRoomTypes, unit.Type) >= 0;

        /// <summary>Steps `[from, to]` whose ended trips count for the unit's base at `step` (SE-12).</summary>
        private static (double From, double To)? WindowOf(Unit unit, double step)
        {
            if (IsHotelRoom(unit))
            {
                var checkIn = unit.Hotel?.CheckInStep;
                if (checkIn == null) return null;
                var stayEnd = unit.Hotel?.StayEndStep ?? step;
                return (checkIn.Value, JsMath.Min(stayEnd, step));
            }
            return (step - Balance.StressWindowSteps, step - 1);
        }

        private static (double Sum, double Count) TripsInWindow(TowerState state, Unit unit, double step)
        {
            var window = WindowOf(unit, step);
            double sum = 0;
            double count = 0;
            if (window == null) return (sum, count);
            if (!state.UnitLedger.TryGetValue(unit.Id, out var flat)) return (sum, count);
            for (var at = 0; at < flat.Count; at += 2)
            {
                var endStep = flat[at];
                if (endStep < window.Value.From || endStep > window.Value.To) continue;
                sum += flat[at + 1];
                count += 1;
            }
            return (sum, count);
        }

        /// <summary>Average trip stress in the unit's window at `step` (the state's step when null), or null with no trips, in one pass.</summary>
        public static double? WindowAverage(TowerState state, Unit unit, double? step = null)
        {
            var (sum, count) = TripsInWindow(state, unit, step ?? state.Step);
            return count == 0 ? (double?)null : Math.Floor(sum / count);
        }

        /// <summary>Base stress B: the average trip stress in the unit's window, rounded down, 0 with no trips.</summary>
        public static double UnitBase(TowerState state, Unit unit, double? step = null)
        {
            var (sum, count) = TripsInWindow(state, unit, step ?? state.Step);
            return count == 0 ? 0 : Math.Floor(sum / count);
        }

        /// <summary>Access control in the tower takes stress off condos and suites (service-units 2.3).</summary>
        public static double GuardedBase(TowerState state, Unit unit, double baseStress)
        {
            if (unit.Type != "condo" && unit.Type != "suite") return baseStress;
            var level = SecurityUpgrades.BestSecurityUpgrade(state, "accessControl");
            return level == 0 ? baseStress : JsMath.Max(0, baseStress - level * Balance.SecurityAccessControlScore);
        }

        /// <summary>The grade of the unit at `state.Step`: its value against its neighbors, at the tower rating.</summary>
        public static string GradeUnit(TowerState state, Unit unit, bool? noisy = null, AppraisalFactors? factors = null)
        {
            var isNoisy = noisy ?? Noise.IsNoisy(state, unit);
            return Evaluation.GradeOfValue(UnitValue.Of(state, unit, isNoisy, factors).Value, state.Stars);
        }

        /// <summary>
        /// Grades the unit and stores the grade: lease end, condo evaluation and hotel stay end (SE-19).
        /// The fair price is brought up to date first, so the decision and the window agree.
        /// </summary>
        public static string StoreGrade(TowerState state, Unit unit, bool? noisy = null, AppraisalFactors? factors = null)
        {
            var isNoisy = noisy ?? Noise.IsNoisy(state, unit);
            var shared = factors ?? Appraisal.AppraisalFactorsOf(state);
            StepCopy.WritableUnit(state, unit);
            var own = shared.WithNoisy(isNoisy ? new HashSet<string> { unit.Id } : new HashSet<string>());
            unit.Appraisal = Appraisal.ComputeAppraisal(state, unit, own);
            // The unit's own value comes from the fair price just stored, so grading does not redo it.
            var ownValues = shared.OwnValues ?? new Dictionary<string, double>();
            var paid = UnitValue.GradedPrice(unit);
            ownValues[unit.Id] = paid <= 0 ? double.PositiveInfinity : unit.Appraisal / paid;
            var grade = GradeUnit(state, unit, isNoisy, shared.WithOwnValues(ownValues));
            unit.Evaluation = grade;
            return grade;
        }

        /// <summary>
        /// The grade stored at a decision step. Lease ends and condo evaluations store a fresh grade just
        /// before they read it (economy E-12, E-25).
        /// </summary>
        public static string? StoredGrade(TowerState state, Unit unit) => unit.Evaluation;

        private static bool HasOccupants(Unit unit) => unit.Type == "condo" ? unit.Sale != null : unit.Lease != null;

        /// <summary>
        /// The daily 00:00 grade of offices, shops and condos (SE-20). A unit with no tenant or owners
        /// has no grade; one with no trips in its window keeps the grade it had, or gets one from a base
        /// of 0 if it has none.
        /// </summary>
        public static void StoreDailyGrade(TowerState state, Unit unit, bool? noisy = null, AppraisalFactors? factors = null)
        {
            if (!IsEvaluatedUnit(unit) || IsHotelRoom(unit)) return;
            if (!HasOccupants(unit))
            {
                if (unit.Evaluation != null)
                {
                    StepCopy.WritableUnit(state, unit);
                    unit.Evaluation = null;
                }
                return;
            }
            // With no trips in the window the unit keeps its grade, but an occupied unit that has none yet
            // gets one from the tower score, so it never shows "Sin evaluar" while someone lives or works
            // there.
            if (TripsInWindow(state, unit, state.Step).Count == 0 && unit.Evaluation != null) return;
            StoreGrade(state, unit, noisy, factors);
        }

        /// <summary>
        /// Files a finished trip in the unit's ledger. Trips that can no longer reach a window of
        /// offices, shops and condos are dropped; a room's ledger starts over with each stay.
        /// </summary>
        public static void FileUnitTrip(TowerState state, Unit unit, double endStep, double stress)
        {
            if (!IsEvaluatedUnit(unit)) return;
            state.UnitLedger.TryGetValue(unit.Id, out var flat);
            var oldest = endStep - Balance.StressWindowSteps;
            var kept = new List<double>();
            if (flat != null)
            {
                for (var at = 0; at < flat.Count; at += 2)
                {
                    var tripEnd = flat[at];
                    if (IsHotelRoom(unit) || tripEnd >= oldest)
                    {
                        kept.Add(tripEnd);
                        kept.Add(flat[at + 1]);
                    }
                }
            }
            kept.Add(endStep);
            kept.Add(stress);
            state.UnitLedger.Set(unit.Id, kept);
        }

        /// <summary>
        /// Files the trip a person ended at a shop's door in the shop's ledger. Only a trip that ended
        /// at this step counts, so a visit made without a trip files nothing.
        /// </summary>
        public static void FileShopVisit(TowerState state, Unit shop, double personId)
        {
            if (shop.Type != "retail-shop") return;
            if (!state.TripLedger.TryGetValue(JsNumber.ToJsString(personId), out var flat) || flat.Count < 2) return;
            var endStep = flat[flat.Count - 2];
            var stress = flat[flat.Count - 1];
            if (endStep != state.Step) return;
            FileUnitTrip(state, shop, endStep, stress);
        }

        /// <summary>A new office or shop tenant, a condo sale or a new hotel stay starts the ledger over (SE-13).</summary>
        public static void ClearUnitLedger(TowerState state, string unitId)
        {
            state.UnitLedger.Remove(unitId);
        }

        /// <summary>
        /// Grades offices, shops and condos every day at 00:00. It runs after the lease and condo
        /// systems, so the money events of the step come first (SE-20).
        /// </summary>
        public static SimulationSystem CreateDailyGradeSystem()
        {
            return context =>
            {
                if (context.State.Step % Clock.StepsPerDay == 0) StoreDailyGrades(context.State);
            };
        }

        /// <summary>The 00:00 grade of every unit, in unit order.</summary>
        public static void StoreDailyGrades(TowerState state)
        {
            var noisy = Noise.NoisyUnitIds(state);
            var factors = Appraisal.AppraisalFactorsOf(state);
            factors.Noisy = noisy;
            factors.OwnValues = new Dictionary<string, double>();
            factors.Levels = Neighbors.EvaluatedByLevel(state);
            foreach (var unit in Appraisal.UnitsInOrder(state)) StoreDailyGrade(state, unit, noisy.Contains(unit.Id), factors);
            Appraisal.StoreDailyAppraisals(state);
        }
    }
}

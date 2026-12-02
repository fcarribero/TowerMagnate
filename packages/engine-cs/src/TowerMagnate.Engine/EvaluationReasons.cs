using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What a unit's grade is made of right now (stress-evaluation 5.6), for its window.</summary>
    public sealed class EvaluationParts
    {
        /// <summary>Stress score of the unit's occupants, 0 to 10, noise included.</summary>
        public double OccupantScore { get; set; }
        /// <summary>The fair price now, which the score sets.</summary>
        public double FairPrice { get; set; }
        /// <summary>What the occupants pay.</summary>
        public double Price { get; set; }
        public bool Noisy { get; set; }
        /// <summary>The cause of stress that weighs most on the unit's own people lately, or null (never "calm").</summary>
        public string? MainCause { get; set; }
        /// <summary>The worse neighbor that pulls the grade down, or null.</summary>
        public string? PulledBy { get; set; }
        /// <summary>Whether the people who ask for parking have it ("has" or "missing"); null when nobody asks.</summary>
        public string? Parking { get; set; }
        /// <summary>Unit types near it that lift its fair price, such as a gym near a condo.</summary>
        public List<string> Synergies { get; set; } = new List<string>();
    }

    /// <summary>Port of evaluation-reasons.ts.</summary>
    public static class EvaluationReasons
    {
        /// <summary>The cause with the largest running total among the people who belong to the unit.</summary>
        private static string? MainCauseOf(TowerState state, Unit unit)
        {
            // A shop is graded by its customers' trips; the people who belong to it are its staff.
            if (unit.Type == "retail-shop") return null;
            var pool = state.People;
            var number = Units.UnitNumber(unit.Id);
            var totals = new Dictionary<string, double>(System.StringComparer.Ordinal);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.HomeUnit[slot] != number) continue;
                var causes = TripLedger.StressCausesOf(pool, slot);
                foreach (var cause in Shared.People.StressCauses)
                {
                    totals.TryGetValue(cause, out var current);
                    totals[cause] = current + causes[cause];
                }
            }
            string? best = null;
            double most = 0;
            foreach (var cause in Shared.People.StressCauses)
            {
                if (cause == "calm") continue;
                totals.TryGetValue(cause, out var value);
                if (value > most)
                {
                    most = value;
                    best = cause;
                }
            }
            return best;
        }

        /// <summary>The parts of the unit's grade as it would be worked out now (stress-evaluation 5.5).</summary>
        public static EvaluationParts EvaluationParts(TowerState state, Unit unit)
        {
            var noisy = Noise.IsNoisy(state, unit);
            var factors = Appraisal.AppraisalFactorsOf(state);
            return new EvaluationParts
            {
                OccupantScore = UnitValue.OccupantScore(state, unit, noisy, factors.TowerScore),
                FairPrice = Appraisal.ComputeAppraisal(
                    state,
                    unit,
                    factors.WithNoisy(noisy ? new HashSet<string> { unit.Id } : new HashSet<string>())),
                Price = UnitValue.PaidPrice(unit),
                Noisy = noisy,
                MainCause = MainCauseOf(state, unit),
                PulledBy = UnitValue.Of(state, unit, noisy, factors).PulledBy,
                Parking = factors.Parking != null && factors.Parking.TryGetValue(Units.UnitNumber(unit.Id), out var asked) ? asked : null,
                Synergies = Synergies.SynergySources(state, unit),
            };
        }
    }
}

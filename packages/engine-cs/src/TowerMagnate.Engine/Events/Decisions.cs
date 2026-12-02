using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The outcome of answering a decision: accepted with its cost, or an error code.</summary>
    public sealed class AnswerResult
    {
        private AnswerResult(bool ok, double cost, string? error)
        {
            Ok = ok;
            Cost = cost;
            Error = error;
        }

        public bool Ok { get; }
        public double Cost { get; }
        public string? Error { get; }

        public static AnswerResult Accepted(double cost) => new AnswerResult(true, cost, null);

        public static AnswerResult Rejected(string error) => new AnswerResult(false, 0, error);
    }

    /// <summary>
    /// Port of events/decisions.ts. PARTIAL: only `AnswerDecision` with the cost rules and the closing
    /// helpers it needs, which the answerEvent command calls (Task 11); opening disasters, the deadlines
    /// and `endDisaster` come with Task 14.
    /// </summary>
    public static class Decisions
    {
        /// <summary>What a choice costs: a bomb threat's ransom for `pay`, the helicopter for `helicopter`.</summary>
        private static double CostOf(ActiveEvent active, string choice)
        {
            if (active is BombThreat bomb) return choice == "pay" ? bomb.Ransom : 0;
            return choice == "helicopter" ? Balance.HelicopterCost : 0;
        }

        private static void RememberClosed(TowerState state, string id)
        {
            state.ClosedDecisions.Add(id);
            if (state.ClosedDecisions.Count > Balance.ClosedDecisionsKept) state.ClosedDecisions.RemoveAt(0);
        }

        private static bool IsOpen(ActiveEvent active) => active.Decision.Choice == null;

        private static void CloseDecision(TowerState state, ActiveEvent active, string choice)
        {
            active.Decision.Choice = choice;
            RememberClosed(state, active.Id);
        }

        public static AnswerResult AnswerDecision(TowerState state, string eventId, string choice)
        {
            ActiveEvent? found = null;
            foreach (var active in state.ActiveEvents)
            {
                if (active.Id == eventId)
                {
                    found = active;
                    break;
                }
            }
            var open = found != null && IsOpen(found);
            if (!open && !state.ClosedDecisions.Contains(eventId)) return AnswerResult.Rejected(ErrorCodes.UnknownEntity);
            if (!open || state.Step >= found!.Decision.DeadlineStep) return AnswerResult.Rejected(ErrorCodes.EventExpired);
            if (!found.Decision.Options.Contains(choice)) return AnswerResult.Rejected(ErrorCodes.InvalidChoice);
            CloseDecision(state, found, choice);
            var cost = CostOf(found, choice);
            if (cost > 0) Money.ChargeMoney(state, "events", cost);
            return AnswerResult.Accepted(cost);
        }
    }
}

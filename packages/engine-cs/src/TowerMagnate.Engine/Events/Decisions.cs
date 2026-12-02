using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>Port of events/decisions.ts.</summary>
    public static class Decisions
    {
        private sealed class DecisionRule
        {
            public DecisionRule(string[] options, string defaultChoice, Func<ActiveEvent, string, double> cost)
            {
                Options = options;
                DefaultChoice = defaultChoice;
                Cost = cost;
            }

            /// <summary>Dialog order, default last.</summary>
            public string[] Options { get; }
            public string DefaultChoice { get; }
            public Func<ActiveEvent, string, double> Cost { get; }
        }

        /// <summary>DECISION_RULES by decision kind. Only looked up, never enumerated.</summary>
        private static readonly IReadOnlyDictionary<string, DecisionRule> DecisionRules = new Dictionary<string, DecisionRule>(StringComparer.Ordinal)
        {
            ["bomb"] = new DecisionRule(
                new[] { "pay", "refuse" },
                "refuse",
                (active, choice) => active is BombThreat bomb && choice == "pay" ? bomb.Ransom : 0),
            ["fire"] = new DecisionRule(
                new[] { "helicopter", "burn" },
                "burn",
                (_, choice) => choice == "helicopter" ? Balance.HelicopterCost : 0),
        };

        private static DecisionRule RuleOf(string kind) =>
            DecisionRules.TryGetValue(kind, out var rule) ? rule : throw new InvalidOperationException("Unknown decision kind " + kind);

        private static string NewEventId(TowerState state)
        {
            var id = "e" + JsNumber.ToJsString(state.NextId);
            state.NextId += 1;
            return id;
        }

        private static void OpenDecision(TowerState state, string kind, ActiveEvent active)
        {
            var rule = RuleOf(kind);
            active.Id = NewEventId(state);
            active.Decision = new Decision
            {
                OpenStep = state.Step,
                DeadlineStep = state.Step + Balance.DecisionDeadlineSteps,
                Options = rule.Options.ToList(),
                DefaultChoice = rule.DefaultChoice,
                Choice = null,
            };
        }

        public static bool HasActiveDisaster(TowerState state) =>
            state.ActiveEvents.Any(active => active.Kind == "bomb" || active.Kind == "fire");

        private static void EmitOpened(StepContext context, ActiveEvent active)
        {
            context.Events.Add(new DecisionOpenedEvent
            {
                Step = context.State.Step,
                EventId = active.Id,
                Kind = active.Kind,
                DeadlineStep = active.Decision.DeadlineStep,
                Options = active.Decision.Options.ToList(),
            });
        }

        /// <summary>Opens a bomb threat with its ransom decision, or returns null while a disaster is active.</summary>
        public static BombThreat? OpenBombThreat(StepContext context, double ransom, BombCell bomb)
        {
            if (HasActiveDisaster(context.State)) return null;
            var threat = new BombThreat();
            OpenDecision(context.State, "bomb", threat);
            threat.Ransom = ransom;
            threat.Bomb = new BombCell { X = bomb.X, Level = bomb.Level };
            threat.Search = null;
            context.State.ActiveEvents.Add(threat);
            EmitOpened(context, threat);
            return threat;
        }

        /// <summary>Opens a fire with its helicopter decision, or returns null while a disaster is active.</summary>
        public static Shared.Fire? OpenFire(StepContext context, double level)
        {
            if (HasActiveDisaster(context.State)) return null;
            var fire = new Shared.Fire();
            OpenDecision(context.State, "fire", fire);
            fire.StartStep = context.State.Step;
            fire.Level = level;
            fire.Levels = new JsRecord<BurningLevel>();
            fire.Guards = new JsRecord<FireGuard>();
            context.State.ActiveEvents.Add(fire);
            EmitOpened(context, fire);
            return fire;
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
            var found = state.ActiveEvents.FirstOrDefault(active => active.Id == eventId);
            var open = found != null && IsOpen(found);
            if (!open && !state.ClosedDecisions.Contains(eventId)) return AnswerResult.Rejected(ErrorCodes.UnknownEntity);
            if (!open || state.Step >= found!.Decision.DeadlineStep) return AnswerResult.Rejected(ErrorCodes.EventExpired);
            if (!found.Decision.Options.Contains(choice)) return AnswerResult.Rejected(ErrorCodes.InvalidChoice);
            CloseDecision(state, found, choice);
            var cost = RuleOf(found.Kind).Cost(found, choice);
            if (cost > 0) Money.ChargeMoney(state, "events", cost);
            return AnswerResult.Accepted(cost);
        }

        /// <summary>Default choices cost nothing.</summary>
        private static void CloseWithDefault(StepContext context, ActiveEvent active)
        {
            var choice = active.Decision.DefaultChoice;
            CloseDecision(context.State, active, choice);
            context.Events.Add(new DecisionClosedEvent { Step = context.State.Step, EventId = active.Id, Choice = choice });
        }

        /// <summary>Events phase item 1: open decisions that reach their deadline take the default.</summary>
        public static void RunDecisionDeadlines(StepContext context)
        {
            foreach (var active in context.State.ActiveEvents)
            {
                if (IsOpen(active) && context.State.Step >= active.Decision.DeadlineStep)
                {
                    CloseWithDefault(context, active);
                    var target = new NewsTarget { EventId = active.Id, Params = new NoticeParams { Option = active.Decision.DefaultChoice } };
                    context.Events.AddRange(News.EmitNews(context.State, "news.decisionDefault", target));
                }
            }
        }

        /// <summary>
        /// Removes a finished disaster. A decision still open closes with its default, without the
        /// default notice, since the notice that ends the disaster is enough.
        /// </summary>
        public static void EndDisaster(StepContext context, string eventId)
        {
            var found = context.State.ActiveEvents.FirstOrDefault(active => active.Id == eventId);
            if (found == null) return;
            if (IsOpen(found)) CloseWithDefault(context, found);
            context.State.ActiveEvents = context.State.ActiveEvents.Where(active => !ReferenceEquals(active, found)).ToList();
            Guards.SendGuardsHome(context);
        }
    }
}

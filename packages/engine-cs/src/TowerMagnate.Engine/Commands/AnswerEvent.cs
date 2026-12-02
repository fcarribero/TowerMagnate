using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/answer-event.ts.</summary>
    public static class AnswerEvent
    {
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var answer = (AnswerEventCommand)command;
            if (answer.EventId == null || answer.Choice == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            var state = context.State;
            string? kind = null;
            foreach (var active in state.ActiveEvents)
            {
                if (active.Id == answer.EventId)
                {
                    kind = active.Kind;
                    break;
                }
            }
            var result = Decisions.AnswerDecision(state, answer.EventId, answer.Choice);
            if (!result.Ok) return Structure.Reject(result.Error!);
            var events = new List<EngineEvent>
            {
                new DecisionClosedEvent { EventId = answer.EventId, Choice = answer.Choice },
            };
            if (kind == "bomb" && answer.Choice == "pay")
            {
                Bomb.EndPaidBombThreat(state, answer.EventId);
                events.AddRange(News.EmitNews(state, "news.bombPaid", new NewsTarget { EventId = answer.EventId }));
            }
            return CommandOutcome.Accepted(result.Cost, 0, events);
        }
    }
}

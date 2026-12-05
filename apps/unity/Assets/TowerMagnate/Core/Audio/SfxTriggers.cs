using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Maps command results and engine events to the trigger names of assets/sfx/manifest.json.
    /// Port of apps/web/src/audio/sfxTriggers.ts.
    /// </summary>
    public static class SfxTriggers
    {
        public const string ElevatorArrive = "elevator.arrive";
        public const string BuildPlace = "build.place";
        public const string BuildDemolish = "build.demolish";
        public const string MoneyIncome = "money.income";
        public const string NoticeShow = "notice.show";
        public const string EventBomb = "event.bomb";
        public const string EventBombEnd = "event.bomb.end";
        public const string EventFire = "event.fire";
        public const string EventFireEnd = "event.fire.end";
        public const string EventWedding = "event.wedding";
        public const string UiClick = "ui.click";

        /// <summary>The trigger of an accepted command, or null for a rejected one and for commands with no sound.</summary>
        public static string? ForCommand(Command command, CommandResult result)
        {
            if (!result.Ok) return null;
            switch (command.Type)
            {
                case "buildFloor":
                case "buildLobby":
                case "buildUnit":
                case "buildTransport":
                case "buildShaft":
                case "addCar":
                case "resizeShaft":
                    return BuildPlace;
                case "demolish":
                case "removeCar":
                    return BuildDemolish;
                default:
                    return null;
            }
        }

        /// <summary>Appends the triggers of one event. Closing a decision stops both alarms; see the overload.</summary>
        public static void ForEvent(EngineEvent e, List<string> into) => ForEvent(e, into, null);

        /// <summary>
        /// As above. DecisionClosedEvent carries no kind, so pass the dictionary the caller keeps for the
        /// tower (event id to "bomb" or "fire", filled here from DecisionOpenedEvent) and a closing
        /// decision stops only its own alarm; an id it never saw stops nothing. Without it both alarms stop.
        /// </summary>
        public static void ForEvent(EngineEvent e, List<string> into, Dictionary<string, string>? openDecisions)
        {
            switch (e)
            {
                case DecisionOpenedEvent opened:
                    if (openDecisions != null) openDecisions[opened.EventId] = opened.Kind;
                    var start = opened.Kind == "bomb" ? EventBomb : opened.Kind == "fire" ? EventFire : null;
                    if (start != null) into.Add(start);
                    return;
                case DecisionClosedEvent closed:
                    string? kind = null;
                    if (openDecisions != null)
                    {
                        // A decision this tower never opened (one of a tower that is gone) stops nothing, as sfxTriggers.ts:271-277.
                        if (!openDecisions.TryGetValue(closed.EventId, out var known)) return;
                        kind = known;
                        openDecisions.Remove(closed.EventId);
                    }
                    if (kind == null || kind == "bomb") into.Add(EventBombEnd);
                    if (kind == null || kind == "fire") into.Add(EventFireEnd);
                    return;
                case NewsEvent news:
                    switch (news.Key)
                    {
                        case "news.bombThreat":
                            into.Add(EventBomb);
                            return;
                        case "news.fire":
                            into.Add(EventFire);
                            return;
                        case "news.bombPaid":
                        case "news.bombFound":
                        case "news.bombExploded":
                            into.Add(EventBombEnd);
                            break;
                        case "news.fireOut":
                        case "news.fireHelicopter":
                            into.Add(EventFireEnd);
                            break;
                    }
                    into.Add(NoticeShow);
                    return;
                case WeddingCompletedEvent _:
                    into.Add(EventWedding);
                    return;
                case UnitMoneyEvent money:
                    if (money.Amount > 0 && money.UnitId.Length > 0) into.Add(MoneyIncome);
                    return;
            }
        }
    }
}

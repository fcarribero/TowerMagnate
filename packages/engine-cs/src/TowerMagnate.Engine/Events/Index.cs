using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/index.ts: the events phase of a step.</summary>
    public static class Events
    {
        /// <summary>Event work of one step, in the order of events spec section 10, with the given 09:00 bomb roll.</summary>
        public static SimulationSystem CreateEventsPhase(BombRoll rollBomb)
        {
            return context =>
            {
                Decisions.RunDecisionDeadlines(context);
                Vip.RollVipVisit(context);
                Vip.RunVipVisit(context);
                Bomb.RunBombSchedule(context, rollBomb);
                Fire.RunFireRoll(context);
                if (context.State.ActiveEvents.Count > 0) RunActiveEvents(context);
                Santa.RunSanta(context);
            };
        }

        public static readonly SimulationSystem EventsPhase = CreateEventsPhase(Bomb.RollBombThreat);

        private static void RunActiveEvents(StepContext context)
        {
            foreach (var active in context.State.ActiveEvents.ToList())
            {
                if (active is Shared.Fire fire) Fire.RunFire(context, fire);
                else BombSearch.RunBombSearch(context, (BombThreat)active);
            }
        }
    }
}

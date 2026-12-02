using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of events/bomb.ts. PARTIAL: only `EndPaidBombThreat`, which the answerEvent command calls
    /// (Task 11); the rest comes with Task 14.
    /// </summary>
    public static class Bomb
    {
        /// <summary>Ends a threat whose ransom was just paid. Guards have not left their offices yet.</summary>
        public static void EndPaidBombThreat(TowerState state, string eventId)
        {
            state.ActiveEvents = state.ActiveEvents.FindAll(active => active.Id != eventId);
        }
    }
}

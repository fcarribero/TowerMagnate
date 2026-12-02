using System;
using System.Collections.Generic;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of commands/index.ts: the tower's handlers by command type. The handlers come with Task 11,
    /// which adds them here under the TS keys (answerEvent, buildFloor, ..., acceptStars).
    /// </summary>
    public static class Commands
    {
        public static readonly IReadOnlyDictionary<string, CommandHandler> TowerCommandHandlers =
            new Dictionary<string, CommandHandler>(StringComparer.Ordinal);
    }
}

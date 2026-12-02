using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of commands/build-lobby.ts. Only `LobbyRows` so far, which lobbies and the trip ledger
    /// need; the handler comes with Task 11.
    /// </summary>
    public static class BuildLobby
    {
        /// <summary>The lobby level and the levels above it that a lobby of this height covers.</summary>
        public static List<double> LobbyRows(double level, double height)
        {
            var rows = new List<double> { level };
            double? row = level;
            while (rows.Count < height)
            {
                row = Levels.LevelAbove(row.Value);
                if (row == null) break;
                rows.Add(row.Value);
            }
            return rows;
        }
    }
}

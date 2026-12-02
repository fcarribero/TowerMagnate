using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/treasure.ts.</summary>
    public static class Treasure
    {
        private const double TreasureChance = 1.0 / 40;

        private static double TreasureAmount(double level)
        {
            if (level >= -3) return 50000;
            if (level >= -6) return 100000;
            return 200000;
        }

        private static bool HasNewCell(GridState before, GridState after, double level)
        {
            for (var x = Levels.FirstColumn; x <= Levels.LastColumn; x++)
            {
                if (Structure.HasStructure(after, level, x) && !Structure.HasStructure(before, level, x)) return true;
            }
            return false;
        }

        /// <summary>Basement levels that got a new cell, deepest first.</summary>
        private static List<double> DugLevels(GridState before, GridState after)
        {
            var levels = new List<double>();
            for (var level = Levels.LowestBuildableLevel; level < 0; level++)
            {
                if (HasNewCell(before, after, level)) levels.Add(level);
            }
            return levels;
        }

        /// <summary>
        /// Rolls once for the deepest dug level that has not given treasure yet. Call it after the
        /// command was charged, with the grid as it was before the command.
        /// </summary>
        public static List<EngineEvent> RollBasementTreasure(TowerState state, GridState gridBefore)
        {
            double? level = null;
            foreach (var candidate in DugLevels(gridBefore, state.Grid))
            {
                if (!state.TreasureLevels.Contains(candidate))
                {
                    level = candidate;
                    break;
                }
            }
            if (level == null || !Rng.Chance(state.Rng, TreasureChance)) return new List<EngineEvent>();
            var amount = Money.CreditMoney(state, "events", TreasureAmount(level.Value));
            state.TreasureLevels.Add(level.Value);
            var events = new List<EngineEvent> { new TreasureFoundEvent { Level = level.Value, Amount = amount } };
            events.AddRange(News.EmitNews(state, "news.treasure", new NewsTarget { Params = new NoticeParams { Level = level.Value, Amount = amount } }));
            return events;
        }
    }
}

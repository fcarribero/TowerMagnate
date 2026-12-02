using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of synergies.ts.</summary>
    public static class Synergies
    {
        /// <summary>Horizontal gap in cells between two units on any levels; 0 when their columns overlap.</summary>
        private static double ColumnGap(Unit a, Unit b)
        {
            var aEnd = a.X + Balance.UnitCatalog[a.Type].Width - 1;
            var bEnd = b.X + Balance.UnitCatalog[b.Type].Width - 1;
            if (aEnd < b.X) return b.X - aEnd - 1;
            if (bEnd < a.X) return a.X - bEnd - 1;
            return 0;
        }

        /// <summary>
        /// The unit types near `unit` that lift it (a gym near condos, for example), each named once, in
        /// the order of SYNERGIES.
        /// </summary>
        public static List<string> SynergySources(TowerState state, Unit unit)
        {
            var rules = new List<SynergyRule>();
            foreach (var rule in Balance.Synergies)
            {
                if (rule.Targets.Contains(unit.Type)) rules.Add(rule);
            }
            var found = new List<string>();
            if (rules.Count == 0) return found;
            foreach (var rule in rules)
            {
                var near = false;
                foreach (var other in state.Units.Values)
                {
                    if (other.Type == rule.Source &&
                        Math.Abs(other.Level - unit.Level) <= rule.Levels &&
                        ColumnGap(other, unit) <= rule.Cells)
                    {
                        near = true;
                        break;
                    }
                }
                if (near && !found.Contains(rule.Source)) found.Add(rule.Source);
            }
            return found;
        }

        /// <summary>A unit still to be built, given only by type, has no synergy sources.</summary>
        public static List<string> SynergySources(TowerState state, string unitType) => new List<string>();

        /// <summary>The units whose fair price `source` lifts now: every unit of a target type in its reach.</summary>
        public static List<Unit> SynergyTargets(TowerState state, Unit source)
        {
            SynergyRule? rule = null;
            foreach (var entry in Balance.Synergies)
            {
                if (entry.Source == source.Type)
                {
                    rule = entry;
                    break;
                }
            }
            var targets = new List<Unit>();
            if (rule == null) return targets;
            foreach (var other in state.Units.Values)
            {
                if (rule.Targets.Contains(other.Type) &&
                    Math.Abs(other.Level - source.Level) <= rule.Levels &&
                    ColumnGap(source, other) <= rule.Cells)
                {
                    targets.Add(other);
                }
            }
            return targets;
        }

        /// <summary>The fair price percent the nearby units add to `unit`.</summary>
        public static double SynergyPercent(TowerState state, Unit unit)
        {
            var sources = SynergySources(state, unit);
            double sum = 0;
            foreach (var rule in Balance.Synergies)
            {
                if (sources.Contains(rule.Source) && rule.Targets.Contains(unit.Type)) sum += rule.FairPricePercent;
            }
            return sum;
        }

        /// <summary>A unit still to be built, given only by type, gets no percent.</summary>
        public static double SynergyPercent(TowerState state, string unitType) => 0;
    }
}

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The unit spans of the tower at one step, for telling a cell inside a unit from a corridor.</summary>
    public interface IAmbient
    {
        /// <summary>True when the cell is inside a unit: walking there adds no stress.</summary>
        bool InsideUnit(double level, double column);
    }

    /// <summary>Port of ambient-stress.ts.</summary>
    public static class AmbientStress
    {
        private sealed class Ambient : IAmbient
        {
            private readonly Dictionary<double, List<double>> _inside;

            public Ambient(Dictionary<double, List<double>> inside)
            {
                _inside = inside;
            }

            public bool InsideUnit(double level, double column)
            {
                if (!_inside.TryGetValue(level, out var spans)) return false;
                for (var at = 0; at < spans.Count; at += 2)
                {
                    if (column >= spans[at] && column <= spans[at + 1]) return true;
                }
                return false;
            }
        }

        private static double FloorsOf(Unit unit)
        {
            var height = Balance.UnitCatalog[unit.Type].Height;
            return height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
        }

        public static IAmbient BuildAmbient(TowerState state)
        {
            var inside = new Dictionary<double, List<double>>();
            foreach (var unit in state.Units.Values)
            {
                var last = unit.X + Balance.UnitCatalog[unit.Type].Width - 1;
                for (var level = unit.Level; level < unit.Level + FloorsOf(unit); level++)
                {
                    if (inside.TryGetValue(level, out var spans))
                    {
                        spans.Add(unit.X);
                        spans.Add(last);
                    }
                    else
                    {
                        inside[level] = new List<double> { unit.X, last };
                    }
                }
            }
            return new Ambient(inside);
        }

        private sealed class Memo
        {
            public Memo(double count, double nextId, IAmbient ambient)
            {
                Count = count;
                NextId = nextId;
                Ambient = ambient;
            }

            public double Count { get; }
            public double NextId { get; }
            public IAmbient Ambient { get; }
        }

        private static readonly ConditionalWeakTable<JsRecord<Unit>, Memo> Cache = new ConditionalWeakTable<JsRecord<Unit>, Memo>();

        /// <summary>The spans of this tower, rebuilt when units are added or removed. Units never move once built.</summary>
        public static IAmbient AmbientOf(TowerState state)
        {
            double count = state.Units.Count;
            if (Cache.TryGetValue(state.Units, out var kept) && kept.Count == count && kept.NextId == state.NextId)
            {
                return kept.Ambient;
            }
            var ambient = BuildAmbient(state);
            Cache.Remove(state.Units);
            Cache.Add(state.Units, new Memo(count, state.NextId, ambient));
            return ambient;
        }
    }
}

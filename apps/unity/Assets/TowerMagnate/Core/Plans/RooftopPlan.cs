using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>A planned rooftop prop: its kind, the first tile column it covers and its width.</summary>
    public readonly struct RooftopProp
    {
        public readonly string Kind;
        public readonly int Column;
        public readonly int WidthTiles;

        public RooftopProp(string kind, int column, int widthTiles)
        {
            Kind = kind;
            Column = column;
            WidthTiles = widthTiles;
        }
    }

    /// <summary>Port of rooftopPlan.ts.</summary>
    public static class RooftopPlan
    {
        public static readonly PropKind[] Kinds =
        {
            new PropKind("vent", 1, 4),
            new PropKind("antenna", 1, 2),
            new PropKind("stack", 1, 2),
            new PropKind("air-conditioner", 2, 4),
            new PropKind("dish", 2, 2),
            new PropKind("water-tank", 2, 2),
            new PropKind("air-conditioner-bank", 3, 2),
            new PropKind("penthouse", 3, 1),
        };

        /// <summary>Tiles left empty at both ends of a roof, next to the exterior wall.</summary>
        const int EndMarginTiles = 1;
        /// <summary>Tiles left empty after each prop.</summary>
        const int GapTiles = 1;
        /// <summary>Chance that a free tile is left bare instead of starting a prop.</summary>
        const double BareChance = 0.45;

        /// <summary>A number in [0, 1) that depends only on its inputs. Uses 32-bit wrapping arithmetic like Math.imul.</summary>
        public static double Noise(int level, int column, int salt)
        {
            unchecked
            {
                var hash = ((level + 1000) * 374761393) ^ (column * 668265263);
                hash ^= (salt + 1) * 1442695041;
                hash = (hash ^ (int)((uint)hash >> 13)) * 1274126177;
                hash ^= (int)((uint)hash >> 16);
                return (uint)hash / 4294967296.0;
            }
        }

        /// <summary>
        /// Props for one free roof span, from to to in tile columns, both included. Choices depend on
        /// the level and the column and scan from the left.
        /// </summary>
        public static List<RooftopProp> Props(int level, int from, int to)
        {
            var props = new List<RooftopProp>();
            var last = to - EndMarginTiles;
            var column = from + EndMarginTiles;
            var fitting = new List<PropKind>();
            while (column <= last)
            {
                var room = last - column + 1;
                fitting.Clear();
                foreach (var kind in Kinds)
                {
                    if (kind.WidthTiles <= room) fitting.Add(kind);
                }
                if (fitting.Count == 0 || Noise(level, column, 0) < BareChance)
                {
                    column += 1;
                    continue;
                }
                var choice = Pick(fitting, Noise(level, column, 1));
                props.Add(new RooftopProp(choice.Kind, column, choice.WidthTiles));
                column += choice.WidthTiles + GapTiles;
            }
            return props;
        }

        internal static PropKind Pick(List<PropKind> kinds, double roll)
        {
            double total = 0;
            foreach (var kind in kinds) total += kind.Weight;
            var left = roll * total;
            foreach (var kind in kinds)
            {
                left -= kind.Weight;
                if (left < 0) return kind;
            }
            return kinds[kinds.Count - 1];
        }
    }
}

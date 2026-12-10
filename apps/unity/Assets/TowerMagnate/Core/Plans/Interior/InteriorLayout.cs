using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// mulberry32 (seededRandom of render/interior/layout.ts): a small seeded generator that gives
    /// the same numbers as the TypeScript one, with its 32-bit wrapping arithmetic.
    /// </summary>
    public sealed class SeededRandom
    {
        uint state;

        public SeededRandom(uint seed) => state = seed;

        /// <summary>A number in [0, 1).</summary>
        public double Next()
        {
            unchecked
            {
                state += 0x6d2b79f5u;
                var t = state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }

    /// <summary>
    /// Port of generateInteriorLayout and interiorTemplate (render/interior/layout.ts): builds the
    /// furniture of one room from a seed. The same seed, spec and template always give the same
    /// layout, with the TypeScript's draws in the same order.
    /// </summary>
    public static class InteriorLayouts
    {
        /// <summary>Pixels kept free between two props of the same layer.</summary>
        const int Gap = 2;
        /// <summary>Pixels of window frame around the glass of a spec's window.</summary>
        const int WindowFrame = 2;
        /// <summary>Extra tries with another kind when a rolled prop does not fit.</summary>
        const int Retries = 4;

        public static InteriorTemplate Template(InteriorSpec spec, string id)
        {
            foreach (var template in spec.Templates)
            {
                if (template.Id == id) return template;
            }
            throw new ArgumentException("Unknown " + spec.UnitType + " template: " + id);
        }

        /// <summary>The furniture of a room with this seed, rolled in the template's order; the default template when none is given.</summary>
        public static InteriorLayout Generate(InteriorSpec spec, uint seed, InteriorTemplate? template = null)
        {
            template ??= spec.Templates[0];
            var random = new SeededRandom(seed);
            var room = new Room(spec);
            foreach (var placed in template.Fixed)
            {
                room.Add(spec.KindOf(placed.Kind), placed.X, placed.Flip, true);
            }
            var pool = new List<InteriorKind>();
            foreach (var roll in template.Rolls)
            {
                // Keep catalog order, so the picks do not depend on how a roll lists its kinds.
                pool.Clear();
                foreach (var entry in spec.Catalog)
                {
                    if (Array.IndexOf(roll.Kinds, entry.Kind) >= 0) pool.Add(entry);
                }
                var already = 0;
                foreach (var prop in room.Props)
                {
                    if (Array.IndexOf(roll.Kinds, prop.Kind) >= 0) already++;
                }
                var count = Math.Max(0, roll.Min + (int)Math.Floor(random.Next() * (roll.Max - roll.Min + 1)) - already);
                if (roll.Matching.HasValue)
                {
                    var matching = random.Next() < roll.Matching.Value ? PickWeighted(random, pool) : null;
                    Fill(room, random, matching != null ? new List<InteriorKind> { matching } : pool, count, roll.Zone);
                }
                else
                {
                    Fill(room, random, pool, count, roll.Zone);
                }
            }
            // A stable sort, as Array.prototype.sort: wall, back floor, then the middle of the room, each by x.
            var props = room.Props.ToArray();
            for (var i = 1; i < props.Length; i++)
            {
                var current = props[i];
                var j = i - 1;
                while (j >= 0 && Compare(props[j], current) > 0)
                {
                    props[j + 1] = props[j];
                    j--;
                }
                props[j + 1] = current;
            }
            return new InteriorLayout(seed, template.Id, props);
        }

        static int Order(InteriorProp prop) => prop.Layer == 1 ? 2 : prop.Mount == InteriorMount.Floor ? 1 : 0;

        static int Compare(InteriorProp a, InteriorProp b)
        {
            var order = Order(a) - Order(b);
            return order != 0 ? order : a.X - b.X;
        }

        /// <summary>
        /// A weighted pick. Like the TypeScript it draws a number even from an empty list, which
        /// then gives null.
        /// </summary>
        static InteriorKind? PickWeighted(SeededRandom random, List<InteriorKind> kinds)
        {
            double total = 0;
            foreach (var entry in kinds) total += entry.Weight;
            var left = random.Next() * total;
            foreach (var entry in kinds)
            {
                left -= entry.Weight;
                if (left < 0) return entry;
            }
            return kinds.Count == 0 ? null : kinds[kinds.Count - 1];
        }

        /// <summary>Places up to count props from pool: each a weighted pick among the kinds with copies left, at a random spot where it fits.</summary>
        static void Fill(Room room, SeededRandom random, List<InteriorKind> pool, int count, string? zone)
        {
            var open = new List<InteriorKind>();
            var spots = new List<int>();
            for (var placed = 0; placed < count; placed++)
            {
                var done = false;
                for (var attempt = 0; attempt <= Retries && !done; attempt++)
                {
                    open.Clear();
                    foreach (var entry in pool)
                    {
                        if (room.Count(entry.Kind) < entry.Max) open.Add(entry);
                    }
                    var pick = PickWeighted(random, open);
                    if (pick == null) return;
                    room.Spots(pick, zone, spots);
                    if (spots.Count == 0) continue;
                    var x = spots[(int)Math.Floor(random.Next() * spots.Count)];
                    var flip = pick.Flip && random.Next() < 0.5;
                    room.Add(pick, x, flip, false);
                    done = true;
                }
            }
        }

        readonly struct Box
        {
            public readonly int Left, Top, Right, Bottom;

            public Box(int x, int y, int width, int height)
            {
                Left = x;
                Top = y;
                Right = x + width - 1;
                Bottom = y + height - 1;
            }

            public Box(int left, int top, int right, int bottom, bool _)
            {
                Left = left;
                Top = top;
                Right = right;
                Bottom = bottom;
            }

            public bool Overlaps(Box other, int gap) =>
                Left <= other.Right + gap && other.Left <= Right + gap && Top <= other.Bottom + gap && other.Top <= Bottom + gap;
        }

        sealed class Room
        {
            public readonly List<InteriorProp> Props = new List<InteriorProp>();
            readonly InteriorSpec spec;
            readonly Box[] windows;

            public Room(InteriorSpec spec)
            {
                this.spec = spec;
                // Window frames block layer 0, so nothing stands or hangs in front of the glass.
                windows = new Box[spec.Windows.Length];
                for (var i = 0; i < windows.Length; i++)
                {
                    var window = spec.Windows[i];
                    windows[i] = new Box(window.Left - WindowFrame, window.Top - WindowFrame, window.Left + window.Width - 1 + WindowFrame, window.Top + window.Height - 1 + WindowFrame, true);
                }
            }

            int TopOf(InteriorKind entry)
            {
                var room = spec.Room;
                if (entry.Mount == InteriorMount.Wall) return Math.Max(room.WallTop, room.EyeLine - entry.Height / 2);
                var floor = entry.Layer == 0 ? room.BackFloorRow : room.FrontFloorRow;
                return floor - entry.Height + 1;
            }

            /// <summary>Every left edge where entry fits next to what is already placed, zone by zone, left to right.</summary>
            public void Spots(InteriorKind entry, string? zone, List<int> spots)
            {
                spots.Clear();
                var y = TopOf(entry);
                foreach (var area in spec.Zones)
                {
                    if (zone != null && area.Id != zone) continue;
                    if (entry.Zones != null && Array.IndexOf(entry.Zones, area.Id) < 0) continue;
                    for (var x = area.Left; x + entry.Width - 1 <= area.Right; x++)
                    {
                        if (Fits(entry, x, y)) spots.Add(x);
                    }
                }
            }

            bool Fits(InteriorKind entry, int x, int y)
            {
                var box = new Box(x, y, entry.Width, entry.Height);
                if (entry.Layer == 0)
                {
                    foreach (var window in windows)
                    {
                        if (box.Overlaps(window, 0)) return false;
                    }
                }
                foreach (var other in Props)
                {
                    if (other.Layer == entry.Layer && box.Overlaps(new Box(other.X, other.Y, other.Width, other.Height), Gap)) return false;
                }
                return true;
            }

            public void Add(InteriorKind entry, int x, bool flip, bool @fixed) =>
                Props.Add(new InteriorProp(entry.Kind, entry.Layer, entry.Mount, x, TopOf(entry), entry.Width, entry.Height, flip, @fixed));

            public int Count(string kind)
            {
                var count = 0;
                foreach (var prop in Props)
                {
                    if (prop.Kind == kind) count++;
                }
                return count;
            }
        }
    }
}

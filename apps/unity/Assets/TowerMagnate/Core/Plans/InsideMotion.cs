using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>Where a person inside a unit is and what they do (InsideLook in insideMotion.ts).</summary>
    public readonly struct InsideLook
    {
        /// <summary>Column of the person's left edge.</summary>
        public readonly double X;
        public readonly bool FacingLeft;
        /// <summary>True while the person walks; false while they stand and do something.</summary>
        public readonly bool Walking;

        public InsideLook(double x, bool facingLeft, bool walking)
        {
            X = x;
            FacingLeft = facingLeft;
            Walking = walking;
        }
    }

    /// <summary>
    /// C# reference port of apps/web/src/render/insideMotion.ts. The people shader runs the same
    /// routine (Shaders/InsideMotion.hlsl); this port is what its probe test and the fixture test
    /// compare against. Each person loops over a few waypoints in the unit, walking to one and
    /// staying a while before the next. The routine depends only on the person id and the clock.
    /// </summary>
    public static class InsideMotion
    {
        /// <summary>Columns a person walks per second inside a unit.</summary>
        const double WalkSpeed = 1.6;
        /// <summary>Waypoints in one loop of a person's routine.</summary>
        const int Waypoints = 4;
        const double MinPauseMs = 1500;
        const double PauseRangeMs = 3500;

        /// <summary>The look of person p&lt;personId&gt; in the unit of unitWidth columns from unitFrom, at timeMs.</summary>
        public static InsideLook Look(uint personId, int unitFrom, int unitWidth, double timeMs, double personWidthColumns)
        {
            var room = Math.Max(unitWidth - personWidthColumns, 0);
            double Point(int index) => unitFrom + JsRound(Hash(personId, (uint)index) * room * 4) / 4;
            double Pause(int index) => MinPauseMs + Hash(personId, (uint)(100 + index)) * PauseRangeMs;
            double WalkMs(int index)
            {
                var next = (index + 1) % Waypoints;
                return Math.Abs(Point(next) - Point(index)) / WalkSpeed * 1000;
            }

            var cycle = 0.0;
            for (var index = 0; index < Waypoints; index++) cycle += Pause(index) + WalkMs(index);
            var left = ((timeMs + Hash(personId, 200) * cycle) % cycle + cycle) % cycle;
            for (var index = 0; index < Waypoints; index++)
            {
                var here = Point(index);
                var next = Point((index + 1) % Waypoints);
                var stay = Pause(index);
                if (left < stay) return new InsideLook(here, Hash(personId, (uint)(300 + index)) < 0.5, false);
                left -= stay;
                var walk = WalkMs(index);
                if (left < walk)
                {
                    var progress = walk == 0 ? 1 : left / walk;
                    return new InsideLook(here + (next - here) * progress, next < here, walk > 0);
                }
                left -= walk;
            }
            return new InsideLook(Point(0), false, false);
        }

        /// <summary>
        /// The hash of insideMotion.ts over the characters of "p" + personId, salted, as a number
        /// from 0 to 1. The digits are made here, so no string is built.
        /// </summary>
        static double Hash(uint personId, uint salt)
        {
            var value = 2166136261u ^ salt;
            value = unchecked((value ^ 'p') * 16777619u);
            var divisor = 1u;
            while (personId / divisor >= 10) divisor *= 10;
            for (; divisor > 0; divisor /= 10)
            {
                var digit = personId / divisor % 10;
                value = unchecked((value ^ ('0' + digit)) * 16777619u);
            }
            value ^= value >> 15;
            value = unchecked(value * 2246822519u);
            value ^= value >> 13;
            return value / 4294967296.0;
        }

        /// <summary>Math.round of JavaScript: halves round up.</summary>
        static double JsRound(double value) => Math.Floor(value + 0.5);
    }
}

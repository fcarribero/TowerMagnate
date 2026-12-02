using System;

namespace TowerMagnate.Engine
{
    /// <summary>JavaScript Math and integer conversion semantics.</summary>
    public static class JsMath
    {
        /// <summary>Math.round: halves go toward positive infinity, -0 is kept for -0.5 &lt;= x &lt; 0.</summary>
        public static double Round(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x) || x == 0) return x;
            var floor = Math.Floor(x);
            var result = x - floor >= 0.5 ? floor + 1 : floor;
            if (result == 0 && x < 0) return -0.0;
            return result;
        }

        public static double Sign(double x)
        {
            if (double.IsNaN(x) || x == 0) return x;
            return x > 0 ? 1 : -1;
        }

        public static double Max(params double[] values)
        {
            var result = double.NegativeInfinity;
            foreach (var v in values)
            {
                if (double.IsNaN(v)) return double.NaN;
                if (v > result || (v == 0 && result == 0 && !double.IsNegative(v))) result = v;
            }
            return result;
        }

        public static double Min(params double[] values)
        {
            var result = double.PositiveInfinity;
            foreach (var v in values)
            {
                if (double.IsNaN(v)) return double.NaN;
                if (v < result || (v == 0 && result == 0 && double.IsNegative(v))) result = v;
            }
            return result;
        }

        public static int Imul(int a, int b) => unchecked(a * b);

        public static uint ToUint32(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return 0;
            var truncated = Math.Truncate(x);
            var modulo = truncated % 4294967296.0;
            if (modulo < 0) modulo += 4294967296.0;
            return (uint)modulo;
        }

        public static int ToInt32(double x) => unchecked((int)ToUint32(x));
    }
}

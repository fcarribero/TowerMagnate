using System;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Deterministic cos, log and exp. Line-for-line port of packages/shared/src/det-math.ts:
    /// same constants, same operation order, only + - * /, Math.Floor and comparisons.
    /// </summary>
    public static class DetMath
    {
        public const double PI = Math.PI;
        private const double TwoPi = 6.283185307179586;
        private const double HalfPi = 1.5707963267948966;
        private const double Ln2 = 0.6931471805599453;
        private const double Sqrt2 = 1.4142135623730951;
        private const int CosTerms = 12;
        private const int LogTerms = 14;
        private const int ExpTerms = 18;

        public static double Cos(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return double.NaN;
            double r = x < 0 ? -x : x;
            r = r - Math.Floor(r / TwoPi) * TwoPi;
            if (r > PI) r = TwoPi - r;
            double sign = 1;
            if (r > HalfPi)
            {
                r = PI - r;
                sign = -1;
            }
            double r2 = r * r;
            double acc = 1;
            for (int n = CosTerms; n >= 1; n--)
            {
                acc = 1 - (acc * r2) / ((double)(2 * n - 1) * (double)(2 * n));
            }
            return sign * acc;
        }

        public static double Log(double x)
        {
            if (double.IsNaN(x) || x < 0) return double.NaN;
            if (x == 0) return double.NegativeInfinity;
            if (double.IsPositiveInfinity(x)) return double.PositiveInfinity;
            double m = x;
            double e = 0;
            while (m >= 2)
            {
                m = m / 2;
                e = e + 1;
            }
            while (m < 1)
            {
                m = m * 2;
                e = e - 1;
            }
            if (m > Sqrt2)
            {
                m = m / 2;
                e = e + 1;
            }
            double s = (m - 1) / (m + 1);
            double s2 = s * s;
            double sum = 0;
            for (int n = LogTerms; n >= 0; n--)
            {
                sum = sum * s2 + 1 / (double)(2 * n + 1);
            }
            return 2 * s * sum + e * Ln2;
        }

        public static double Exp(double x)
        {
            if (double.IsNaN(x)) return double.NaN;
            if (x > 709) return double.PositiveInfinity;
            if (x < -745) return 0;
            double k = Math.Floor(x / Ln2 + 0.5);
            double r = x - k * Ln2;
            double acc = 1;
            for (int n = ExpTerms; n >= 1; n--)
            {
                acc = 1 + (acc * r) / n;
            }
            double p = 1;
            if (k >= 0)
            {
                for (double i = 0; i < k; i++) p = p * 2;
            }
            else
            {
                for (double i = 0; i < -k; i++) p = p * 0.5;
            }
            return acc * p;
        }
    }
}

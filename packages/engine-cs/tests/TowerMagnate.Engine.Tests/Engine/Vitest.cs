using System;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Matchers of vitest that xUnit does not have.</summary>
    internal static class Vitest
    {
        /// <summary>`toBeCloseTo(expected, digits)`: the difference is under 10^-digits / 2.</summary>
        public static void ToBeCloseTo(double expected, double actual, int digits = 2)
        {
            double tolerance = 0.5;
            for (var count = 0; count < digits; count++) tolerance /= 10;
            for (var count = 0; count > digits; count--) tolerance *= 10;
            Assert.True(Math.Abs(expected - actual) < tolerance, "expected " + actual + " to be close to " + expected + " (" + digits + " digits)");
        }
    }
}

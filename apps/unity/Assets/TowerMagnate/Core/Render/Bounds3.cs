using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>An axis-aligned box in world units. Core cannot use UnityEngine.Bounds.</summary>
    public readonly struct Bounds3
    {
        /// <summary>Holds nothing: Min is above Max, so any Encapsulate replaces it.</summary>
        public static readonly Bounds3 Empty = new Bounds3(
            new Vec3(float.MaxValue, float.MaxValue, float.MaxValue),
            new Vec3(float.MinValue, float.MinValue, float.MinValue));

        public readonly Vec3 Min, Max;

        public Bounds3(Vec3 min, Vec3 max)
        {
            Min = min;
            Max = max;
        }

        public bool IsEmpty => Min.X > Max.X;

        public Bounds3 Encapsulate(Vec3 min, Vec3 max) => new Bounds3(
            new Vec3(Math.Min(Min.X, min.X), Math.Min(Min.Y, min.Y), Math.Min(Min.Z, min.Z)),
            new Vec3(Math.Max(Max.X, max.X), Math.Max(Max.Y, max.Y), Math.Max(Max.Z, max.Z)));

        public override string ToString() => IsEmpty ? "Bounds3.Empty" : "[" + Min + " - " + Max + "]";
    }
}

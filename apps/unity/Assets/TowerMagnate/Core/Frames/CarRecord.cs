using System.Runtime.InteropServices;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One drawn elevator car as Car.shader reads it (32 bytes). The shader lerps the car floor from
    /// fromY to toY by _LerpT, as the people shader lerps the riders, who stand on that floor.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CarRecord
    {
        /// <summary>The shaft's left column.</summary>
        public float x;
        /// <summary>The car floor, world units: the floor y of the car's level.</summary>
        public float fromY;
        public float toY;
        /// <summary>0 standard, 1 service, 2 express.</summary>
        public uint shaftType;
        /// <summary>Bit 0 the doors are open at the "to" position, bit 1 at the "from" position.</summary>
        public uint doorBits;
        /// <summary>Riders in the car.</summary>
        public uint load;
        /// <summary>The shaft number times 16 plus the car index (CarView.Key). Records are in increasing key.</summary>
        public uint carKey;
        public uint pad;

        public const uint OpenAtTo = 1u << 0;
        public const uint OpenAtFrom = 1u << 1;

        /// <summary>
        /// The share of the frame a car that leaves a stop with its doors open waits at its "from"
        /// position while the doors close (Car.shader and People.shader hold it as BoxT does).
        /// </summary>
        public const float DepartHold = 0.4f;

        /// <summary>Whether the car leaves a stop this frame with its doors open there.</summary>
        public static bool Departs(in CarRecord car) => car.fromY != car.toY && (car.doorBits & OpenAtFrom) != 0;

        /// <summary>
        /// How far along from fromY to toY the car floor is at lerp factor t: a departing car waits
        /// for DepartHold of the frame, then moves over the rest.
        /// </summary>
        public static float BoxT(in CarRecord car, float t)
        {
            if (!Departs(car)) return t;
            var moved = (t - DepartHold) / (1f - DepartHold);
            return moved < 0f ? 0f : moved > 1f ? 1f : moved;
        }
    }
}

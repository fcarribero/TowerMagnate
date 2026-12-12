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

        /// <summary>Whether the car comes to a stop this frame and opens its doors there.</summary>
        public static bool Arrives(in CarRecord car) => car.fromY != car.toY && (car.doorBits & OpenAtTo) != 0;

        /// <summary>How far along from fromY to toY the car floor is at lerp factor t (BoxT with the car's own flags).</summary>
        public static float BoxT(in CarRecord car, float t) => BoxT(Departs(car), Arrives(car), t);

        /// <summary>
        /// How far along its frame's move a car is at lerp factor t, as CarBoxT in TowerCommon.hlsl. A
        /// departing car waits for DepartHold of the frame while its doors close, then speeds up from
        /// rest; an arriving one slows to rest at its stop; a car on its way between those frames moves
        /// at an even speed. The curves are cubic Hermite segments whose end speeds match the even
        /// speed of the frames next to them, so the car speeds up and slows down without a jolt.
        /// </summary>
        public static float BoxT(bool departs, bool arrives, float t)
        {
            if (!departs && !arrives) return t;
            var u = departs ? (t - DepartHold) / (1f - DepartHold) : t;
            u = u < 0f ? 0f : u > 1f ? 1f : u;
            var u2 = u * u;
            var u3 = u2 * u;
            // Start at rest and end at rest: smoothstep.
            if (departs && arrives) return 3f * u2 - 2f * u3;
            // Start at rest, end at the next frame's speed, which is (1 - DepartHold) in u.
            if (departs) return -2f * u3 + 3f * u2 + (1f - DepartHold) * (u3 - u2);
            // Start at the last frame's speed (1 in t) and end at rest.
            return -u3 + u2 + u;
        }
    }
}

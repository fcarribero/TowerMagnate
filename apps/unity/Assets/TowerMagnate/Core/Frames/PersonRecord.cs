using System.Runtime.InteropServices;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One drawn person as the people shader reads it (48 bytes). Positions are world units: x is
    /// the feet centre, y the feet row (a floor's y plus half a unit, FEET_ROW 28 of the 32-pixel
    /// floor in peopleLayer.ts). The shader lerps from "from" to "to"; they are equal when the
    /// person snaps.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PersonRecord
    {
        public float fromX;
        public float fromY;
        public float toX;
        public float toY;
        /// <summary>Person number: p12 has 12.</summary>
        public uint id;
        /// <summary>Index into the LookTable entries of the frame.</summary>
        public uint look;
        /// <summary>
        /// Bits 0-2 mode (PeopleViews.Mode*), bit 3 facing left, bits 4-5 stress (0 normal, 1
        /// stressed, 2 very stressed), bit 6 carrying, bit 7 uniform, bit 8 wedding guest tint,
        /// bit 9 flight up, bit 10 the flight's exit is in span, bit 11 the flight is an escalator,
        /// bit 12 landing: the person stepped off a flight since the last frame, bit 13 a rider
        /// whose car waits for its doors to close before it moves, bit 14 followed, bit 15 a
        /// requester (the person marks of PersonMark.shader), bits 16-23 flight
        /// progress 0 to 255 (done / steps). Bits 24-31: on a flight with its exit, the steps left
        /// on it (up to 255); landing, the share of the publish spent on the flight, 0 to 255.
        /// </summary>
        public uint bits;
        /// <summary>
        /// Inside: bits 0-15 the unit's first column, bits 16-23 its width in columns (0 when no unit
        /// holds the person). Ride: bits 24-31 the rider's slot in the car, bits 0-23
        /// its car's key (CarRecord.carKey, the low 24 bits). Stairs with FlightExitBit,
        /// and walk or wait with LandingBit: the bits of a float, the feet x of the flight's exit
        /// (its pose at progress 1), on the level the person lands on.
        /// </summary>
        public uint span;
        /// <summary>The stress score (StressScore.Score, 0 to 10) as 0 to 255: the silhouette's red in the stress view (StressView.shader).</summary>
        public uint stress;
        /// <summary>
        /// Where a person changing between the corridor and a car waits for the car's doors
        /// (BoardingBit, ExitingBit): the corridor spot for one boarding, the place in the car at the
        /// car's stop for one getting off. Unused otherwise.
        /// </summary>
        public float holdX;
        public float holdY;
        /// <summary>With BoardingBit or ExitingBit: the car's index in the frame's cars, for its door state (CarRenderer, _CarDoorWait).</summary>
        public uint carIndex;

        public const int ModeMask = 0x7;
        public const int FacingLeftBit = 1 << 3;
        public const int StressShift = 4;
        public const int CarryingBit = 1 << 6;
        public const int UniformBit = 1 << 7;
        public const int GuestBit = 1 << 8;
        public const int FlightUpBit = 1 << 9;
        public const int FlightExitBit = 1 << 10;
        public const int EscalatorBit = 1 << 11;
        public const int LandingBit = 1 << 12;
        /// <summary>A rider whose car leaves a stop with its doors open: it waits with the car (CarRecord.BoxT).</summary>
        public const int CarHoldBit = 1 << 13;
        /// <summary>
        /// A rider whose car comes to a stop this frame: it slows down with the car (CarRecord.BoxT).
        /// Riders only: the flight fields that share bits 16 and up belong to people on stairs.
        /// </summary>
        public const int CarArriveBit = 1 << 16;
        /// <summary>
        /// A rider who boarded since the last frame: drawn at hold, in the corridor, until the car's
        /// doors are open. Riders only.
        /// </summary>
        public const int BoardingBit = 1 << 17;
        /// <summary>
        /// A person who got off a car since the last frame: drawn in the car (from at the car's from,
        /// hold at its stop, by the car's lerp) until its doors are open, then walks from hold. Walk
        /// or wait without LandingBit only.
        /// </summary>
        public const int ExitingBit = 1 << 18;
        /// <summary>A followed person (FollowedBlock): the lamp mark over the head.</summary>
        public const int FollowedBit = 1 << 14;
        /// <summary>A person who asked the tower for something (RequestersBlock): the request balloon.</summary>
        public const int RequesterBit = 1 << 15;
        public const int FlightProgressShift = 16;
        public const int FlightLeftShift = 24;
        public const int FlightShareShift = 24;
        public const int UnitWidthShift = 16;
        public const int RiderSlotShift = 24;

        public byte Mode => (byte)(bits & ModeMask);
    }
}

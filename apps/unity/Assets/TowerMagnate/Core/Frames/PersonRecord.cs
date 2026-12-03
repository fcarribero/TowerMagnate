using System.Runtime.InteropServices;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One drawn person as the people shader reads it (32 bytes). Positions are world units: x is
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
        /// bit 9 flight up, bits 16-23 flight progress 0 to 255 (done / steps).
        /// </summary>
        public uint bits;
        /// <summary>Inside: bits 0-15 the unit's first column, bits 16-23 its width in columns (0 when no unit holds the person). Ride: bits 24-31 the rider's slot in the car.</summary>
        public uint span;

        public const int ModeMask = 0x7;
        public const int FacingLeftBit = 1 << 3;
        public const int StressShift = 4;
        public const int CarryingBit = 1 << 6;
        public const int UniformBit = 1 << 7;
        public const int GuestBit = 1 << 8;
        public const int FlightUpBit = 1 << 9;
        public const int FlightProgressShift = 16;
        public const int UnitWidthShift = 16;
        public const int RiderSlotShift = 24;

        public byte Mode => (byte)(bits & ModeMask);
    }
}

using System;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Where People.shader draws a person, on the CPU: the same feet as PlacePerson in
    /// PeopleCommon.hlsl (the lerp, the walk off a flight, the car's lerp for a rider, the walk inside
    /// a unit), and the top middle of the stretched frame, the point the web's markers hang from
    /// (rect.x + rect.width / 2, rect.y). The selection arrow follows it. Allocates nothing.
    /// </summary>
    public static class PersonPlace
    {
        /// <summary>FRAME_WIDTH_PX and FRAME_HEIGHT_PX of PeopleCommon.hlsl.</summary>
        public const float FrameWidthPx = 12f;
        public const float FrameHeightPx = 24f;
        /// <summary>INSIDE_PERSON_COLUMNS of PeopleCommon.hlsl.</summary>
        const double InsidePersonColumns = 2.0;

        /// <summary>
        /// The top middle of the person's frame at lerp factor t (RenderClock.T) and animation time
        /// animMs (AnimationClock.WrappedMs, the shader's _AnimMs), in world units. False for a person
        /// inside with no unit holding them, whom the shader does not draw.
        /// </summary>
        public static bool TryHead(in PersonRecord person, in PersonLookGpu look, float t, double animMs, out Vec3 head)
        {
            head = default;
            float feetX, feetY;
            var mode = person.Mode;
            if ((person.bits & PersonRecord.LandingBit) != 0)
            {
                PickOrder.FeetOf(person, t, out feetX, out feetY);
            }
            else if (mode == PeopleViews.ModeInside)
            {
                var width = (int)((person.span >> PersonRecord.UnitWidthShift) & 0xffu);
                if (width == 0) return false;
                var inside = InsideMotion.Look(person.id, (int)(person.span & 0xffffu), width, animMs, InsidePersonColumns);
                feetX = (float)inside.X + 0.5f;
                feetY = person.fromY + (person.toY - person.fromY) * t;
            }
            else if (mode == PeopleViews.ModeRide)
            {
                var k = t;
                if ((person.bits & PersonRecord.CarHoldBit) != 0)
                {
                    k = Math.Min(Math.Max((t - CarRecord.DepartHold) / (1f - CarRecord.DepartHold), 0f), 1f);
                }
                feetX = person.fromX + (person.toX - person.fromX) * k;
                feetY = person.fromY + (person.toY - person.fromY) * k;
            }
            else
            {
                PickOrder.FeetOf(person, t, out feetX, out feetY);
            }

            var widthPx = FrameWidthPx * look.scaleX;
            var heightPx = FrameHeightPx * look.scaleY;
            // The left edge rounded to an art pixel, as the shader rounds it.
            var leftPx = (float)Math.Floor(feetX / WorldMap.ArtPixel - widthPx * 0.5f + 0.5f);
            head = new Vec3((leftPx + widthPx * 0.5f) * WorldMap.ArtPixel, feetY + heightPx * WorldMap.ArtPixel, 0f);
            return true;
        }

        /// <summary>The index of person p`id` in the frame's records (in id order), or -1.</summary>
        public static int IndexOf(PersonRecord[] people, int count, uint id)
        {
            var low = 0;
            var high = Math.Min(count, people.Length) - 1;
            while (low <= high)
            {
                var middle = (low + high) >> 1;
                var at = people[middle].id;
                if (at == id) return middle;
                if (at < id) low = middle + 1;
                else high = middle - 1;
            }
            return -1;
        }

        /// <summary>The number of "p12" (12); false for anything else. Allocates nothing.</summary>
        public static bool TryNumber(string? id, out uint number)
        {
            number = 0;
            if (id == null || id.Length < 2 || id.Length > 11 || id[0] != 'p') return false;
            ulong value = 0;
            for (var index = 1; index < id.Length; index++)
            {
                var digit = id[index] - '0';
                if (digit < 0 || digit > 9) return false;
                value = value * 10 + (ulong)digit;
            }
            if (value > uint.MaxValue) return false;
            number = (uint)value;
            return true;
        }
    }
}

using System;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// PersonPlace.TryHead against PlacePerson in Shaders/PeopleCommon.hlsl. The expected heads are
    /// worked out by hand from the shader's lines: the feet (landing 90-113, inside 114-132, ride
    /// 133-138, else the lerp of line 85), then the frame (144-150): leftPx = floor(feet.x * 12 -
    /// 12 * scaleX / 2 + 0.5), the head's middle at (leftPx + 12 * scaleX / 2) / 12 and its top at
    /// feet.y + 24 * scaleY / 12.
    /// </summary>
    public sealed class PersonPlaceTests
    {
        static readonly PersonLookGpu Plain = new PersonLookGpu { scaleX = 1f, scaleY = 1f };

        const float Pixel = 1f / 12f;

        [Test]
        public void FrameIsTwelveByTwentyFourArtPixels()
        {
            Assert.AreEqual(12f, PersonPlace.FrameWidthPx);
            Assert.AreEqual(24f, PersonPlace.FrameHeightPx);
        }

        static void AssertHead(float x, float y, Vec3 head)
        {
            Assert.AreEqual(x, head.X, 1e-4f, "x");
            Assert.AreEqual(y, head.Y, 1e-4f, "y");
        }

        [Test]
        public void WalkerLerpsFromToTo()
        {
            var record = new PersonRecord { fromX = 10.5f, fromY = 0.5f, toX = 12.5f, toY = 0.5f, id = 3, bits = PeopleViews.ModeWalk };
            Assert.IsTrue(PersonPlace.TryHead(record, Plain, 0.5f, 0, out var head));
            // feet (11.5, 0.5): leftPx = floor(138 - 6 + 0.5) = 132, middle (132 + 6) / 12 = 11.5, top 0.5 + 2.
            AssertHead(11.5f, 2.5f, head);
        }

        [Test]
        public void RiderWithCarHoldWaitsThenMovesOverTheRest()
        {
            var record = new PersonRecord { fromX = 10.5f, fromY = 4.5f, toX = 10.5f, toY = 12.5f, id = 5, bits = PeopleViews.ModeRide | PersonRecord.CarHoldBit };
            // CarBoxT (TowerCommon.hlsl): u = (0.7 - 0.4) / 0.6 = 0.5, speeding up: -1.4 u^3 + 2.4 u^2 = 0.425,
            // feet y 4.5 + 8 * 0.425 = 7.9.
            Assert.IsTrue(PersonPlace.TryHead(record, Plain, 0.7f, 0, out var head));
            AssertHead(10.5f, 9.9f, head);
            // Before the hold ends the rider stands with the car at its from.
            Assert.IsTrue(PersonPlace.TryHead(record, Plain, 0.3f, 0, out head));
            AssertHead(10.5f, 6.5f, head);
            // Without the hold the rider takes the plain lerp: 4.5 + 8 * 0.7 = 10.1.
            record.bits = PeopleViews.ModeRide;
            Assert.IsTrue(PersonPlace.TryHead(record, Plain, 0.7f, 0, out head));
            AssertHead(10.5f, 12.1f, head);
        }

        [Test]
        public void StretchedLookMovesTheHead()
        {
            var record = new PersonRecord { fromX = 10.5f, fromY = 8.5f, toX = 10.5f, toY = 8.5f, id = 5, bits = PeopleViews.ModeWait };
            var tall = new PersonLookGpu { scaleX = 14f / 12f, scaleY = 1.1f };
            Assert.IsTrue(PersonPlace.TryHead(record, tall, 1f, 0, out var head));
            // widthPx 14: leftPx = floor(126 - 7 + 0.5) = 119, middle (119 + 7) / 12 = 10.5; heightPx 26.4: top 8.5 + 2.2.
            AssertHead(10.5f, 10.7f, head);
        }

        [Test]
        public void LandingWalksToTheExitThenOnTheFloor()
        {
            // Off a flight: last pose (20.5, 6.5), exit x 22.5 on the floor at y 8.5, now at 25.5. Share 128/255.
            var record = new PersonRecord
            {
                fromX = 20.5f, fromY = 6.5f, toX = 25.5f, toY = 8.5f, id = 9,
                bits = (uint)(PeopleViews.ModeWalk | PersonRecord.LandingBit) | (128u << PersonRecord.FlightShareShift),
                span = unchecked((uint)BitConverter.SingleToInt32Bits(22.5f)),
            };
            const float share = 128f / 255f;
            // t below the share (lines 97-107): feet = from + (exit - from) * (t / share).
            var k = 0.25f / share;
            var feetX = 20.5f + 2f * k;
            var feetY = 6.5f + 2f * k;
            Assert.IsTrue(PersonPlace.TryHead(record, Plain, 0.25f, 0, out var head));
            AssertHead(((float)Math.Floor(feetX / Pixel - 6f + 0.5f) + 6f) * Pixel, feetY + 2f, head);
            Assert.AreEqual(21.5f, head.X, 1e-4f, "feet 21.496: leftPx 252, middle 258 art pixels");

            // t past the share (lines 108-112): from the exit along the floor.
            k = (0.75f - share) / (1f - share);
            feetX = 22.5f + 3f * k;
            Assert.IsTrue(PersonPlace.TryHead(record, Plain, 0.75f, 0, out head));
            AssertHead(((float)Math.Floor(feetX / Pixel - 6f + 0.5f) + 6f) * Pixel, 10.5f, head);
            Assert.AreEqual(24f, head.X, 1e-4f, "feet 23.994: leftPx 282, middle 288 art pixels");
        }

        [Test]
        public void InsideWalksWithInsideLookAndIsNotDrawnWithoutAUnit()
        {
            const uint id = 37;
            const int from = 126;
            const int width = 8;
            var record = new PersonRecord
            {
                fromX = 126.5f, fromY = 20.5f, toX = 126.5f, toY = 20.5f, id = id,
                bits = PeopleViews.ModeInside,
                span = from | (width << PersonRecord.UnitWidthShift),
            };
            foreach (var ms in new[] { 0.0, 1234.5, 9000.0, 61000.0 })
            {
                // Lines 125-128: InsideLook (InsideMotion.Look, checked against the shader by InsideMotionShaderTests) gives the
                // left edge for 2 columns; the feet are half a column right of it, at the record's lerped y.
                var look = InsideMotion.Look(id, from, width, ms, 2.0);
                var feetX = (float)look.X + 0.5f;
                Assert.IsTrue(PersonPlace.TryHead(record, Plain, 1f, ms, out var head), "at " + ms);
                AssertHead(((float)Math.Floor(feetX / Pixel - 6f + 0.5f) + 6f) * Pixel, 22.5f, head);
                Assert.GreaterOrEqual(head.X, from, "inside the unit at " + ms);
                Assert.LessOrEqual(head.X, from + width, "inside the unit at " + ms);
            }

            // Lines 116-123: no unit holds the person (width 0): drawn nowhere.
            record.span = from;
            Assert.IsFalse(PersonPlace.TryHead(record, Plain, 1f, 0, out _));
        }

        [Test]
        public void IndexOfAndNumber()
        {
            var people = new PersonRecord[5];
            for (var index = 0; index < 4; index++) people[index].id = (uint)(index * 3 + 1);
            Assert.AreEqual(2, PersonPlace.IndexOf(people, 4, 7));
            Assert.AreEqual(-1, PersonPlace.IndexOf(people, 4, 8));
            Assert.AreEqual(-1, PersonPlace.IndexOf(people, 3, 10), "only the first count records");
            Assert.IsTrue(PersonPlace.TryNumber("p123", out var number));
            Assert.AreEqual(123u, number);
            Assert.IsFalse(PersonPlace.TryNumber("u12", out _));
            Assert.IsFalse(PersonPlace.TryNumber("p", out _));
            Assert.IsFalse(PersonPlace.TryNumber("p1x", out _));
            Assert.IsFalse(PersonPlace.TryNumber(null, out _));
        }
    }
}

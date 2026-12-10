using System.Linq;
using System.Runtime.InteropServices;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class CarMergeTests
    {
        static CarView Car(int shaft, int index, int position, bool open = false, byte type = 0, int x = 100) => new CarView
        {
            ShaftId = "s" + shaft,
            ShaftNumber = shaft,
            Type = type,
            X = x,
            Index = index,
            Position = position,
            DoorsOpen = open,
        };

        static RenderFrame Filled(RenderFrame? last, params CarView[] cars)
        {
            var frame = new RenderFrame();
            CarFrameBuilder.Fill(cars.ToList(), frame, last);
            return frame;
        }

        static float Floor(int position) => WorldMap.FloorYOfIndex(position);

        /// <summary>A rider record of car `key` at slot `slot`, standing on a car floor at `carY`, its from unset.</summary>
        static PersonRecord Rider(uint id, uint key, int slot, float carY, byte type = 0, float shaftX = 100)
        {
            var offset = PeopleFrameBuilder.RiderOffset(type, slot);
            return new PersonRecord
            {
                fromX = float.NaN,
                fromY = float.NaN,
                toX = shaftX + 0.5f + offset.X,
                toY = carY + 0.5f + offset.Y,
                id = id,
                bits = PeopleViews.ModeRide,
                span = ((uint)slot << PersonRecord.RiderSlotShift) | key,
            };
        }

        static PersonRecord Walker(uint id, float x, float y, byte mode) => new PersonRecord
        {
            fromX = float.NaN,
            fromY = float.NaN,
            toX = x,
            toY = y,
            id = id,
            bits = mode,
        };

        static RenderFrame PeopleFrame(params PersonRecord[] people) => new RenderFrame { People = people, PeopleCount = people.Length };

        static PersonRecord[] MergedPeople(RenderFrame? last, RenderFrame cars, params PersonRecord[] people)
        {
            var records = people.ToArray();
            PeopleFrameBuilder.Merge(records, records.Length, last, 6, cars.Cars, cars.CarCount);
            return records;
        }

        static float Lerp(float from, float to, float t) => from + (to - from) * t;

        [Test]
        public void CarRecordIs32Bytes()
        {
            Assert.AreEqual(32, Marshal.SizeOf<CarRecord>());
        }

        [Test]
        public void CarLerpsFromItsLastPosition()
        {
            var last = Filled(null, Car(91, 0, 12, open: true), Car(91, 1, 15));
            var next = Filled(last, Car(91, 0, 13), Car(91, 1, 15, open: true));

            Assert.AreEqual(2, next.CarCount);
            var first = next.Cars[0];
            Assert.AreEqual(91u * 16, first.carKey);
            Assert.AreEqual(Floor(12), first.fromY);
            Assert.AreEqual(Floor(13), first.toY);
            Assert.AreEqual(CarRecord.OpenAtFrom, first.doorBits, "open where it was, closed where it is");
            var second = next.Cars[1];
            Assert.AreEqual(91u * 16 + 1, second.carKey);
            Assert.AreEqual(Floor(15), second.fromY);
            Assert.AreEqual(CarRecord.OpenAtTo, second.doorBits, "closed where it was, open where it is");
            Assert.AreEqual(100f, second.x);
        }

        [Test]
        public void NewCarSnaps()
        {
            var last = Filled(null, Car(3, 0, 20));
            var next = Filled(last, Car(3, 0, 21), Car(3, 1, 30, open: true), Car(7, 0, 40));
            Assert.AreEqual(Floor(20), next.Cars[0].fromY, "the old car lerps");
            Assert.AreEqual(next.Cars[1].toY, next.Cars[1].fromY, "a new car snaps");
            Assert.AreEqual(CarRecord.OpenAtTo | CarRecord.OpenAtFrom, next.Cars[1].doorBits, "with the same doors at both ends");
            Assert.AreEqual(next.Cars[2].toY, next.Cars[2].fromY);

            // After a Replace the host passes no last frame: every car snaps.
            var replaced = Filled(null, Car(3, 0, 25));
            Assert.AreEqual(replaced.Cars[0].toY, replaced.Cars[0].fromY);
        }

        [Test]
        public void CarsAreInIncreasingKeyWhateverTheShaftOrder()
        {
            var frame = Filled(null, Car(12, 0, 5), Car(3, 1, 6), Car(3, 0, 7), Car(100, 2, 8));
            CollectionAssert.AreEqual(new[] { 48u, 49u, 192u, 1602u }, frame.Cars.Take(frame.CarCount).Select(car => car.carKey).ToArray());
            Assert.AreEqual(2, CarFrameBuilder.IndexOf(frame.Cars, frame.CarCount, 192u));
            Assert.AreEqual(-1, CarFrameBuilder.IndexOf(frame.Cars, frame.CarCount, 50u));
        }

        [Test]
        public void RidersShareTheCarLerp()
        {
            var key = 91u * 16;
            var lastCars = Filled(null, Car(91, 0, 12));
            var last = PeopleFrame(Rider(5, key, 0, Floor(12)), Rider(6, key, 3, Floor(12)));
            last.Cars = lastCars.Cars;
            last.CarCount = lastCars.CarCount;
            var cars = Filled(last, Car(91, 0, 15));
            // p5 moved to slot 1 when someone got off, p6 kept its slot, p7 is new to the frame.
            var people = MergedPeople(last, cars, Rider(5, key, 1, Floor(15)), Rider(6, key, 3, Floor(15)), Rider(7, key, 4, Floor(15)));

            var car = cars.Cars[0];
            foreach (var rider in people)
            {
                var gap = rider.toY - car.toY;
                foreach (var t in new[] { 0f, 0.25f, 0.5f, 1f })
                {
                    var carY = Lerp(car.fromY, car.toY, t);
                    var riderY = Lerp(rider.fromY, rider.toY, t);
                    Assert.AreEqual(gap, riderY - carY, 1e-5, "p" + rider.id + " at t " + t);
                }
                Assert.AreEqual(rider.toX, rider.fromX, "p" + rider.id + " keeps its place in the car");
            }
        }

        [Test]
        public void BoardingWhileDepartingRidesFromTheCarFrom()
        {
            var key = 91u * 16 + 2;
            var lastCars = Filled(null, Car(91, 2, 10, open: true));
            var last = PeopleFrame(Walker(8, 98.5f, Floor(10) + 0.5f, PeopleViews.ModeWait));
            last.Cars = lastCars.Cars;
            last.CarCount = lastCars.CarCount;
            // The car left the lobby upward with p8, who waited there in the last frame.
            var cars = Filled(last, Car(91, 2, 11));
            var car = cars.Cars[0];
            Assert.Less(car.fromY, car.toY);
            var people = MergedPeople(last, cars, Rider(8, key, 2, Floor(11)));

            var offset = PeopleFrameBuilder.RiderOffset(0, 2);
            Assert.AreEqual(car.fromY + 0.5f + offset.Y, people[0].fromY, "from the car's from plus the offset");
            Assert.AreEqual(100f + 0.5f + offset.X, people[0].fromX, "at its place in the car, not where it waited");
        }

        [Test]
        public void DepartingCarWaitsForItsDoorsWithItsRiders()
        {
            var key = 91u * 16;
            var lastCars = Filled(null, Car(91, 0, 10, open: true), Car(92, 0, 20));
            var last = PeopleFrame(Rider(5, key, 0, Floor(10)));
            last.Cars = lastCars.Cars;
            last.CarCount = lastCars.CarCount;
            // Car 91 leaves floor 10 with its doors open there; car 92 was moving already.
            var cars = Filled(last, Car(91, 0, 12), Car(92, 0, 21));
            var departing = cars.Cars[0];
            var moving = cars.Cars[1];
            Assert.IsTrue(CarRecord.Departs(departing));
            Assert.IsFalse(CarRecord.Departs(moving));

            foreach (var t in new[] { 0f, 0.2f, CarRecord.DepartHold })
            {
                Assert.AreEqual(0f, CarRecord.BoxT(departing, t), "the box waits at its stop at t " + t);
            }
            Assert.AreEqual(0.5f, CarRecord.BoxT(departing, CarRecord.DepartHold + (1f - CarRecord.DepartHold) * 0.5f), 1e-5f);
            Assert.AreEqual(1f, CarRecord.BoxT(departing, 1f), 1e-5f);
            Assert.AreEqual(0.2f, CarRecord.BoxT(moving, 0.2f), "a car already on its way does not wait");

            var people = MergedPeople(last, cars, Rider(5, key, 0, Floor(12)), Rider(6, 92u * 16, 0, Floor(21)));
            Assert.AreNotEqual(0u, people[0].bits & PersonRecord.CarHoldBit, "the rider waits with its car");
            Assert.AreEqual(0u, people[1].bits & PersonRecord.CarHoldBit);
            Assert.AreEqual((uint)PeopleViews.ModeRide, people[0].bits & PersonRecord.ModeMask, "the mode is kept");
        }

        [Test]
        public void RiderOfACarMissingFromTheFrameSnaps()
        {
            var cars = Filled(null, Car(4, 0, 12));
            var people = MergedPeople(null, cars, Rider(9, 91u * 16, 0, Floor(15)));
            Assert.AreEqual(people[0].toY, people[0].fromY);
            Assert.AreEqual(people[0].toX, people[0].fromX);
        }

        [Test]
        public void RiderStandsOnTheCarFloorAtItsPlace()
        {
            // elevatorLayer.ts places a rider's frame at riderPlace in the car, so the feet are at
            // riderPlace.x + 6 pixels from the car's left and 42 rows below its top.
            for (var slot = 0; slot < 7; slot++)
            {
                var standard = PeopleFrameBuilder.RiderOffset(0, slot);
                Assert.AreEqual((5 + (slot % 5) * 7 + 6) / 12f - 0.5f, standard.X, 1e-6, "standard slot " + slot);
                Assert.AreEqual(0f, standard.Y, 1e-6, "on the floor where people stand");
                var express = PeopleFrameBuilder.RiderOffset(2, slot);
                Assert.AreEqual((5 + (slot % 8) * 7 + 6) / 12f - 0.5f, express.X, 1e-6, "express slot " + slot);
            }
        }

        [Test]
        public void FillPutsEveryRiderInItsCar()
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var frame = new RenderFrame();
            PeopleFrameBuilder.Fill(state, frame, null, new LookTable(TestCatalog.Instance), layout);

            Assert.AreEqual(TestCars.Of(state).Count, frame.CarCount);
            var riders = 0;
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                var person = frame.People[index];
                if (person.Mode != PeopleViews.ModeRide) continue;
                riders++;
                var car = CarFrameBuilder.IndexOf(frame.Cars, frame.CarCount, person.span & PeopleFrameBuilder.RiderCarKeyMask);
                Assert.GreaterOrEqual(car, 0, "p" + person.id + " is in a car of the frame");
                var record = frame.Cars[car];
                Assert.AreEqual(record.toY + 0.5f, person.toY, 1e-5, "p" + person.id + " stands on the car floor");
                Assert.That(person.toX, Is.InRange(record.x, record.x + 4), "p" + person.id + " inside the car");
            }
            var load = 0u;
            for (var index = 0; index < frame.CarCount; index++) load += frame.Cars[index].load;
            Assert.Greater(riders, 0, "someone rides");
            Assert.AreEqual(load, (uint)riders, "every rider is drawn");
        }

        [Test]
        public void ReuseCopiesTheCarsWithThePeople()
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var filled = new RenderFrame();
            PeopleFrameBuilder.Fill(state, filled, null, new LookTable(TestCatalog.Instance), layout);
            var copy = new RenderFrame();
            PeopleFrameBuilder.Reuse(copy, filled);
            Assert.AreEqual(filled.CarCount, copy.CarCount);
            CollectionAssert.AreEqual(filled.Cars.Take(filled.CarCount).ToArray(), copy.Cars.Take(copy.CarCount).ToArray());
        }
    }
}

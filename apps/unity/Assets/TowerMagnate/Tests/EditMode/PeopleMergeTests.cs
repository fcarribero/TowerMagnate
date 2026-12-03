using System;
using System.Linq;
using System.Runtime.InteropServices;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class PeopleMergeTests
    {
        /// <summary>A record whose from is unset (NaN), so a test sees what the merge wrote.</summary>
        static PersonRecord Record(uint id, float x, float y, byte mode, uint look = 0) => new PersonRecord
        {
            fromX = float.NaN,
            fromY = float.NaN,
            toX = x,
            toY = y,
            id = id,
            look = look,
            bits = mode,
        };

        static RenderFrame Frame(params PersonRecord[] people)
        {
            var frame = new RenderFrame();
            frame.People = people.ToArray();
            frame.PeopleCount = people.Length;
            return frame;
        }

        static PersonRecord[] Merged(RenderFrame? last, params PersonRecord[] people) => MergedOver(6, last, people);

        /// <summary>Merged with gap steps between the last frame and this one.</summary>
        static PersonRecord[] MergedOver(double gap, RenderFrame? last, params PersonRecord[] people)
        {
            var records = people.ToArray();
            PeopleFrameBuilder.Merge(records, records.Length, last, gap);
            return records;
        }

        static void AssertFrom(PersonRecord record, float x, float y)
        {
            Assert.AreEqual(x, record.fromX, "fromX of p" + record.id);
            Assert.AreEqual(y, record.fromY, "fromY of p" + record.id);
        }

        static void AssertSnapped(PersonRecord record) => AssertFrom(record, record.toX, record.toY);

        [Test]
        public void RecordIs32Bytes()
        {
            Assert.AreEqual(32, Marshal.SizeOf<PersonRecord>());
        }

        [Test]
        public void SameFloorWalkerLerpsFromItsLastPosition()
        {
            var last = Frame(Record(5, 10.5f, 4.5f, PeopleViews.ModeWalk));
            var merged = Merged(last, Record(5, 12.5f, 4.5f, PeopleViews.ModeWalk));
            AssertFrom(merged[0], 10.5f, 4.5f);
            Assert.AreEqual(12.5f, merged[0].toX);

            // A person who walked into a unit on the same floor lerps too.
            merged = Merged(last, Record(5, 11.5f, 4.5f, PeopleViews.ModeInside));
            AssertFrom(merged[0], 10.5f, 4.5f);
        }

        [Test]
        public void LevelChangeWithoutRideSnaps()
        {
            var last = Frame(
                Record(5, 10.5f, 4.5f, PeopleViews.ModeWalk),
                Record(6, 20.5f, 4.5f, PeopleViews.ModeInside),
                Record(7, 30.5f, 6f, PeopleViews.ModeStairs),
                Record(8, 40.5f, 12.5f, PeopleViews.ModeRide));
            var merged = Merged(last,
                Record(5, 10.5f, 8.5f, PeopleViews.ModeWalk),
                Record(6, 20.5f, -3.5f, PeopleViews.ModeWait),
                Record(7, 33.5f, 8.5f, PeopleViews.ModeWalk),
                Record(8, 41.5f, 16.5f, PeopleViews.ModeInside));
            foreach (var record in merged) AssertSnapped(record);
        }

        [Test]
        public void FlightLerpsFromItsLastPosition()
        {
            var last = Frame(Record(9, 30.5f, 4.5f, PeopleViews.ModeWalk));
            var merged = Merged(last, Record(9, 31.5f, 5.5f, PeopleViews.ModeStairs));
            AssertFrom(merged[0], 30.5f, 4.5f);
        }

        /// <summary>A stairs record that knows its flight's exit, as Fill writes it.</summary>
        static PersonRecord OnFlight(uint id, float x, float y, float exitX, int stepsLeft = 0, bool escalator = false)
        {
            var record = Record(id, x, y, PeopleViews.ModeStairs);
            record.bits |= PersonRecord.FlightExitBit | ((uint)stepsLeft << PersonRecord.FlightLeftShift);
            if (escalator) record.bits |= PersonRecord.EscalatorBit;
            record.span = (uint)BitConverter.SingleToInt32Bits(exitX);
            return record;
        }

        [Test]
        public void SteppingOffAFlightWalksOnFromTheLastPose()
        {
            var last = Frame(
                OnFlight(5, 31.5f, 7.0f, 33.5f),
                OnFlight(6, 31.5f, 7.0f, 33.5f),
                OnFlight(7, 31.5f, 7.0f, 33.5f),
                OnFlight(8, 31.5f, 7.0f, 33.5f));
            var merged = Merged(last,
                Record(5, 36.5f, 8.5f, PeopleViews.ModeWalk),
                Record(6, 34.5f, 8.5f, PeopleViews.ModeWait),
                Record(7, 36.5f, 16.5f, PeopleViews.ModeWalk),
                Record(8, 33.5f, 8.5f, PeopleViews.ModeInside));

            // From the last pose on the flight, by way of the exit, to the walk position.
            AssertFrom(merged[0], 31.5f, 7.0f);
            Assert.AreNotEqual(0u, merged[0].bits & PersonRecord.LandingBit, "p5 lands");
            Assert.AreEqual(33.5f, BitConverter.Int32BitsToSingle((int)merged[0].span), "p5 exit x");
            Assert.AreEqual((uint)PeopleViews.ModeWalk, merged[0].bits & PersonRecord.ModeMask);
            AssertFrom(merged[1], 31.5f, 7.0f);
            Assert.AreNotEqual(0u, merged[1].bits & PersonRecord.LandingBit, "p6 lands and waits");

            // More than a floor away, or inside a unit: snap as before.
            AssertSnapped(merged[2]);
            Assert.AreEqual(0u, merged[2].bits & PersonRecord.LandingBit);
            AssertSnapped(merged[3]);
            Assert.AreEqual(0u, merged[3].bits & PersonRecord.LandingBit);
        }

        [Test]
        public void SteppingOffAnEscalatorKeepsItsEscalatorBit()
        {
            var last = Frame(
                OnFlight(5, 31.5f, 7.0f, 37.5f, 2, escalator: true),
                OnFlight(6, 31.5f, 7.0f, 33.5f, 2));
            var merged = Merged(last,
                Record(5, 39.5f, 8.5f, PeopleViews.ModeWalk),
                Record(6, 34.5f, 8.5f, PeopleViews.ModeWalk));
            Assert.AreNotEqual(0u, merged[0].bits & PersonRecord.LandingBit, "p5 lands");
            Assert.AreNotEqual(0u, merged[0].bits & PersonRecord.EscalatorBit, "p5 came off an escalator");
            Assert.AreEqual(37.5f, BitConverter.Int32BitsToSingle((int)merged[0].span), "p5 exit x");
            Assert.AreNotEqual(0u, merged[1].bits & PersonRecord.LandingBit, "p6 lands");
            Assert.AreEqual(0u, merged[1].bits & PersonRecord.EscalatorBit, "p6 came off stairs");
        }

        /// <summary>The share of the publish a landing record spends on the flight, 0 to 255.</summary>
        static uint Share(PersonRecord record) => (record.bits >> PersonRecord.FlightShareShift) & 0xffu;

        [Test]
        public void LandingSplitsThePublishByTheStepsLeftOnTheFlight()
        {
            // As landing() in interpolation.ts: the flight takes left / gap of the publish, all of it
            // when the steps left cover the gap, and the walk from the exit takes the rest.
            var last = Frame(
                OnFlight(5, 31.5f, 7.0f, 33.5f, 3),
                OnFlight(6, 31.5f, 7.0f, 33.5f, 6),
                OnFlight(7, 31.5f, 7.0f, 33.5f, 9),
                OnFlight(8, 31.5f, 7.0f, 33.5f, 0),
                OnFlight(9, 31.5f, 7.0f, 33.5f, 1));
            var merged = MergedOver(6, last,
                Record(5, 36.5f, 8.5f, PeopleViews.ModeWalk),
                Record(6, 36.5f, 8.5f, PeopleViews.ModeWalk),
                Record(7, 36.5f, 8.5f, PeopleViews.ModeWalk),
                Record(8, 36.5f, 8.5f, PeopleViews.ModeWalk),
                Record(9, 36.5f, 8.5f, PeopleViews.ModeWait));
            Assert.AreEqual(128u, Share(merged[0]), "3 of 6 steps on the flight");
            Assert.AreEqual(255u, Share(merged[1]), "the flight takes the whole gap");
            Assert.AreEqual(255u, Share(merged[2]), "more flight than gap");
            Assert.AreEqual(0u, Share(merged[3]), "already at the exit");
            Assert.AreEqual(43u, Share(merged[4]), "1 of 6 steps");

            // A gap under a step counts as one, as landing() takes max(gap, 1).
            merged = MergedOver(0, last, Record(9, 36.5f, 8.5f, PeopleViews.ModeWalk));
            Assert.AreEqual(255u, Share(merged[0]));
        }

        [Test]
        public void NewPersonAppearsInPlace()
        {
            var last = Frame(Record(3, 1.5f, 4.5f, PeopleViews.ModeWalk), Record(9, 2.5f, 4.5f, PeopleViews.ModeWalk));
            var merged = Merged(last,
                Record(3, 3.5f, 4.5f, PeopleViews.ModeWalk),
                Record(5, 7.5f, 4.5f, PeopleViews.ModeWalk),
                Record(9, 4.5f, 4.5f, PeopleViews.ModeWalk),
                Record(11, 8.5f, 4.5f, PeopleViews.ModeWalk));
            AssertFrom(merged[0], 1.5f, 4.5f);
            AssertSnapped(merged[1]);
            AssertFrom(merged[2], 2.5f, 4.5f);
            AssertSnapped(merged[3]);
        }

        [Test]
        public void RemovedPersonIsDropped()
        {
            var last = Frame(
                Record(1, 1.5f, 4.5f, PeopleViews.ModeWalk),
                Record(2, 2.5f, 4.5f, PeopleViews.ModeWalk),
                Record(3, 3.5f, 4.5f, PeopleViews.ModeWalk));
            var merged = Merged(last, Record(1, 5.5f, 4.5f, PeopleViews.ModeWalk), Record(3, 6.5f, 4.5f, PeopleViews.ModeWalk));
            Assert.AreEqual(2, merged.Length);
            AssertFrom(merged[0], 1.5f, 4.5f);
            AssertFrom(merged[1], 3.5f, 4.5f);
        }

        /// <summary>A rider record in car `key`, its from unset.</summary>
        static PersonRecord Riding(uint id, float x, float y, uint key)
        {
            var record = Record(id, x, y, PeopleViews.ModeRide);
            record.span = key;
            return record;
        }

        /// <summary>A frame whose only car, key 1456 (s91, car 0), goes from fromY to toY.</summary>
        static RenderFrame CarGoing(float fromY, float toY)
        {
            var frame = new RenderFrame { Cars = new[] { new CarRecord { x = 100, fromY = fromY, toY = toY, carKey = 1456 } }, CarCount = 1 };
            return frame;
        }

        [Test]
        public void RiderLerpsWithTheCar()
        {
            var last = Frame(Riding(7, 100.5f, 8.5f, 1456), Record(8, 90.5f, 4.5f, PeopleViews.ModeWait));
            var cars = CarGoing(8f, 12f);
            var records = new[] { Riding(7, 100.5f, 12.5f, 1456), Riding(8, 101.5f, 12.5f, 1456) };
            PeopleFrameBuilder.Merge(records, records.Length, last, 6, cars.Cars, cars.CarCount);
            AssertFrom(records[0], 100.5f, 8.5f);
            // Boarding takes the car's from plus the rider offset, never where the person waited.
            AssertFrom(records[1], 101.5f, 8.5f);
        }

        [Test]
        public void LeavingACarGlidesWithTheCarFromWhereItWasDrawn()
        {
            // The car stood at the stop in the last frame: p8 walks out from its place in the car.
            // Into a unit it snaps.
            var last = Frame(Riding(8, 101.5f, 12.5f, 1456), Riding(9, 102.5f, 12.5f, 1456));
            var merged = Merged(last, Record(8, 98.5f, 12.5f, PeopleViews.ModeWalk), Record(9, 96.5f, 12.5f, PeopleViews.ModeInside));
            AssertFrom(merged[0], 101.5f, 12.5f);
            AssertSnapped(merged[1]);
        }

        [Test]
        public void LeavingACarThatWasFloorsAwaySnaps()
        {
            // The car was four floors below at the last fill: p8 does not slide across the slabs.
            var last = Frame(Riding(8, 101.5f, 8.5f, 1456));
            var merged = Merged(last, Record(8, 98.5f, 12.5f, PeopleViews.ModeWalk));
            AssertSnapped(merged[0]);
        }

        [Test]
        public void MergeCopiesOnlyPositions()
        {
            var last = Frame(Record(5, 10.5f, 4.5f, PeopleViews.ModeWalk, look: 40));
            last.People[0].bits |= 1u << 3;
            var merged = Merged(last, Record(5, 12.5f, 4.5f, PeopleViews.ModeWalk, look: 2));
            Assert.AreEqual(2u, merged[0].look);
            Assert.AreEqual((uint)PeopleViews.ModeWalk, merged[0].bits);
            Assert.AreEqual(5u, merged[0].id);
        }

        [Test]
        public void NoLastFrameMeansEveryoneSnaps()
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var looks = new LookTable(TestCatalog.Instance);
            var frame = new RenderFrame();
            PeopleFrameBuilder.Fill(state, frame, null, looks, layout);

            Assert.AreEqual(MorningStates.Fixture("vertical-slice")["people"]!.Count(), frame.PeopleCount);
            for (var index = 0; index < frame.PeopleCount; index++) AssertSnapped(frame.People[index]);
            for (var index = 1; index < frame.PeopleCount; index++) Assert.Less(frame.People[index - 1].id, frame.People[index].id);

            // Filled again against that frame, everyone is in the same place, so from is the last to.
            var next = new RenderFrame();
            PeopleFrameBuilder.Fill(state, next, frame, looks, layout);
            Assert.AreEqual(frame.PeopleCount, next.PeopleCount);
            for (var index = 0; index < next.PeopleCount; index++) AssertSnapped(next.People[index]);
        }

        [Test]
        public void FrameCarriesTheLookTable()
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var looks = new LookTable(TestCatalog.Instance);
            var frame = new RenderFrame();
            PeopleFrameBuilder.Fill(state, frame, null, looks, layout);

            Assert.Greater(looks.Count, 0);
            Assert.AreSame(looks.Entries, frame.Looks);
            Assert.AreEqual(looks.Count, frame.LookCount);
            Assert.AreEqual(looks.Version, frame.LookVersion);
            Assert.AreEqual(looks.Generation, frame.LookGeneration);
        }

        [Test]
        public void LookResetGivesEveryRecordAnIndexOfTheFreshTable()
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var looks = new LookTable(TestCatalog.Instance);
            for (var id = 100000; id < 105000; id++) looks.IndexOf(id, "customer", false, false);
            Assert.IsTrue(looks.ShouldReset(state.People.Id.Count));
            var generation = looks.Generation;

            var frame = new RenderFrame();
            PeopleFrameBuilder.Fill(state, frame, null, looks, layout);

            Assert.AreEqual(generation + 1, frame.LookGeneration);
            Assert.AreEqual(looks.Count, frame.LookCount);
            Assert.Less(looks.Count, 5000);
            Assert.Greater(frame.PeopleCount, 0);
            for (var index = 0; index < frame.PeopleCount; index++) Assert.Less(frame.People[index].look, (uint)looks.Count);
        }

        [Test]
        public void HostFramesCarryThePeople()
        {
            var json = TowerMagnate.Engine.EngineApi.SerializeState(MorningStates.Of("vertical-slice"));
            var expected = MorningStates.Fixture("vertical-slice")["people"]!.Count();
            var log = new TestLog();
            using var host = new SimHost(new SimHostOptions { Ticks = new FakeTicks(), Log = log, InitialSpeed = 0, Catalog = TestCatalog.Instance });
            using var reader = new HostReader(host);
            host.Start(TowerSource.FromJson(json));
            var frame = reader.WaitFor(f => f.Phase == HostPhase.Running && f.PeopleCount > 0, 30);
            Assert.AreEqual(expected, frame.PeopleCount);
            Assert.AreEqual(3, frame.CarCount, "the cars come with the people");
            Assert.Greater(frame.LookCount, 0);
            Assert.Greater(frame.PublishMs, 0f);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [TestCase("vertical-slice")]
        [TestCase("every-unit")]
        public void RecordBitsCarryTheDrawnPerson(string name)
        {
            var state = MorningStates.Of(name);
            var layout = LayoutBuilder.Build(state, 1, null);
            var frame = new RenderFrame();
            PeopleFrameBuilder.Fill(state, frame, null, new LookTable(TestCatalog.Instance), layout);
            var drawn = new System.Collections.Generic.List<DrawnPerson>();
            PeopleViews.Collect(state, new PeopleViewBuffers(), drawn);
            Assert.AreEqual(drawn.Count, frame.PeopleCount);

            int carrying = 0, uniform = 0, inside = 0, insideWithUnit = 0, riders = 0, left = 0, stressed = 0;
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                var record = frame.People[index];
                var person = drawn[index];
                var label = "p" + person.Id;
                Assert.AreEqual((uint)person.Id, record.id, label);
                Assert.AreEqual((uint)person.Mode, record.bits & 7u, label + " mode");
                Assert.AreEqual((uint)person.Stress, (record.bits >> 4) & 3u, label + " stress");
                Assert.AreEqual(person.Carrying, (record.bits & (1u << 6)) != 0, label + " carrying");
                Assert.AreEqual(person.Uniform, (record.bits & (1u << 7)) != 0, label + " uniform");
                Assert.AreEqual(0u, record.bits & (1u << 8), label + " guest bit is not set yet");
                // A person on a flight faces the way the flight pose says; everyone else keeps the pool's facing.
                if (!person.Flight.HasValue) Assert.AreEqual(person.FacingLeft, (record.bits & (1u << 3)) != 0, label + " facing");
                if (person.Carrying) carrying++;
                if (person.Uniform) uniform++;
                if (person.Stress > 0) stressed++;
                if ((record.bits & (1u << 3)) != 0) left++;

                if (person.Mode == PeopleViews.ModeInside)
                {
                    inside++;
                    var expected = 0u;
                    foreach (var unit in layout.Units)
                    {
                        if (unit.Level != person.Level || person.X < unit.X - 1 || person.X >= unit.X + unit.Width + 1) continue;
                        expected = (uint)unit.X | ((uint)unit.Width << 16);
                        break;
                    }
                    Assert.AreEqual(expected, record.span, label + " inside span");
                    if (expected != 0) insideWithUnit++;
                }
                else if (person.Mode == PeopleViews.ModeRide)
                {
                    riders++;
                    Assert.GreaterOrEqual(person.RiderSlot, 0, label);
                    Assert.AreEqual(((uint)person.RiderSlot << 24) | person.RiderCarKey, record.span, label + " rider slot and car");
                }
                else if ((record.bits & PersonRecord.FlightExitBit) != 0)
                {
                    Assert.AreEqual((uint)PeopleViews.ModeStairs, record.bits & 7u, label + " only flights have an exit");
                }
                else
                {
                    Assert.AreEqual(0u, record.span, label + " span");
                }
            }
            Assert.Greater(insideWithUnit, 0, "someone inside a unit");
            Assert.Greater(left, 0, "someone facing left");
            if (name == "vertical-slice")
            {
                Assert.Greater(riders, 0, "someone riding");
                Assert.Greater(stressed, 0, "someone stressed");
            }
            else
            {
                Assert.Greater(carrying, 0, "someone carrying");
                Assert.Greater(uniform, 0, "someone in uniform");
            }
        }

        [Test]
        public void FlightPeopleStandBetweenTheirTwoFloors()
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var frame = new RenderFrame();
            PeopleFrameBuilder.Fill(state, frame, null, new LookTable(TestCatalog.Instance), layout);

            var drawn = new System.Collections.Generic.List<DrawnPerson>();
            PeopleViews.Collect(state, new PeopleViewBuffers(), drawn);
            var onFlights = 0;
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                var record = frame.People[index];
                var person = drawn[index];
                Assert.AreEqual((uint)person.Id, record.id);
                if (!person.Flight.HasValue) continue;
                onFlights++;
                var flight = person.Flight.Value;
                Assert.AreEqual((uint)PeopleViews.ModeStairs, record.bits & 7u);
                Assert.AreEqual(flight.Up, (record.bits & (1u << 9)) != 0);
                Assert.AreEqual((uint)System.Math.Floor(flight.Done * 255.0 / flight.Steps + 0.5), (record.bits >> 16) & 0xffu);
                var floor = WorldMap.FloorY(person.Level) + 0.5f;
                Assert.That(record.toY, Is.InRange(floor - WorldMap.FloorHeight, floor + WorldMap.FloorHeight), "p" + person.Id);

                // The exit is the flight's pose at progress 1, feet half a column right of it.
                var span = SpanUnder(layout, person.Level, flight.Up, person.X);
                Assert.IsTrue(span.HasValue, "p" + person.Id + " stands on a flight of the layout");
                Assert.AreNotEqual(0u, record.bits & PersonRecord.FlightExitBit, "p" + person.Id + " exit");
                var exit = FlightMotion.Pose(span!.Value, flight.Up, 1);
                Assert.AreEqual((float)exit.X + 0.5f, BitConverter.Int32BitsToSingle((int)record.span), "p" + person.Id + " exit x");
                Assert.AreEqual(span.Value.Escalator, (record.bits & PersonRecord.EscalatorBit) != 0, "p" + person.Id + " escalator");
                Assert.AreEqual((uint)Math.Min(flight.Steps - flight.Done, 255), (record.bits >> PersonRecord.FlightLeftShift) & 0xffu, "p" + person.Id + " steps left");
            }
            Assert.Greater(onFlights, 0, "the fixture has people on stairs");
        }

        static FlightSpan? SpanUnder(LayoutSnapshot layout, int level, bool up, double x)
        {
            var spans = new System.Collections.Generic.Dictionary<int, FlightSpan[]>();
            foreach (var transport in layout.Transports)
            {
                var escalator = transport.Type == 1;
                var lower = WorldMap.LevelIndex(transport.Level);
                var span = new FlightSpan(transport.X, escalator ? 8 : 4, lower, escalator);
                spans[lower] = spans.TryGetValue(lower, out var list) ? list.Append(span).ToArray() : new[] { span };
            }
            return FlightMotion.FindSpan(spans, WorldMap.LevelIndex(level), up, x);
        }
    }
}

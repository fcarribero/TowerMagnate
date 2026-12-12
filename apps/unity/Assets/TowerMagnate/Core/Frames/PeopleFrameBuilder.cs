using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Fills a render frame's people records from the state, on the simulation thread, and merges
    /// them with the last published frame so every record knows where it was drawn.
    /// </summary>
    public static class PeopleFrameBuilder
    {
        const int FirstCapacity = 256;
        /// <summary>A floor's y plus this is the feet row: row 42 of the 48-pixel floor (FEET_ROW in peopleLayer.ts).</summary>
        const float FeetAboveFloor = 0.5f;
        /// <summary>The feet are half a column right of a person's column.</summary>
        const float FeetRightOfColumn = 0.5f;

        /// <summary>Lists reused across calls. One per thread, so tests on the main thread never share the simulation thread's.</summary>
        [ThreadStatic] static Scratch? scratch;
        static long fills;

        /// <summary>
        /// One record per person `peopleViews` draws over the whole tower, in id order, into
        /// `back.People`, then merged with `lastPublished`. The host passes null for `lastPublished`
        /// when the tower was replaced since (its TowerEpoch differs), so nobody lerps from a person
        /// of the old tower. Resets the look table first when it has grown past its limit, so every
        /// record of this frame indexes the fresh table. Grows `back.People` by doubling only.
        /// The records lerp from `lastPublished.PeopleStep` (the step of the fill it carries) to
        /// `back.Step`, and the frame's people span says so. The cars are filled first, in this same
        /// fill (CarFrameBuilder), so the riders can take their car's lerp. `events`, read from the same
        /// state, marks the guests of a pending wedding with PersonRecord.GuestBit (the warm tint of
        /// WeddingOf in eventPlan.ts); without it nobody is marked. `followed` and `requesters`, the
        /// frame's newest UI blocks, set PersonRecord.FollowedBit and RequesterBit (the person marks);
        /// without them nobody carries a mark.
        /// </summary>
        public static void Fill(TowerState state, RenderFrame back, RenderFrame? lastPublished, LookTable looks, LayoutSnapshot layout, EventViews? events = null,
            FollowedBlock? followed = null, RequestersBlock? requesters = null)
        {
            if (looks.ShouldReset(state.People.Id.Count)) looks.Reset();
            var work = scratch ??= new Scratch();
            work.Prepare(layout, looks, state.People.Id.Count);
            work.Marks.Read(followed, requesters);
            CarViews.Collect(work.Buffers.ShaftsOf(state), work.Cars);
            CarFrameBuilder.Fill(work.Cars, back, lastPublished);
            PeopleViews.Collect(state, work.Buffers, work.Drawn);

            var count = work.Drawn.Count;
            if (back.People.Length < count)
            {
                var size = Math.Max(FirstCapacity, back.People.Length);
                while (size < count) size *= 2;
                back.People = new PersonRecord[size];
            }
            var people = back.People;
            var kinds = state.People.Kind;
            var marks = work.Marks;
            marks.Rewind();
            // The next marked id: one compare per person until it is reached.
            var nextMarked = marks.NextId;
            for (var index = 0; index < count; index++)
            {
                var person = work.Drawn[index];
                people[index] = RecordOf(person, work.LookOf(person, looks, kinds[person.Slot]), work);
                if (events != null && events.GuestCount > 0 && events.IsGuest((int)person.Id)) people[index].bits |= PersonRecord.GuestBit;
                if (people[index].id >= nextMarked)
                {
                    people[index].bits |= marks.Next(people[index].id);
                    nextMarked = marks.NextId;
                }
            }
            marks.Applied();
            back.PeopleFromStep = lastPublished?.PeopleStep ?? back.Step;
            back.PeopleStep = back.Step;
            Merge(people, count, lastPublished, back.PeopleStep - back.PeopleFromStep, back.Cars, back.CarCount);

            back.PeopleCount = count;
            back.PeopleFill = System.Threading.Interlocked.Increment(ref fills);
            back.Looks = looks.Entries;
            back.LookCount = looks.Count;
            back.LookGeneration = looks.Generation;
        }

        /// <summary>
        /// Copies the people of `last` (records, looks and span) and its cars into `back` instead of
        /// filling them, for a publish between two fills. The records keep lerping over the last
        /// fill's span. Grows `back.People` by doubling only. When `followed` and `requesters` (the
        /// frame's newest UI blocks) mark other people than the copied records carry, the copies take
        /// the new marks and a new fill number (the renderers upload only a new fill), so a follow
        /// while paused shows at once; otherwise the marks are not touched.
        /// </summary>
        public static void Reuse(RenderFrame back, RenderFrame last, FollowedBlock? followed = null, RequestersBlock? requesters = null)
        {
            CarFrameBuilder.Reuse(back, last);
            var count = last.PeopleCount;
            if (back.People.Length < count)
            {
                var size = Math.Max(FirstCapacity, back.People.Length);
                while (size < count) size *= 2;
                back.People = new PersonRecord[size];
            }
            Array.Copy(last.People, back.People, count);
            back.PeopleCount = count;
            back.PeopleFromStep = last.PeopleFromStep;
            back.PeopleStep = last.PeopleStep;
            back.PeopleFill = last.PeopleFill;
            if (followed != null || requesters != null)
            {
                var marks = (scratch ??= new Scratch()).Marks;
                marks.Read(followed, requesters);
                if (!marks.SameAsApplied())
                {
                    marks.Restamp(back.People, count);
                    // New records for the renderers, which upload only a new fill.
                    back.PeopleFill = System.Threading.Interlocked.Increment(ref fills);
                }
            }
            back.Looks = last.Looks;
            back.LookCount = last.LookCount;
            back.LookGeneration = last.LookGeneration;
        }

        /// <summary>
        /// Sets each record's from position against the last frame. Both lists are in id order, so
        /// one pass finds each person. Only fromX and fromY are written, except for a person who
        /// stepped off a flight: that record also takes the landing bit, the flight's escalator bit,
        /// the flight's share of the publish and the flight's exit in span. gap is the steps from
        /// the last frame to this one. A record of the last frame may hold a look index of an
        /// older look table generation; it is never read here. A rider takes the lerp of its car,
        /// found by the car key in its span among the frame's merged `cars`.
        /// </summary>
        internal static void Merge(PersonRecord[] people, int count, RenderFrame? last, double gap, CarRecord[]? cars = null, int carCount = 0)
        {
            var lastPeople = last?.People;
            var lastCount = lastPeople == null ? 0 : last!.PeopleCount;
            var j = 0;
            for (var index = 0; index < count; index++)
            {
                ref var record = ref people[index];
                while (j < lastCount && lastPeople![j].id < record.id) j++;
                if (record.Mode == PeopleViews.ModeRide)
                {
                    // Riding, boarding or new to the frame: with the car, from its from position.
                    RideWithTheCar(ref record, cars, carCount);
                    if (j < lastCount && lastPeople![j].id == record.id && lastPeople[j].Mode != PeopleViews.ModeRide)
                    {
                        Boards(ref record, lastPeople[j], cars, carCount);
                    }
                }
                else if (j < lastCount && lastPeople![j].id == record.id && GetsOff(ref record, lastPeople[j], cars, carCount))
                {
                    // Off a car: it waits in the car for the doors, then walks out.
                }
                else if (j < lastCount && lastPeople![j].id == record.id)
                {
                    ref readonly var before = ref lastPeople[j];
                    var sameFloor = before.Mode != PeopleViews.ModeRide && before.toY == record.toY;
                    var onFlight = record.Mode == PeopleViews.ModeStairs;
                    if (Lands(before, record))
                    {
                        // Off a flight onto its exit level: the shader walks from the last pose on the
                        // flight to its exit and on to where the person is now, as drawnOnFlight does.
                        record.fromX = before.toX;
                        record.fromY = before.toY;
                        record.bits |= PersonRecord.LandingBit | (before.bits & PersonRecord.EscalatorBit) | FlightShare(before, gap);
                        record.span = before.span;
                    }
                    else if (sameFloor || onFlight || LeavesTheCar(before, record))
                    {
                        // Lerp from where the person was drawn.
                        record.fromX = before.toX;
                        record.fromY = before.toY;
                    }
                    else
                    {
                        // Changed level outside a car: snap.
                        Snap(ref record);
                    }
                }
                else
                {
                    // New to the frame: appears in place.
                    Snap(ref record);
                }
            }
        }

        /// <summary>
        /// The share of the publish the flight takes, 0 to 255 at FlightShareShift: the steps left on
        /// it over the gap, all of it when the steps left cover the gap, as landing() in
        /// interpolation.ts splits it. The walk from the exit takes the rest.
        /// </summary>
        static uint FlightShare(in PersonRecord before, double gap)
        {
            var left = (before.bits >> PersonRecord.FlightLeftShift) & 0xffu;
            var share = Math.Min(left / Math.Max(gap, 1), 1);
            return (uint)Math.Floor(share * 255 + 0.5) << PersonRecord.FlightShareShift;
        }

        /// <summary>
        /// A person who was on a flight with a known exit and now walks or waits within a floor of
        /// where they were drawn has stepped off it. Anyone else who left a flight (into a unit, a
        /// car, or further than a floor) snaps as before.
        /// </summary>
        static bool Lands(in PersonRecord before, in PersonRecord record)
        {
            if (before.Mode != PeopleViews.ModeStairs || (before.bits & PersonRecord.FlightExitBit) == 0) return false;
            if (record.Mode != PeopleViews.ModeWalk && record.Mode != PeopleViews.ModeWait) return false;
            return Math.Abs(record.toY - before.toY) <= WorldMap.FloorHeight;
        }

        /// <summary>
        /// A rider's from is its car's from plus its place in the car (the record's to minus the
        /// car's to), so the rider and the car share one lerp and the rider never leaves the car
        /// floor. That holds for a rider who just boarded too, even while the car departs: the rider
        /// never lerps from its own last position. A rider whose car is not in the frame snaps.
        /// </summary>
        static void RideWithTheCar(ref PersonRecord record, CarRecord[]? cars, int carCount)
        {
            var car = CarFrameBuilder.IndexOf(cars, carCount, record.span & RiderCarKeyMask);
            if (car < 0)
            {
                Snap(ref record);
                return;
            }
            record.fromX = record.toX;
            record.fromY = cars![car].fromY + (record.toY - cars[car].toY);
            if (CarRecord.Departs(cars[car])) record.bits |= PersonRecord.CarHoldBit;
            if (CarRecord.Arrives(cars[car])) record.bits |= PersonRecord.CarArriveBit;
        }

        /// <summary>
        /// A rider who was in the corridor at the last frame waits there, at hold, for the car's doors
        /// (People shader, BoardingBit). A boarding whose car is not in the frame, or who was not on the
        /// car's floor, just rides.
        /// </summary>
        static void Boards(ref PersonRecord record, in PersonRecord before, CarRecord[]? cars, int carCount)
        {
            var car = CarFrameBuilder.IndexOf(cars, carCount, record.span & RiderCarKeyMask);
            if (car < 0 || before.Mode == PeopleViews.ModeInside || before.Mode == PeopleViews.ModeStairs) return;
            if (Math.Abs(before.toY - record.toY) > WorldMap.FloorHeight / 2f) return;
            record.bits |= PersonRecord.BoardingBit;
            record.holdX = before.toX;
            record.holdY = before.toY;
            record.carIndex = (uint)car;
        }

        /// <summary>
        /// A person who rode at the last frame and walks or waits now, whose car is in the frame: drawn
        /// in the car, at their place in it, following the car's lerp to its stop until the doors are
        /// open (People shader, ExitingBit), then walking from there. False when the car is gone.
        /// </summary>
        static bool GetsOff(ref PersonRecord record, in PersonRecord before, CarRecord[]? cars, int carCount)
        {
            if (before.Mode != PeopleViews.ModeRide) return false;
            if (record.Mode != PeopleViews.ModeWalk && record.Mode != PeopleViews.ModeWait) return false;
            var car = CarFrameBuilder.IndexOf(cars, carCount, before.span & RiderCarKeyMask);
            if (car < 0) return false;
            ref readonly var found = ref cars![car];
            var slot = (int)(before.span >> PersonRecord.RiderSlotShift);
            // The rider's feet above the car floor, as RecordOf places a rider.
            var above = FeetAboveFloor + RiderOffset((byte)found.shaftType, slot).Y;
            record.fromX = before.toX;
            record.fromY = found.fromY + above;
            record.holdX = before.toX;
            record.holdY = found.toY + above;
            record.carIndex = (uint)car;
            record.bits |= PersonRecord.ExitingBit;
            if (CarRecord.Departs(found)) record.bits |= PersonRecord.CarHoldBit;
            if (CarRecord.Arrives(found)) record.bits |= PersonRecord.CarArriveBit;
            return true;
        }

        /// <summary>
        /// A rider who got off since the last frame and walks or waits now, and whose car stood at its
        /// stop already in the last frame (the rider was drawn on the floor it walks on now): it walks
        /// out of the car from where it was drawn. A rider whose car was on another floor at the last
        /// fill snaps, so nobody slides across a slab at corridor depth.
        /// </summary>
        static bool LeavesTheCar(in PersonRecord before, in PersonRecord record) =>
            before.Mode == PeopleViews.ModeRide && before.toY == record.toY
            && (record.Mode == PeopleViews.ModeWalk || record.Mode == PeopleViews.ModeWait);

        static void Snap(ref PersonRecord record)
        {
            record.fromX = record.toX;
            record.fromY = record.toY;
        }

        static PersonRecord RecordOf(in DrawnPerson person, int look, Scratch work)
        {
            var bits = (uint)person.Mode | ((uint)person.Stress << PersonRecord.StressShift);
            if (person.Carrying) bits |= PersonRecord.CarryingBit;
            if (person.Uniform) bits |= PersonRecord.UniformBit;
            var facingLeft = person.FacingLeft;
            var shift = person.Mode == PeopleViews.ModeRide ? 0f : CrewShift(person.Kind, (uint)person.Id);
            var x = person.X + FeetRightOfColumn + shift;
            var y = WorldMap.FloorY(person.Level) + FeetAboveFloor;
            uint span = 0;

            if (person.Mode == PeopleViews.ModeRide)
            {
                // The car's floor at the shaft's column, plus the rider's place in the car.
                var slot = Math.Max(0, person.RiderSlot);
                var (offsetX, offsetY) = RiderOffset(person.RiderShaftType, slot);
                x += offsetX;
                y += offsetY;
                span = ((uint)Math.Min(slot, 255) << PersonRecord.RiderSlotShift) | (person.RiderCarKey & RiderCarKeyMask);
            }
            else if (person.Mode == PeopleViews.ModeInside)
            {
                span = work.UnitSpanAt(person.Level, person.X);
            }

            if (person.Flight.HasValue)
            {
                var flight = person.Flight.Value;
                if (flight.Up) bits |= PersonRecord.FlightUpBit;
                var progress = flight.Steps > 0 ? (double)flight.Done / flight.Steps : 1;
                bits |= (uint)Math.Floor(progress * 255 + 0.5) << PersonRecord.FlightProgressShift;
                var found = FlightMotion.FindSpan(work.Spans, WorldMap.LevelIndex(person.Level), flight.Up, person.X);
                if (found.HasValue)
                {
                    var pose = FlightMotion.Pose(found.Value, flight.Up, progress);
                    x = (float)pose.X + FeetRightOfColumn + shift;
                    y = WorldMap.FloorYOfIndex((float)pose.Position) + FeetAboveFloor;
                    facingLeft = pose.FacingLeft;
                    if (person.Mode == PeopleViews.ModeStairs)
                    {
                        // The exit, so the next frame can walk the person off the flight.
                        var exit = FlightMotion.Pose(found.Value, flight.Up, 1);
                        span = (uint)BitConverter.SingleToInt32Bits((float)exit.X + FeetRightOfColumn + shift);
                        bits |= PersonRecord.FlightExitBit;
                        bits |= (uint)Math.Clamp(flight.Steps - flight.Done, 0, 255) << PersonRecord.FlightLeftShift;
                        if (found.Value.Escalator) bits |= PersonRecord.EscalatorBit;
                    }
                }
            }
            if (facingLeft) bits |= PersonRecord.FacingLeftBit;

            return new PersonRecord
            {
                fromX = x,
                fromY = y,
                toX = x,
                toY = y,
                id = (uint)person.Id,
                look = (uint)look,
                bits = bits,
                span = span,
                stress = person.StressShade,
            };
        }

        /// <summary>The bits of a rider's span that hold its car key (the low 24).</summary>
        /// <summary>
        /// crewShift of peopleLayer.ts: a builder stands up to 0.6 columns off their column, by their
        /// id, so a crew on one site does not stack into one figure. Everyone else stands on the column.
        /// </summary>
        internal static float CrewShift(string kind, uint id) =>
            kind == "builder" ? ((PersonFrames.IdlePhase(id) % 5) - 2) * 0.3f : 0f;

        internal const uint RiderCarKeyMask = (1u << PersonRecord.RiderSlotShift) - 1;

        const int RiderFrameWidth = 12;
        const int RiderFrameHeight = 24;

        /// <summary>
        /// Where a rider's feet stand, from the feet of a person at the shaft's column on the car's
        /// level (column + 0.5, floor + 0.5), in world units: RiderPlace gives the top-left of the
        /// 12 by 24 frame inside the car, and CarOrigin centres the car in the shaft on the floor.
        /// </summary>
        internal static (float X, float Y) RiderOffset(byte shaftType, int slot)
        {
            var place = ElevatorPlan.RiderPlace(shaftType, slot);
            var size = ElevatorPlan.CarSize(shaftType);
            var carLeft = (ElevatorPlan.ShaftWidthPixels(shaftType) - size.Width) / 2;
            var feetX = (carLeft + place.X + RiderFrameWidth / 2) * WorldMap.ArtPixel;
            var feetY = (size.Height - place.Y - RiderFrameHeight) * WorldMap.ArtPixel;
            return (feetX - FeetRightOfColumn, feetY - FeetAboveFloor);
        }

        /// <summary>
        /// The marked people of a fill: the ids of the followed people and the requesters, sorted,
        /// with their mark bits. The records come in id order, so Next walks the list once per fill:
        /// one compare for most people. Read again only when a block's Version or the block itself
        /// changes (a few dozen ids at most), into arrays that grow by doubling. It also keeps the
        /// marks the newest records carry, so a copy of the last fill takes changed marks at once.
        /// </summary>
        internal sealed class PersonMarks
        {
            uint[] ids = new uint[32];
            uint[] bits = new uint[32];
            uint[] appliedIds = new uint[32];
            uint[] appliedBits = new uint[32];
            int appliedCount;
            int cursor;
            FollowedBlock? followedSeen;
            RequestersBlock? requestersSeen;
            int followedVersion;
            int requestersVersion;

            /// <summary>The marked people.</summary>
            public int Count { get; private set; }

            public void Read(FollowedBlock? followed, RequestersBlock? requesters)
            {
                if (ReferenceEquals(followed, followedSeen) && ReferenceEquals(requesters, requestersSeen)
                    && (followed == null || followed.Version == followedVersion)
                    && (requesters == null || requesters.Version == requestersVersion))
                {
                    return;
                }
                followedSeen = followed;
                requestersSeen = requesters;
                followedVersion = followed?.Version ?? 0;
                requestersVersion = requesters?.Version ?? 0;
                Count = 0;
                if (followed != null)
                {
                    foreach (var entry in followed.People) Add(entry.Id, PersonRecord.FollowedBit);
                }
                if (requesters != null)
                {
                    foreach (var id in requesters.PersonIds) Add(id, PersonRecord.RequesterBit);
                }
            }

            /// <summary>True when the marks are the ones last put on records (Applied or Restamp).</summary>
            public bool SameAsApplied()
            {
                if (Count != appliedCount) return false;
                for (var index = 0; index < Count; index++)
                {
                    if (ids[index] != appliedIds[index] || bits[index] != appliedBits[index]) return false;
                }
                return true;
            }

            /// <summary>Notes the marks as the ones the newest records carry.</summary>
            public void Applied()
            {
                if (appliedIds.Length < Count)
                {
                    appliedIds = new uint[ids.Length];
                    appliedBits = new uint[ids.Length];
                }
                Array.Copy(ids, appliedIds, Count);
                Array.Copy(bits, appliedBits, Count);
                appliedCount = Count;
            }

            /// <summary>Puts the marks on records copied from an earlier fill (in id order), replacing theirs.</summary>
            public void Restamp(PersonRecord[] people, int count)
            {
                const uint all = PersonRecord.FollowedBit | PersonRecord.RequesterBit;
                Rewind();
                for (var index = 0; index < count; index++)
                {
                    people[index].bits = (people[index].bits & ~all) | (people[index].id >= NextId ? Next(people[index].id) : 0u);
                }
                Applied();
            }

            /// <summary>Back to the first marked person, before a fill's records.</summary>
            public void Rewind() => cursor = 0;

            /// <summary>The smallest marked id not passed yet, or uint.MaxValue past the last one; people below it carry no mark.</summary>
            public uint NextId => cursor < Count ? ids[cursor] : uint.MaxValue;

            /// <summary>The mark bits of person `id`; ids must come in increasing order after Rewind.</summary>
            public uint Next(uint id)
            {
                while (cursor < Count && ids[cursor] < id) cursor++;
                return cursor < Count && ids[cursor] == id ? bits[cursor] : 0u;
            }

            /// <summary>Puts the id in its sorted place, or adds the bit to an id already there.</summary>
            void Add(string? personId, int bit)
            {
                if (!Ui.PersonPlace.TryNumber(personId, out var id)) return;
                var at = Count;
                while (at > 0 && ids[at - 1] > id) at--;
                if (at > 0 && ids[at - 1] == id)
                {
                    bits[at - 1] |= (uint)bit;
                    return;
                }
                if (Count == ids.Length)
                {
                    Array.Resize(ref ids, Count * 2);
                    Array.Resize(ref bits, Count * 2);
                }
                Array.Copy(ids, at, ids, at + 1, Count - at);
                Array.Copy(bits, at, bits, at + 1, Count - at);
                ids[at] = id;
                bits[at] = (uint)bit;
                Count++;
            }
        }

        /// <summary>Lookups built from the layout, rebuilt only when the layout's arrays change.</summary>
        sealed class Scratch
        {
            public readonly PersonMarks Marks = new PersonMarks();
            public readonly PeopleViewBuffers Buffers = new PeopleViewBuffers();
            public readonly List<DrawnPerson> Drawn = new List<DrawnPerson>();
            public readonly List<CarView> Cars = new List<CarView>();
            /// <summary>Stairs and escalators by the dense index of their lower level.</summary>
            public Dictionary<int, FlightSpan[]> Spans = new Dictionary<int, FlightSpan[]>();
            /// <summary>Units by the dense index of their own level, packed as the inside span.</summary>
            readonly List<uint>[] unitsByIndex = new List<uint>[LayoutSnapshot.LevelCount];
            /// <summary>
            /// The look index each slot had in the last fill, with the person number and the kind,
            /// carrying and uniform it was for. Valid while the slot's stamp is lookStamp, which
            /// moves on when the look table or its generation changes.
            /// </summary>
            double[] lookIds = new double[0];
            int[] lookKeys = new int[0];
            int[] lookIndices = new int[0];
            int[] lookStamps = new int[0];
            int lookStamp = 1;
            LookTable? looksSeen;
            int lookGenerationSeen;
            TransportVisual[]? transportsSeen;
            UnitVisual[]? unitsSeen;

            public Scratch()
            {
                for (var index = 0; index < unitsByIndex.Length; index++) unitsByIndex[index] = new List<uint>();
            }

            public void Prepare(LayoutSnapshot layout, LookTable looks, int poolSize)
            {
                // The rows are a new array on every layout build, which is when the grid changes.
                Buffers.UseCellMap(layout.Rows);
                if (!ReferenceEquals(looks, looksSeen) || looks.Generation != lookGenerationSeen)
                {
                    looksSeen = looks;
                    lookGenerationSeen = looks.Generation;
                    lookStamp++;
                }
                if (lookIds.Length < poolSize)
                {
                    var size = Math.Max(FirstCapacity, lookIds.Length);
                    while (size < poolSize) size *= 2;
                    lookIds = new double[size];
                    lookKeys = new int[size];
                    lookIndices = new int[size];
                    lookStamps = new int[size];
                }
                if (!ReferenceEquals(layout.Transports, transportsSeen))
                {
                    transportsSeen = layout.Transports;
                    Spans = SpansOf(layout.Transports);
                }
                if (!ReferenceEquals(layout.Units, unitsSeen))
                {
                    unitsSeen = layout.Units;
                    foreach (var list in unitsByIndex) list.Clear();
                    foreach (var unit in layout.Units)
                    {
                        var index = WorldMap.LevelIndex(unit.Level);
                        if (index < 0 || index >= unitsByIndex.Length) continue;
                        unitsByIndex[index].Add((uint)unit.X | ((uint)Math.Min(unit.Width, 255) << PersonRecord.UnitWidthShift));
                    }
                }
            }

            /// <summary>
            /// looks.IndexOf for the person, read from the slot's last answer when nothing it depends
            /// on changed. A hit does not call IndexOf, so LookTable.FallbackCount counts look changes.
            /// </summary>
            public int LookOf(in DrawnPerson person, LookTable looks, double kindIndex)
            {
                var slot = person.Slot;
                var key = (int)kindIndex * 4 + (person.Carrying ? 2 : 0) + (person.Uniform ? 1 : 0);
                if (lookStamps[slot] == lookStamp && lookIds[slot] == person.Id && lookKeys[slot] == key) return lookIndices[slot];
                var index = looks.IndexOf(person.Id, person.Kind, person.Carrying, person.Uniform);
                lookStamps[slot] = lookStamp;
                lookIds[slot] = person.Id;
                lookKeys[slot] = key;
                lookIndices[slot] = index;
                return index;
            }

            /// <summary>
            /// The first unit on the level whose columns hold the person, with a column of slack on
            /// each side, as `unitAt` in peopleLayer.ts: units are found on their own level only,
            /// like the web's units by level. 0 when none does.
            /// </summary>
            public uint UnitSpanAt(int level, int x)
            {
                var index = WorldMap.LevelIndex(level);
                if (index < 0 || index >= unitsByIndex.Length) return 0;
                foreach (var packed in unitsByIndex[index])
                {
                    var from = (int)(packed & 0xffff);
                    var width = (int)(packed >> PersonRecord.UnitWidthShift);
                    if (x >= from - 1 && x < from + width + 1) return packed;
                }
                return 0;
            }

            static Dictionary<int, FlightSpan[]> SpansOf(TransportVisual[] transports)
            {
                var lists = new Dictionary<int, List<FlightSpan>>();
                foreach (var transport in transports)
                {
                    var escalator = transport.Type == 1;
                    var width = (int)Balance.UnitCatalog[escalator ? "escalator" : "stairs"].Width;
                    var lowerIndex = WorldMap.LevelIndex(transport.Level);
                    if (!lists.TryGetValue(lowerIndex, out var list)) lists[lowerIndex] = list = new List<FlightSpan>();
                    list.Add(new FlightSpan(transport.X, width, lowerIndex, escalator));
                }
                var spans = new Dictionary<int, FlightSpan[]>(lists.Count);
                foreach (var pair in lists) spans[pair.Key] = pair.Value.ToArray();
                return spans;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The hooks and the system of hotel bookings, parties and stays (TS `HotelGuestSystems`).</summary>
    public sealed class HotelGuestSystems
    {
        public HotelGuestSystems(ScheduledHook planHook, ScheduledHook nightHook, ScheduledHook bookingHook, ScheduledHook giveUpHook, SimulationSystem system)
        {
            PlanHook = planHook;
            NightHook = nightHook;
            BookingHook = bookingHook;
            GiveUpHook = giveUpHook;
            System = system;
        }

        public ScheduledHook PlanHook { get; }
        public ScheduledHook NightHook { get; }
        public ScheduledHook BookingHook { get; }
        public ScheduledHook GiveUpHook { get; }
        /// <summary>Late booking rolls, party arrivals and every guest's day.</summary>
        public SimulationSystem System { get; }
    }

    /// <summary>Port of hotel-guests.ts: bookings, parties and the days of a stay (people spec 8).</summary>
    public static class HotelGuests
    {
        private static readonly SleepWindows BedWindows = new SleepWindows(PeopleSchedules.HotelBed, PeopleSchedules.HotelBed);
        private static readonly SleepWindows WakeWindows = new SleepWindows(PeopleSchedules.HotelWake, PeopleSchedules.HotelWake);

        private static readonly RoutineRoutes Routes = (_, from, to, context) => Trek.PlannedTripSteps(context, from, to);

        private static bool IsRoom(Unit? unit) => unit != null && unit.Hotel != null && Balance.HotelPartySize.ContainsKey(unit.Type);

        /// <summary>Shared by every tower; read-only, so no caller can add to it.</summary>
        private static readonly IReadOnlyList<Unit> NoRooms = Array.Empty<Unit>();

        /// <summary>
        /// Runs on most steps, so it walks the units without building a list unless a room matches.
        /// Callers index it rather than use foreach, which would box an enumerator on every call.
        /// </summary>
        private static IReadOnlyList<Unit> RoomsById(TowerState state, Func<Unit, bool>? keep = null)
        {
            List<Unit>? rooms = null;
            foreach (var unit in state.Units.Values)
            {
                if (!IsRoom(unit) || (keep != null && !keep(unit))) continue;
                rooms ??= new List<Unit>();
                rooms.Add(unit);
            }
            if (rooms == null) return NoRooms;
            JsArray.StableSort(rooms, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return rooms;
        }

        private static Unit? RoomOf(TowerState state, double roomNumber)
        {
            if (roomNumber == People.NoHomeUnit) return null;
            var unit = state.Units.TryGetValue("u" + JsNumber.ToJsString(roomNumber), out var found) ? found : null;
            return IsRoom(unit) ? unit : null;
        }

        private static double DayStartOf(double step) => step - (step % Clock.StepsPerDay);

        private static double MinuteOfDay(double step) => Math.Floor((step % Clock.StepsPerDay) / Calendar.StepsPerMinute);

        /// <summary>The first whole minute of the day at or after `step`.</summary>
        private static double MinuteAtOrAfter(double step) => Math.Ceiling((step % Clock.StepsPerDay) / Calendar.StepsPerMinute);

        private static double StepOfSlot(double dayStart, double slotValue) => dayStart + (slotValue - 1) * Calendar.StepsPerMinute;

        private static double WindowSlot(TowerState state, IReadOnlyList<WindowPart> parts) => TimeWindows.DrawMinuteFromWindow(state.Rng, parts) + 1;

        /// <summary>A room takes a booking only when it is clean, with no stay and no booking (people spec 8.1).</summary>
        private static bool CanTakeBooking(Unit room)
        {
            var hotel = room.Hotel!;
            return hotel.State == "clean" && hotel.StayEndStep == null && hotel.ArrivalStep == null;
        }

        /// <summary>People spec 8.1: a 12:00 booking draws from the noon window, a later one after a 30 minute delay.</summary>
        private static double? DrawArrivalStep(TowerState state, bool atNoon)
        {
            var dayStart = DayStartOf(state.Step);
            if (atNoon) return dayStart + TimeWindows.DrawMinuteFromWindow(state.Rng, PeopleSchedules.HotelNoonArrival) * Calendar.StepsPerMinute;
            var first = JsMath.Max(
                MinuteAtOrAfter(state.Step) + PeopleSchedules.HotelLateArrivalDelayMinutes,
                PeopleSchedules.HotelFirstArrivalMinute);
            if (first >= PeopleSchedules.HotelLastArrivalMinute) return null;
            return dayStart + Rng.NextInt(state.Rng, first, PeopleSchedules.HotelLastArrivalMinute - 1) * Calendar.StepsPerMinute;
        }

        private static void ClearRollDue(TowerState state, Unit room)
        {
            if (!room.Hotel!.RollDue) return;
            room.Hotel.RollDue = false;
        }

        private static void RollForBooking(TowerState state, Unit room, bool atNoon)
        {
            room.Hotel!.RollDue = false;
            if (!Hotel.RollBooking(state.Rng, room, Reputation.ReputationDemandFactor(state, room.Type))) return;
            room.Hotel.ArrivalStep = DrawArrivalStep(state, atNoon);
        }

        /// <summary>People spec 8.1: at 12:00 every room that can take a booking rolls once, in unit id order.</summary>
        private static void RollNoonBookings(StepContext context)
        {
            var rooms = RoomsById(context.State);
            for (var index = 0; index < rooms.Count; index++)
            {
                var room = rooms[index];
                if (CanTakeBooking(room)) RollForBooking(context.State, room, true);
                else ClearRollDue(context.State, room);
            }
        }

        /// <summary>
        /// A room that became clean rolls at that step between 12:00 and 21:00. Outside those hours it
        /// keeps the flag, and the next 12:00 roll takes it with the other rooms.
        /// </summary>
        private static void RollFreshlyCleanRooms(TowerState state)
        {
            var minute = MinuteOfDay(state.Step);
            if (minute < PeopleSchedules.HotelBookingRollMinute || minute >= PeopleSchedules.HotelLateRollBeforeMinute) return;
            var due = RoomsById(state, room => room.Hotel!.RollDue);
            for (var index = 0; index < due.Count; index++)
            {
                var room = due[index];
                if (CanTakeBooking(room)) RollForBooking(state, room, false);
                else ClearRollDue(state, room);
            }
        }

        private static GuestRoutine Routine(string phase, double venue, double[] slots) =>
            new GuestRoutine { Phase = phase, Venue = venue, Slots = slots };

        /// <summary>TS `{ ...routine, phase }`.</summary>
        private static GuestRoutine WithPhase(GuestRoutine routine, string phase) => Routine(phase, routine.Venue, routine.Slots);

        private static void Save(TowerState state, int slot, GuestRoutine routine, double dueStep)
        {
            state.People.Trip[slot] = HotelGuestTrip.EncodeGuestRoutine(routine);
            state.People.DueStep[slot] = dueStep;
        }

        private static void StandAt(TowerState state, int slot, TrekPlace place)
        {
            state.People.Level[slot] = place.Level;
            state.People.Column[slot] = place.Column;
        }

        private static TrekPlace PlaceOf((double Level, double Column) place) => new TrekPlace(place.Level, place.Column);

        private static TrekPlace UnitPlace(Unit unit) => OfficeRoutine.UnitTrekPlace(unit);

        /// <summary>People spec 3: the VIP never takes the subway (spec 9).</summary>
        private static CustomerEntrance DrawGuestEntrance(TowerState state, double personId)
        {
            var vip = HotelGuestTrip.IsVip(state.People, People.SlotOfPerson(state.People, personId));
            return OutsideEntrances.DrawEntrance(state, vip ? null : OutsideEntrances.SubwayStation(state));
        }

        /// <summary>The whole party appears at one entrance and walks to the room (people spec 8.1).</summary>
        private static void SendParty(StepContext context, Unit room)
        {
            var state = context.State;
            var entrance = OutsideEntrances.DrawEntrance(state, OutsideEntrances.SubwayStation(state));
            if (OutsideEntrances.EntranceDoor(state, entrance) == null) return;
            var partySize = Balance.HotelPartySize[room.Type];
            for (var index = 0; index < partySize; index++) SendGuest(context, room, "hotelGuest", entrance);
        }

        /// <summary>People spec 9: the VIP comes alone through the street entrance and never parks.</summary>
        private static void SendVip(StepContext context, Unit room)
        {
            var state = context.State;
            var entrance = OutsideEntrances.StreetEntrance(state);
            var visit = state.VipVisit;
            if (OutsideEntrances.EntranceDoor(state, entrance) == null || visit == null) return;
            visit.PersonId = SendGuest(context, room, "vip", entrance);
        }

        private static double SendGuest(StepContext context, Unit room, string kind, CustomerEntrance entrance)
        {
            var state = context.State;
            var start = OutsideEntrances.EntranceStart(state, entrance)!.Value;
            var personId = People.AddPerson(state, new NewPerson
            {
                Kind = kind,
                HomeUnit = Units.UnitNumber(room.Id),
                Level = start.Level,
                Column = start.Column,
            });
            var slot = People.SlotOfPerson(state.People, personId);
            var routine = Routine("arriving", 0, new[] { HotelGuestTrip.NoSlot, HotelGuestTrip.NoSlot, HotelGuestTrip.NoSlot });
            Save(state, slot, routine, People.NothingDue);
            var guest = new Guest(context, slot, room, routine);
            if (!WalkIn(guest, "arriving", entrance))
            {
                Save(state, slot, WithPhase(routine, "arrivalRetry"), state.Step + PeopleSchedules.RouteRetrySteps);
            }
            return personId;
        }

        private static void SendDueParties(StepContext context)
        {
            var state = context.State;
            if (state.Step % Calendar.StepsPerMinute != 0) return;
            var arriving = RoomsById(state, room => room.Hotel!.ArrivalStep == state.Step);
            for (var index = 0; index < arriving.Count; index++)
            {
                var room = arriving[index];
                if (!CanTakeArrival(room)) continue;
                if (Vip.IsVipBooking(state, room.Id)) SendVip(context, room);
                else SendParty(context, room);
            }
        }

        private static bool CanTakeArrival(Unit room) => room.Hotel!.State == "clean" && room.Hotel.StayEndStep == null;

        private static void RemoveParty(TowerState state, Unit room)
        {
            room.Hotel!.ArrivalStep = null;
            foreach (var personId in HotelGuestTrip.GuestsOfRoom(state.People, Units.UnitNumber(room.Id)))
            {
                People.RemovePerson(state, personId);
            }
        }

        /// <summary>People spec 8.1: a booked party with nobody in the room at 23:00 leaves without paying.</summary>
        private static void GiveUpLateParties(StepContext context)
        {
            var booked = RoomsById(context.State, room => room.Hotel!.ArrivalStep != null);
            for (var index = 0; index < booked.Count; index++)
            {
                var room = booked[index];
                if (room.Hotel!.StayEndStep == null) RemoveParty(context.State, room);
            }
        }

        /// <summary>The pending intention with the earliest time, or null when the day's plan is used up.</summary>
        private static (int Index, double SlotValue)? NextIntention(double[] slots)
        {
            (int Index, double SlotValue)? best = null;
            for (var index = 0; index < slots.Length; index++)
            {
                var slotValue = slots[index];
                if (slotValue == HotelGuestTrip.NoSlot) continue;
                if (best == null || slotValue < best.Value.SlotValue) best = (index, slotValue);
            }
            return best;
        }

        private static double[] WithSlot(double[] slots, int index, double value)
        {
            var next = new[] { slots[0], slots[1], slots[2] };
            next[index] = value;
            return next;
        }

        /// <summary>
        /// The guest is in the room with nothing running. Intentions whose time passed while they were
        /// away are skipped (people spec 8.2); then they wait for the next one. With none left, or when
        /// `bedFirst` is set, they wait for a bed time drawn now, no sooner than `bedAfter` steps from now.
        /// </summary>
        private static void SettleInRoom(TowerState state, int slot, Unit room, GuestRoutine routine, bool bedFirst = false, double bedAfter = 0)
        {
            StandAt(state, slot, UnitPlace(room));
            var dayStart = DayStartOf(state.Step);
            var slots = routine.Slots;
            var next = NextIntention(slots);
            while (next != null && StepOfSlot(dayStart, next.Value.SlotValue) < state.Step)
            {
                slots = WithSlot(slots, next.Value.Index, HotelGuestTrip.NoSlot);
                next = NextIntention(slots);
            }
            var dueStep = next != null && !bedFirst
                ? StepOfSlot(dayStart, next.Value.SlotValue)
                : Sleep.DrawBedStep(state, state.Step + bedAfter, BedWindows);
            Save(state, slot, Routine("room", 0, slots), dueStep);
        }

        /// <summary>Files again the trips of the party that ended at the check-in step; check-in cleared the ledger.</summary>
        private static void FileArrivalTrips(TowerState state, Unit room)
        {
            foreach (var personId in HotelGuestTrip.GuestsOfRoom(state.People, Units.UnitNumber(room.Id)))
            {
                var slot = People.SlotOfPerson(state.People, personId);
                var stress = TripLedger.StressOfTripEndedNow(state, slot);
                if (stress != null) UnitEvaluation.FileUnitTrip(state, room, state.Step, stress.Value);
            }
        }

        /// <summary>
        /// People spec 8.2: on the check-in day each guest goes out once with 40% chance. The VIP always
        /// plans the restaurant (people spec 9).
        /// </summary>
        private static void DrawCheckInOutings(TowerState state, Unit room)
        {
            var first = MinuteAtOrAfter(state.Step) + PeopleSchedules.HotelCheckInOutingDelayMinutes;
            if (first >= PeopleSchedules.HotelOutingEndMinute) return;
            foreach (var personId in HotelGuestTrip.GuestsOfRoom(state.People, Units.UnitNumber(room.Id)))
            {
                var slot = People.SlotOfPerson(state.People, personId);
                var routine = HotelGuestTrip.GuestRoutineAt(state.People, slot);
                if (routine == null) continue;
                if (!HotelGuestTrip.IsVip(state.People, slot) && !Rng.Chance(state.Rng, PeopleSchedules.HotelCheckInOutingChance)) continue;
                var minute = Rng.NextInt(state.Rng, first, PeopleSchedules.HotelOutingEndMinute - 1);
                var slots = WithSlot(routine.Slots, HotelGuestTrip.OutingSlot, minute + 1);
                state.People.Trip[slot] = HotelGuestTrip.EncodeGuestRoutine(Routine(routine.Phase, routine.Venue, slots));
            }
        }

        /// <summary>Check-in happens when the first guest of the party reaches the room (economy 5.2).</summary>
        private static void ArriveAtRoom(StepContext context, int slot, Unit arrivedAt)
        {
            var state = context.State;
            var personId = state.People.Id[slot];
            if (arrivedAt.Hotel!.ArrivalStep != null && arrivedAt.Hotel.State == "clean")
            {
                double? nights = HotelGuestTrip.IsVip(state.People, slot) ? Balance.VipNights : (double?)null;
                if (!Hotel.CheckIn(context, arrivedAt.Id, nights).CheckedIn)
                {
                    RemoveParty(state, arrivedAt);
                    return;
                }
                FileArrivalTrips(state, arrivedAt);
                DrawCheckInOutings(state, arrivedAt);
            }
            var room = state.Units[arrivedAt.Id];
            if (room.Hotel!.StayEndStep == null)
            {
                People.RemovePerson(state, personId);
                return;
            }
            SettleInRoom(state, slot, room, HotelGuestTrip.GuestRoutineAt(state.People, slot)!,
                bedAfter: PeopleSchedules.HotelBedAfterArrivalMinutes * Calendar.StepsPerMinute);
        }

        private sealed class Guest
        {
            public Guest(StepContext context, int slot, Unit room, GuestRoutine routine)
            {
                Context = context;
                Slot = slot;
                Room = room;
                Routine = routine;
            }

            public StepContext Context { get; }
            public TowerState State => Context.State;
            public int Slot { get; }
            public Unit Room { get; }
            public GuestRoutine Routine { get; }
        }

        private static bool Travel(Guest guest, string phase, TrekPlace from, TrekPlace to, double? outTo = null)
        {
            var state = guest.State;
            StandAt(state, guest.Slot, from);
            Save(state, guest.Slot, WithPhase(guest.Routine, phase), People.NothingDue);
            if (Trek.StartTrek(guest.Context, guest.Slot, to, outTo)) return true;
            state.People.Trip[guest.Slot] = HotelGuestTrip.EncodeGuestRoutine(guest.Routine);
            return false;
        }

        private static bool TravelFrom(Guest guest, string phase, CustomerEntrance entrance)
        {
            var start = OutsideEntrances.EntranceStart(guest.State, entrance);
            return start != null && Travel(guest, phase, PlaceOf(start.Value), UnitPlace(guest.Room));
        }

        /// <summary>A guest with a vehicle and a free space gets out of the car and walks to the room (people spec 17.2).</summary>
        private static bool DriveIn(Guest guest, string phase)
        {
            var car = Parking.ParkOnArrival(guest.Context, guest.Slot);
            if (car == null) return false;
            if (Travel(guest, phase, car.Value, UnitPlace(guest.Room))) return true;
            Parking.Unpark(guest.State, guest.State.People.Id[guest.Slot]);
            return false;
        }

        /// <summary>
        /// Walks in from the entrance to the room, or from the car for a guest who drives in; with no
        /// route from the subway, from the street at once.
        /// </summary>
        private static bool WalkIn(Guest guest, string phase, CustomerEntrance entrance)
        {
            if (DriveIn(guest, phase)) return true;
            if (TravelFrom(guest, phase, entrance)) return true;
            return entrance.Kind == "subway" && TravelFrom(guest, phase, OutsideEntrances.StreetEntrance(guest.State));
        }

        private static bool TravelTo(Guest guest, string phase, TrekPlace from, CustomerEntrance entrance)
        {
            var door = OutsideEntrances.EntranceDoor(guest.State, entrance);
            return door != null && Travel(guest, phase, from, PlaceOf(door.Value), OutsideEntrances.EntranceStreetColumn(entrance));
        }

        /// <summary>
        /// Walks out to the guest's parked vehicle, or to a drawn entrance; with no route to the subway,
        /// to the street at once.
        /// </summary>
        private static bool WalkOut(Guest guest, string phase, TrekPlace from)
        {
            var state = guest.State;
            var car = Parking.ParkedPlace(state, guest.Slot);
            if (car != null && Travel(guest, phase, from, car.Value)) return true;
            var entrance = DrawGuestEntrance(state, state.People.Id[guest.Slot]);
            if (TravelTo(guest, phase, from, entrance)) return true;
            return entrance.Kind == "subway" && TravelTo(guest, phase, from, OutsideEntrances.StreetEntrance(state));
        }

        private static void Settle(Guest guest) => SettleInRoom(guest.State, guest.Slot, guest.Room, guest.Routine);

        private static void RetryLater(Guest guest, string phase) =>
            Save(guest.State, guest.Slot, WithPhase(guest.Routine, phase), guest.State.Step + PeopleSchedules.RouteRetrySteps);

        private static bool IsCheckOutDay(Guest guest)
        {
            var stayEnd = guest.Room.Hotel!.StayEndStep;
            return stayEnd != null && DayStartOf(stayEnd.Value) == DayStartOf(guest.State.Step);
        }

        /// <summary>Leaving the hotel at the end of the stay is required, so with no route it is tried again.</summary>
        private static void StartDeparture(Guest guest)
        {
            if (WalkOut(guest, "leaving", CurrentPlace(guest))) return;
            RetryLater(guest, "leaveRetry");
        }

        private static TrekPlace CurrentPlace(Guest guest)
        {
            var pool = guest.State.People;
            return new TrekPlace(pool.Level[guest.Slot], pool.Column[guest.Slot]);
        }

        /// <summary>A guest who cannot get out for the day stays in and skips the return as well.</summary>
        private static void StartDayOut(Guest guest)
        {
            if (WalkOut(guest, "toExit", UnitPlace(guest.Room))) return;
            guest.Routine.Slots = WithSlot(guest.Routine.Slots, HotelGuestTrip.ReturnSlot, HotelGuestTrip.NoSlot);
            Settle(guest);
        }

        /// <summary>The way back to the room is required, so with no route it is tried again later.</summary>
        private static void StartReturn(Guest guest)
        {
            var entrance = DrawGuestEntrance(guest.State, guest.State.People.Id[guest.Slot]);
            if (WalkIn(guest, "toRoom", entrance)) return;
            RetryLater(guest, "outside");
        }

        private static void FinishExit(Guest guest)
        {
            Parking.Unpark(guest.State, guest.State.People.Id[guest.Slot]);
            var returnSlot = guest.Routine.Slots[HotelGuestTrip.ReturnSlot];
            guest.Routine.Slots = WithSlot(guest.Routine.Slots, HotelGuestTrip.ReturnSlot, HotelGuestTrip.NoSlot);
            var dueStep = returnSlot == HotelGuestTrip.NoSlot
                ? People.NothingDue
                : JsMath.Max(StepOfSlot(DayStartOf(guest.State.Step), returnSlot), guest.State.Step);
            Save(guest.State, guest.Slot, WithPhase(guest.Routine, "outside"), dueStep);
        }

        private static string DrawOutingType(TowerState state)
        {
            var venues = PeopleSchedules.HotelOutingVenues;
            double total = 0;
            foreach (var venue in venues) total += venue.Weight;
            var roll = Rng.NextInt(state.Rng, 1, total);
            foreach (var venue in venues)
            {
                roll -= venue.Weight;
                if (roll <= 0) return venue.Type;
            }
            return venues[venues.Length - 1].Type;
        }

        /// <summary>People spec 5: the drawn type first, then the other types by weight while it has no candidate.</summary>
        private static string? OutingTypeWithCandidates(TowerState state)
        {
            var drawn = DrawOutingType(state);
            var order = new List<string> { drawn };
            foreach (var venue in PeopleSchedules.HotelOutingVenues)
            {
                if (venue.Type != drawn) order.Add(venue.Type);
            }
            foreach (var type in order)
            {
                if (ResidentRoutine.HasVenueCandidate(state, type)) return type;
            }
            return null;
        }

        /// <summary>The VIP only dines, and only when a restaurant has a route (people spec 9).</summary>
        private static string? OutingTypeOf(Guest guest)
        {
            if (!HotelGuestTrip.IsVip(guest.State.People, guest.Slot)) return OutingTypeWithCandidates(guest.State);
            return ResidentRoutine.HasVenueCandidate(guest.State, "restaurant") ? "restaurant" : null;
        }

        private static void StartOuting(Guest guest)
        {
            var type = OutingTypeOf(guest);
            var from = UnitPlace(guest.Room);
            var choice = type != null ? ResidentRoutine.ChooseVenue(guest.Context, Routes, from, type) : null;
            if (choice == null)
            {
                Settle(guest);
                return;
            }
            guest.Routine.Venue = Units.UnitNumber(choice.Unit.Id);
            if (!Travel(guest, "toVenue", from, UnitPlace(choice.Unit)))
            {
                guest.Routine.Venue = 0;
                Settle(guest);
            }
        }

        /// <summary>A guest in the room is due for their next intention, or else for bed.</summary>
        private static bool IntentionIsDue(Guest guest)
        {
            var next = NextIntention(guest.Routine.Slots);
            return next != null && StepOfSlot(DayStartOf(guest.State.Step), next.Value.SlotValue) == guest.State.Step;
        }

        private static void GoToSleep(Guest guest)
        {
            var state = guest.State;
            var wake = Sleep.DrawWakeStep(state, state.Step, WakeWindows);
            Save(state, guest.Slot, Routine("sleeping", 0, guest.Routine.Slots), wake);
        }

        /// <summary>Nothing of the day's plan starts before the guest has been up for a while.</summary>
        private static void WakeUp(Guest guest)
        {
            var state = guest.State;
            var dayStart = DayStartOf(state.Step);
            var ready = state.Step + Sleep.DrawWakeDelay(state);
            var readyMinute = Math.Floor((ready - dayStart) / Calendar.StepsPerMinute) + 1;
            var slots = new double[3];
            for (var index = 0; index < 3; index++)
            {
                var slotValue = guest.Routine.Slots[index];
                slots[index] = slotValue != HotelGuestTrip.NoSlot && StepOfSlot(dayStart, slotValue) < ready ? readyMinute : slotValue;
            }
            guest.Routine.Slots = slots;
            Settle(guest);
        }

        private static void StartIntention(Guest guest)
        {
            var next = NextIntention(guest.Routine.Slots);
            if (next == null)
            {
                Settle(guest);
                return;
            }
            guest.Routine.Slots = WithSlot(guest.Routine.Slots, next.Value.Index, HotelGuestTrip.NoSlot);
            if (next.Value.Index == HotelGuestTrip.LeaveSlot)
            {
                if (IsCheckOutDay(guest)) StartDeparture(guest);
                else StartDayOut(guest);
            }
            else if (next.Value.Index == HotelGuestTrip.OutingSlot)
            {
                StartOuting(guest);
            }
            else
            {
                Settle(guest);
            }
        }

        private static Unit? VenueOf(TowerState state, double venue) =>
            state.Units.TryGetValue("u" + JsNumber.ToJsString(venue), out var unit) ? unit : null;

        /// <summary>
        /// The way back to the room is required. With no route the guest waits where they stand, no longer
        /// inside any venue, and tries again later.
        /// </summary>
        private static void WalkBack(Guest guest, TrekPlace from)
        {
            guest.Routine.Venue = 0;
            if (!Travel(guest, "fromVenue", from, UnitPlace(guest.Room))) RetryLater(guest, "atVenue");
        }

        /// <summary>The guest reached the venue: go in if it is still open and has room, otherwise walk back.</summary>
        private static void ArriveAtVenue(Guest guest)
        {
            var state = guest.State;
            var routine = guest.Routine;
            var venue = VenueOf(state, routine.Venue);
            if (venue != null) UnitEvaluation.FileShopVisit(state, venue, state.People.Id[guest.Slot]);
            var type = venue?.Type;
            var minute = MinuteOfDay(state.Step);
            if (venue == null || string.IsNullOrEmpty(type) || !ResidentRoutine.IsVenueOpen(type!, minute, venue) || !ResidentRoutine.VenueHasRoom(state, venue, type!))
            {
                WalkBack(guest, venue != null ? UnitPlace(venue) : UnitPlace(guest.Room));
                return;
            }
            StandAt(state, guest.Slot, UnitPlace(venue));
            Venues.CountVenueVisit(state, venue, TripLedger.StressOfTripEndedNow(state, guest.Slot), "hotel-guest");
            var stayEnds = state.Step + PeopleSchedules.VenueVisitMinutes[type!] * Calendar.StepsPerMinute;
            Save(state, guest.Slot, WithPhase(routine, "atVenue"), stayEnds);
        }

        private static void Advance(Guest guest)
        {
            var routine = guest.Routine;
            switch (routine.Phase)
            {
                case "arriving":
                    ArriveAtRoom(guest.Context, guest.Slot, guest.Room);
                    break;
                case "arrivalRetry":
                    if (!Travel(guest, "arriving", CurrentPlace(guest), UnitPlace(guest.Room))) RetryLater(guest, "arrivalRetry");
                    break;
                case "room":
                    if (IntentionIsDue(guest)) StartIntention(guest);
                    else GoToSleep(guest);
                    break;
                case "sleeping":
                    WakeUp(guest);
                    break;
                case "toExit":
                    FinishExit(guest);
                    break;
                case "outside":
                    StartReturn(guest);
                    break;
                case "toRoom":
                case "fromVenue":
                    Settle(guest);
                    break;
                case "toVenue":
                    ArriveAtVenue(guest);
                    break;
                case "atVenue":
                    WalkBack(guest, CurrentPlace(guest));
                    break;
                case "leaveRetry":
                    StartDeparture(guest);
                    break;
            }
        }

        private static bool IsAtEntrance(TowerState state, int slot)
        {
            var pool = state.People;
            // Walking out ends at the map edge, past the lobby door.
            var places = new (double Level, double Column)?[]
            {
                OfficeRoutine.EntrancePlace(state, false),
                OfficeRoutine.EntrancePlace(state, true),
                Street.StreetPlace(false),
                Street.StreetPlace(true),
            };
            foreach (var place in places)
            {
                if (place != null && place.Value.Level == pool.Level[slot] && place.Value.Column == pool.Column[slot]) return true;
            }
            return false;
        }

        /// <summary>The guest reached an entrance on the way out. The VIP's visit is judged before they go.</summary>
        private static void LeaveTower(StepContext context, int slot)
        {
            var state = context.State;
            var personId = state.People.Id[slot];
            if (HotelGuestTrip.IsVip(state.People, slot)) Vip.VipLeftTower(context, personId, IsAtEntrance(state, slot));
            People.RemovePerson(state, personId);
        }

        private static void RunGuest(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            if (!HotelGuestTrip.IsHotelGuest(pool, slot)) return;
            var personId = pool.Id[slot];
            while (slot < pool.Id.Count && pool.Id[slot] == personId && pool.DueStep[slot] == state.Step)
            {
                var routine = HotelGuestTrip.DecodeGuestRoutine(pool.Trip[slot]);
                var room = RoomOf(state, pool.HomeUnit[slot]);
                if (routine?.Phase == "leaving")
                {
                    LeaveTower(context, slot);
                    return;
                }
                if (routine == null || room == null)
                {
                    People.RemovePerson(state, personId);
                    return;
                }
                Advance(new Guest(context, slot, room, routine));
            }
        }

        /// <summary>
        /// The leave slot of a check-out day: the VIP draws from its own window; everyone else leaves a few
        /// minutes before the check-out time the stay drew at check-in, so the room is freed as they go.
        /// </summary>
        private static double CheckOutLeaveSlot(TowerState state, bool vip, double stayEnd)
        {
            if (vip) return WindowSlot(state, PeopleSchedules.VipLeave);
            return JsMath.Max(0, MinuteOfDay(stayEnd) - PeopleSchedules.HotelCheckOutLeaveBeforeMinutes) + 1;
        }

        private static double[] DrawDayPlan(TowerState state, bool checkOutDay, bool vip, double stayEnd)
        {
            if (checkOutDay) return new[] { CheckOutLeaveSlot(state, vip, stayEnd), HotelGuestTrip.NoSlot, HotelGuestTrip.NoSlot };
            var leave = HotelGuestTrip.NoSlot;
            var back = HotelGuestTrip.NoSlot;
            if (Rng.Chance(state.Rng, PeopleSchedules.HotelDayOutChance))
            {
                leave = WindowSlot(state, PeopleSchedules.HotelDayOutLeave);
                back = WindowSlot(state, PeopleSchedules.HotelDayOutReturn);
            }
            var outing = Rng.Chance(state.Rng, PeopleSchedules.HotelEveningOutingChance)
                ? WindowSlot(state, PeopleSchedules.HotelEveningOuting)
                : HotelGuestTrip.NoSlot;
            return new[] { leave, back, outing };
        }

        /// <summary>
        /// A guest in the room who is awake and waiting for bed time rather than for an intention: the due
        /// step is not the time of their next intention.
        /// </summary>
        private static double? BedTimeOf(PersonPool pool, int slot, double dayStart)
        {
            var routine = HotelGuestTrip.GuestRoutineAt(pool, slot);
            var due = pool.DueStep[slot];
            if (routine?.Phase != "room" || due == People.NothingDue) return null;
            var next = NextIntention(routine.Slots);
            return next != null && StepOfSlot(dayStart, next.Value.SlotValue) == due ? (double?)null : due;
        }

        /// <summary>
        /// People spec 1.3 and 8.2: at 00:00 each guest whose stay continues today draws a plan. A sleeper
        /// keeps sleeping and a guest waiting for bed time keeps that time; the plan starts after waking.
        /// </summary>
        private static void DrawPlans(StepContext context)
        {
            var state = context.State;
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!HotelGuestTrip.IsHotelGuest(pool, slot)) continue;
                var room = RoomOf(state, pool.HomeUnit[slot]);
                var stayEnd = room?.Hotel!.StayEndStep;
                if (room == null || stayEnd == null) continue;
                var sleeping = HotelGuestTrip.GuestRoutineAt(pool, slot)?.Phase == "sleeping";
                double? keptWake = sleeping ? pool.DueStep[slot] : (double?)null;
                var keptBed = sleeping ? null : BedTimeOf(pool, slot, state.Step - Clock.StepsPerDay);
                if (!sleeping && keptBed == null && Trek.IsOnTrek(pool, slot)) Trek.CancelTrek(context, slot);
                var checkOutDay = DayStartOf(stayEnd.Value) == DayStartOf(state.Step);
                var slots = DrawDayPlan(state, checkOutDay, HotelGuestTrip.IsVip(pool, slot), stayEnd.Value);
                if (keptWake != null)
                {
                    Save(state, slot, Routine("sleeping", 0, slots), keptWake.Value);
                    continue;
                }
                SettleInRoom(state, slot, room, Routine("room", 0, slots), bedFirst: true);
                if (keptBed != null) pool.DueStep[slot] = keptBed.Value;
            }
        }

        /// <summary>
        /// People spec 4.1: at 03:00 guests still on a trip go back to their room, and anyone whose stay
        /// has ended leaves the simulation.
        /// </summary>
        private static void SendGuestsToRooms(StepContext context)
        {
            var state = context.State;
            var pool = state.People;
            var leaving = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!HotelGuestTrip.IsHotelGuest(pool, slot)) continue;
                var room = RoomOf(state, pool.HomeUnit[slot]);
                var routine = HotelGuestTrip.GuestRoutineAt(pool, slot);
                if (room == null || room.Hotel!.StayEndStep == null || routine == null)
                {
                    leaving.Add(pool.Id[slot]);
                    continue;
                }
                if (routine.Phase == "room" || routine.Phase == "sleeping") continue;
                if (Trek.IsOnTrek(pool, slot)) Trek.CancelTrek(context, slot);
                SettleInRoom(state, slot, room, Routine(routine.Phase, 0, routine.Slots));
            }
            foreach (var personId in leaving) People.RemovePerson(state, personId);
        }

        /// <summary>Hotel bookings, parties and the days of a stay (people spec 8).</summary>
        public static HotelGuestSystems CreateHotelGuests()
        {
            var walk = People.CreatePeopleSystem(RunGuest);
            var giveUpHour = Math.Floor(PeopleSchedules.HotelGiveUpMinute / 60);
            return new HotelGuestSystems(
                new ScheduledHook("hotel-guest-plans", HookSchedule.EveryDay(0, 0), (context, _) => DrawPlans(context)),
                new ScheduledHook("hotel-guest-night", HookSchedule.EveryDay(3, 0), (context, _) => SendGuestsToRooms(context)),
                new ScheduledHook(
                    "hotel-booking-rolls",
                    HookSchedule.EveryDay(Math.Floor(PeopleSchedules.HotelBookingRollMinute / 60), PeopleSchedules.HotelBookingRollMinute % 60),
                    (context, _) => RollNoonBookings(context)),
                new ScheduledHook(
                    "hotel-party-give-up",
                    HookSchedule.EveryDay(giveUpHour, PeopleSchedules.HotelGiveUpMinute % 60),
                    (context, _) => GiveUpLateParties(context)),
                context =>
                {
                    RollFreshlyCleanRooms(context.State);
                    SendDueParties(context);
                    walk(context);
                });
        }
    }
}

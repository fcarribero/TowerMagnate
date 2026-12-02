using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The people who belong to a unit, by role (TS `UnitPeople`).</summary>
    public sealed class UnitPeopleData
    {
        /// <summary>Person ids of the people who live in a condo or stay in a hotel room.</summary>
        public List<string> Residents { get; } = new List<string>();
        /// <summary>Person ids of office workers and shop or venue staff who belong to the unit.</summary>
        public List<string> Workers { get; } = new List<string>();
    }

    /// <summary>Who works at a venue and who is inside it as a customer (TS `VenuePeople`).</summary>
    public sealed class VenuePeopleData
    {
        public List<string> Workers { get; } = new List<string>();
        /// <summary>Crew members inside the unit working right now.</summary>
        public double WorkersInside { get; set; }
        /// <summary>Everyone inside as a customer: outside customers, office diners, residents and guests.</summary>
        public List<string> Customers { get; } = new List<string>();
    }

    /// <summary>Port of venue-people.ts: the people of a unit, as `p123` ids in increasing order, for the client.</summary>
    public static class VenuePeople
    {
        private static double KindOf(string name) => Array.IndexOf(Shared.People.PersonKinds, name);

        private static readonly double OfficeWorker = KindOf("officeWorker");
        private static readonly double Resident = KindOf("resident");
        private static readonly double Child = KindOf("child");
        private static readonly double HotelGuest = KindOf("hotelGuest");
        private static readonly double Vip = KindOf("vip");
        private static readonly double Staff = KindOf("staff");
        private static readonly double WeddingGuest = KindOf("weddingGuest");

        private static double TripAt(PersonPool pool, int slot) => slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip;

        /// <summary>The people who belong to a unit, by role, as `p123` ids in increasing order.</summary>
        public static UnitPeopleData PeopleOfUnit(TowerState state, Unit unit)
        {
            var pool = state.People;
            var home = Units.UnitNumber(unit.Id);
            var people = new UnitPeopleData();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.HomeUnit[slot] != home) continue;
                var kind = pool.Kind[slot];
                var id = People.PersonEntityId(pool.Id[slot]);
                if (kind == OfficeWorker || kind == Staff) people.Workers.Add(id);
                else if (kind == Resident || kind == Child || kind == HotelGuest || kind == Vip) people.Residents.Add(id);
            }
            return people;
        }

        /// <summary>Who works at a fast food, restaurant or shop and who is inside it as a customer right now.</summary>
        public static VenuePeopleData VenuePeopleOf(TowerState state, Unit unit)
        {
            var pool = state.People;
            var venue = Units.UnitNumber(unit.Id);
            var people = new VenuePeopleData();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var id = People.PersonEntityId(pool.Id[slot]);
                if (pool.HomeUnit[slot] == venue && pool.Kind[slot] == Staff)
                {
                    people.Workers.Add(id);
                    if (VenueStaff.StaffRoutineAt(pool, slot)?.Phase == "working") people.WorkersInside += 1;
                    continue;
                }
                if (pool.HomeUnit[slot] == venue && VenueVisitors.CustomerTripAt(pool, slot)?.Phase == "atVenue")
                {
                    people.Customers.Add(id);
                }
                else if (HotelGuestTrip.IsGuestAtVenue(pool, slot, venue))
                {
                    people.Customers.Add(id);
                }
                else if (pool.Kind[slot] == OfficeWorker)
                {
                    var routine = OfficeRoutine.RoutineAt(pool, slot);
                    if (routine?.Phase == "atLunch" && routine.Venue == venue) people.Customers.Add(id);
                }
                else if (pool.Kind[slot] == Resident)
                {
                    var routine = ResidentRoutine.DecodeResidentRoutine(TripAt(pool, slot));
                    if (routine?.Phase == "atVenue" && routine.Venue == venue) people.Customers.Add(id);
                }
            }
            return people;
        }

        /// <summary>Person ids of the maids of one housekeeping unit, in increasing order.</summary>
        public static List<string> MaidsOfUnit(TowerState state, Unit unit)
        {
            var pool = state.People;
            var home = Units.UnitNumber(unit.Id);
            var maids = new List<string>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.HomeUnit[slot] == home && Housekeeping.IsMaid(pool, slot)) maids.Add(People.PersonEntityId(pool.Id[slot]));
            }
            return maids;
        }

        /// <summary>
        /// Person ids of the people of one kind who belong to a service unit and are in the tower, wherever
        /// they work: officers off duty are at home, and doctors and cleaners leave the pool when they go.
        /// </summary>
        public static List<string> StaffOfUnit(TowerState state, Unit unit, string kind)
        {
            var pool = state.People;
            var home = Units.UnitNumber(unit.Id);
            var code = KindOf(kind);
            var people = new List<string>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.HomeUnit[slot] != home || pool.Kind[slot] != code) continue;
                if (kind == "police" && PolicePhase.PolicePhaseAt(pool, slot) == "off") continue;
                people.Add(People.PersonEntityId(pool.Id[slot]));
            }
            return people;
        }

        /// <summary>Person ids of the officers of one security office who are on duty right now.</summary>
        public static List<string> OfficersOnDuty(TowerState state, Unit unit)
        {
            var pool = state.People;
            var home = Units.UnitNumber(unit.Id);
            var officers = new List<string>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.HomeUnit[slot] == home && PolicePhase.IsPoliceOnDuty(pool, slot)) officers.Add(People.PersonEntityId(pool.Id[slot]));
            }
            return officers;
        }

        /// <summary>
        /// Who is inside a party hall, a cathedral or a medical center as a visitor right now: party
        /// guests, wedding guests who reached the cathedral, and office workers at a medical visit.
        /// </summary>
        public static List<string> VisitorsOfUnit(TowerState state, Unit unit)
        {
            var pool = state.People;
            var home = Units.UnitNumber(unit.Id);
            var visitors = new List<string>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var id = People.PersonEntityId(pool.Id[slot]);
                if (pool.Kind[slot] == WeddingGuest)
                {
                    if (pool.HomeUnit[slot] == home && TripAt(pool, slot) == Wedding.GuestInside) visitors.Add(id);
                }
                else if (pool.Kind[slot] == OfficeWorker)
                {
                    var routine = OfficeRoutine.RoutineAt(pool, slot);
                    if (routine?.Phase == "atMedical" && routine.Venue == home) visitors.Add(id);
                }
                else if (pool.HomeUnit[slot] == home && VenueVisitors.CustomerTripAt(pool, slot)?.Phase == "atVenue")
                {
                    visitors.Add(id);
                }
            }
            return visitors;
        }
    }
}

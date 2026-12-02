using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// How an outside customer comes in: by the street, at the left or right end of the lobby, or by
    /// the subway at a station column (TS `CustomerEntrance`, a union on `kind`). Two entrances are
    /// equal when they are of the same kind with the same side or column, as `toEqual` compares them.
    /// </summary>
    public sealed class CustomerEntrance : IEquatable<CustomerEntrance>
    {
        private CustomerEntrance(string kind, bool onRight, double column)
        {
            Kind = kind;
            OnRight = onRight;
            Column = column;
        }

        /// <summary>"street" or "subway".</summary>
        public string Kind { get; }
        /// <summary>Street entrances only.</summary>
        public bool OnRight { get; }
        /// <summary>Subway entrances only.</summary>
        public double Column { get; }

        public static CustomerEntrance Street(bool onRight) => new CustomerEntrance("street", onRight, 0);

        public static CustomerEntrance Subway(double column) => new CustomerEntrance("subway", false, column);

        public bool Equals(CustomerEntrance? other)
        {
            if (other == null || other.Kind != Kind) return false;
            return Kind == "subway" ? other.Column == Column : other.OnRight == OnRight;
        }

        public override bool Equals(object? obj) => Equals(obj as CustomerEntrance);

        public override int GetHashCode() => Kind == "subway" ? Column.GetHashCode() : OnRight.GetHashCode();

        public override string ToString() =>
            Kind == "subway" ? "{ kind: subway, column: " + JsNumber.ToJsString(Column) + " }" : "{ kind: street, onRight: " + (OnRight ? "true" : "false") + " }";
    }

    /// <summary>What an outside customer is doing, kept in the person's `trip` number (TS `CustomerTrip`).</summary>
    public sealed class CustomerTrip
    {
        public CustomerTrip(string phase, CustomerEntrance entrance)
        {
            Phase = phase;
            Entrance = entrance;
        }

        /// <summary>"toVenue", "atVenue" or "leaving".</summary>
        public string Phase { get; }
        public CustomerEntrance Entrance { get; }
    }

    /// <summary>Port of venue-visitors.ts.</summary>
    public static class VenueVisitors
    {
        public static readonly double CustomerKind = Array.IndexOf(Shared.People.PersonKinds, "customer");

        /// <summary>Visitors from outside who share one trip encoding: customers, cinema audience and party guests.</summary>
        private static readonly double[] VisitorKinds =
        {
            CustomerKind,
            Array.IndexOf(Shared.People.PersonKinds, "audience"),
            Array.IndexOf(Shared.People.PersonKinds, "partyGuest"),
        };

        public static bool IsOutsideVisitor(PersonPool pool, int slot) => Array.IndexOf(VisitorKinds, pool.Kind[slot]) >= 0;

        public static readonly string[] CustomerPhases = { "toVenue", "atVenue", "leaving" };

        private const double StreetLeft = 0;
        private const double StreetRight = 1;
        private const double FirstSubwayCode = 2;

        private static double EntranceCode(CustomerEntrance entrance)
        {
            if (entrance.Kind == "subway") return FirstSubwayCode + entrance.Column;
            return entrance.OnRight ? StreetRight : StreetLeft;
        }

        private static CustomerEntrance EntranceOfCode(double code)
        {
            if (code >= FirstSubwayCode) return CustomerEntrance.Subway(code - FirstSubwayCode);
            return CustomerEntrance.Street(code == StreetRight);
        }

        public static double EncodeCustomerTrip(CustomerTrip trip)
        {
            double phase = Array.IndexOf(CustomerPhases, trip.Phase);
            return EntranceCode(trip.Entrance) * CustomerPhases.Length + phase + 1;
        }

        public static CustomerTrip? CustomerTripAt(PersonPool pool, int slot)
        {
            if (!IsOutsideVisitor(pool, slot)) return null;
            var packed = slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip;
            if (packed == People.NoTrip) return null;
            var index = (packed - 1) % CustomerPhases.Length;
            if (index < 0 || index >= CustomerPhases.Length || !JsMath.IsInteger(index)) return null;
            var code = Math.Floor((packed - 1) / CustomerPhases.Length);
            return new CustomerTrip(CustomerPhases[(int)index], EntranceOfCode(code));
        }

        private sealed class InsideCount
        {
            public InsideCount(double step, Dictionary<double, double> byVenue)
            {
                Step = step;
                ByVenue = byVenue;
            }

            public double Step { get; }
            /// <summary>Only looked up, never enumerated.</summary>
            public Dictionary<double, double> ByVenue { get; }
        }

        private static readonly ConditionalWeakTable<PersonPool, InsideCount> InsideCounts = new ConditionalWeakTable<PersonPool, InsideCount>();

        private static Dictionary<double, double> CountInside(PersonPool pool)
        {
            var byVenue = new Dictionary<double, double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (CustomerTripAt(pool, slot)?.Phase != "atVenue") continue;
                var venue = pool.HomeUnit[slot];
                byVenue.TryGetValue(venue, out var count);
                byVenue[venue] = count + 1;
            }
            return byVenue;
        }

        /// <summary>Outside visitors inside each venue right now, built once per step and kept up to date.</summary>
        private static Dictionary<double, double> CustomersInside(TowerState state)
        {
            if (InsideCounts.TryGetValue(state.People, out var cached) && cached.Step == state.Step) return cached.ByVenue;
            var byVenue = CountInside(state.People);
            InsideCounts.Remove(state.People);
            InsideCounts.Add(state.People, new InsideCount(state.Step, byVenue));
            return byVenue;
        }

        /// <summary>Outside customers inside this venue right now; people on their way in do not count.</summary>
        public static double CustomersInsideVenue(TowerState state, double venue) =>
            CustomersInside(state).TryGetValue(venue, out var count) ? count : 0;

        public static void ChangeCustomersInside(TowerState state, double venue, double change)
        {
            var byVenue = CustomersInside(state);
            byVenue.TryGetValue(venue, out var count);
            byVenue[venue] = JsMath.Max(0, count + change);
        }

        /// <summary>Drops the counts kept for this step, after people were removed outside the usual flow.</summary>
        public static void ForgetCustomersInside(TowerState state) => InsideCounts.Remove(state.People);
    }
}

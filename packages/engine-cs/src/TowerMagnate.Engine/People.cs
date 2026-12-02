using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The person to add: kind, home unit number (0 for none), level and column.</summary>
    public sealed class NewPerson
    {
        public string Kind { get; set; } = "";
        public double HomeUnit { get; set; }
        public double Level { get; set; }
        public double Column { get; set; }
        /// <summary>Name seed to use instead of drawing one from the RNG; couriers derive it from a hash.</summary>
        public double? NameSeed { get; set; }
    }

    /// <summary>A read-only view of one person, for tests, inspection and the client.</summary>
    public sealed class PersonView
    {
        public string Id { get; set; } = "";
        public string Kind { get; set; } = "";
        public string? HomeUnit { get; set; }
        public double Level { get; set; }
        public double Column { get; set; }
        public double Trip { get; set; }
        public double DueStep { get; set; }
        public double Stress { get; set; }
        public string StressBand { get; set; } = "";
        public double NameSeed { get; set; }
        /// <summary>The name the player gave, or null while the person is unnamed.</summary>
        public string? Name { get; set; }
        public bool Followed { get; set; }

        public override bool Equals(object? obj) =>
            obj is PersonView other &&
            Id == other.Id && Kind == other.Kind && HomeUnit == other.HomeUnit &&
            Level == other.Level && Column == other.Column && Trip == other.Trip &&
            DueStep == other.DueStep && Stress == other.Stress && StressBand == other.StressBand &&
            NameSeed == other.NameSeed && Name == other.Name && Followed == other.Followed;

        public override int GetHashCode() => HashCode.Combine(Id, Kind, HomeUnit, Level, Column, Trip, DueStep);
    }

    /// <summary>Called for a person whose due step has come, with the slot they are in right now.</summary>
    public delegate void PersonHandler(StepContext context, int slot);

    /// <summary>
    /// Port of people.ts. Inside this namespace `People` is this class, so the shared one is written
    /// `Shared.People`. `clonePersonPool` is not ported: the C# step copies the state through the save
    /// format (`TowerState.Clone`).
    /// </summary>
    public static class People
    {
        /// <summary>Most people the player can follow at once (MAX_FOLLOWED_PEOPLE of shared protocol/views.ts, not ported yet).</summary>
        public const double MaxFollowedPeople = 20;

        public const double NothingDue = -1;
        public const double NoTrip = 0;
        public const double NoHomeUnit = 0;

        private static readonly double CourierKind = Array.IndexOf(Shared.People.PersonKinds, "courier");

        /// <summary>The kind of the people a unit holds for as long as it exists or is let (people spec 2).</summary>
        private static string? KindByCapacityRole(string role)
        {
            switch (role)
            {
                case "office-workers": return "officeWorker";
                case "residents": return "resident";
                case "hotel-guests": return "hotelGuest";
                case "maids": return "maid";
                case "guards": return "police";
                default: return null;
            }
        }

        /// <summary>An empty pool; the next person gets id 1.</summary>
        public static PersonPool CreatePersonPool() => new PersonPool { NextId = 1 };

        public static double PeopleCount(PersonPool pool) => pool.Id.Count;

        public static string PersonEntityId(double id) => "p" + JsNumber.ToJsString(id);

        /// <summary>`p12` gives 12; anything that is not a person id gives null.</summary>
        public static double? ParsePersonId(string? entityId) => ParseEntityNumber(entityId, "p");

        /// <summary>`u7` gives 7; anything that is not a unit id gives null.</summary>
        public static double? ParseUnitNumber(string? unitId) => ParseEntityNumber(unitId, "u");

        private static double? ParseEntityNumber(string? entityId, string prefix)
        {
            if (entityId == null || !entityId.StartsWith(prefix, StringComparison.Ordinal)) return null;
            var digits = entityId.Substring(prefix.Length);
            if (digits.Length == 0 || digits[0] < '1' || digits[0] > '9') return null;
            foreach (var character in digits)
            {
                if (character < '0' || character > '9') return null;
            }
            var value = double.Parse(digits, CultureInfo.InvariantCulture);
            return JsMath.IsSafeInteger(value) ? value : (double?)null;
        }

        /// <summary>The cause arrays of a pool, in the order of STRESS_CAUSE_FIELDS.</summary>
        private static List<double>[] CauseArrays(PersonPool pool) => new[]
        {
            pool.CauseWait, pool.CauseRide, pool.CauseStairs, pool.CauseQueue, pool.CauseNoRoute,
            pool.CauseWalk, pool.CauseNoise, pool.CauseDirt, pool.CauseCalm, pool.CauseParking,
            pool.CauseParkingPrice,
        };

        /// <summary>The array that keeps the running total of one stress cause (`pool[STRESS_CAUSE_FIELDS[cause]]`).</summary>
        public static List<double> CauseArray(PersonPool pool, string cause)
        {
            switch (cause)
            {
                case "wait": return pool.CauseWait;
                case "ride": return pool.CauseRide;
                case "stairs": return pool.CauseStairs;
                case "queue": return pool.CauseQueue;
                case "noRoute": return pool.CauseNoRoute;
                case "walk": return pool.CauseWalk;
                case "noise": return pool.CauseNoise;
                case "dirt": return pool.CauseDirt;
                case "calm": return pool.CauseCalm;
                case "parking": return pool.CauseParking;
                case "parkingPrice": return pool.CauseParkingPrice;
                default: throw new ArgumentOutOfRangeException(nameof(cause), cause, "Unknown stress cause");
            }
        }

        /// <summary>
        /// Adds a person at the end of the pool and returns their id. The column is used as given;
        /// the name seed is the person's one RNG draw.
        /// </summary>
        public static double AddPerson(TowerState state, NewPerson person)
        {
            var pool = state.People;
            var id = pool.NextId;
            pool.Id.Add(id);
            pool.Kind.Add(Array.IndexOf(Shared.People.PersonKinds, person.Kind));
            pool.HomeUnit.Add(person.HomeUnit);
            pool.Level.Add(person.Level);
            pool.Column.Add(person.Column);
            pool.Trip.Add(NoTrip);
            pool.DueStep.Add(NothingDue);
            pool.Stress.Add(0);
            pool.TripSum.Add(0);
            pool.TripSlowFloors.Add(0);
            pool.TripPartStep.Add(0);
            pool.TripPartCut.Add(0);
            pool.Trek.Add(0);
            pool.TrekLevel.Add(0);
            pool.TrekColumn.Add(0);
            pool.TrekBudget.Add(0);
            pool.LegVia.Add(0);
            pool.LegLevel.Add(0);
            pool.LegColumn.Add(0);
            pool.LegStep.Add(0);
            pool.TripSwitches.Add(0);
            pool.QueueRechecks.Add(0);
            pool.LeftShafts.Add(0);
            pool.Facing.Add(0);
            var nameSeed = person.NameSeed ?? Rng.NextUint32(state.Rng);
            pool.NameSeed.Add(nameSeed);
            pool.Energy.Add(Energy.StartingEnergy(person.Kind, nameSeed));
            foreach (var array in CauseArrays(pool)) array.Add(0);
            pool.NextId += 1;
            return id;
        }

        /// <summary>
        /// The kind and number of people a unit of this type holds, or null if it holds none. For a condo
        /// the count is the most it can hold; a condo's real household is rolled by `RollCondoHousehold`.
        /// </summary>
        public static (string Kind, double Count)? UnitPeople(string unitType)
        {
            var capacity = Balance.UnitCatalog[unitType].Capacity;
            if (capacity == null || capacity.People == null) return null;
            var kind = KindByCapacityRole(capacity.Role);
            if (kind == null) return null;
            return (kind, capacity.People.Value);
        }

        /// <summary>
        /// Creates the people a unit holds, with the catalog count for its type (P-03): office
        /// workers when an office gets a tenant, residents when a condo is sold, a hotel party when a
        /// stay starts, maids and guards when their unit is built. Each person draws a column inside
        /// the unit, then a name seed. Returns the new person ids in creation order.
        /// </summary>
        public static List<string> AddPeopleForUnit(TowerState state, string unitId)
        {
            state.Units.TryGetValue(unitId, out var unit);
            var homeUnit = ParseUnitNumber(unitId);
            if (unit == null || homeUnit == null)
            {
                throw new InvalidOperationException("Unit " + unitId + " does not exist");
            }
            var people = UnitPeople(unit.Type);
            if (people == null)
            {
                throw new InvalidOperationException("Units of type " + unit.Type + " hold no people of their own");
            }
            var width = Balance.UnitCatalog[unit.Type].Width;
            var created = new List<string>();
            for (var index = 0; index < people.Value.Count; index++)
            {
                var column = unit.X + Rng.NextInt(state.Rng, 0, width - 1);
                var id = AddPerson(state, new NewPerson { Kind = people.Value.Kind, HomeUnit = homeUnit.Value, Level = unit.Level, Column = column });
                created.Add(PersonEntityId(id));
            }
            return created;
        }

        /// <summary>
        /// Creates the household of a condo as if it had just been sold: 1 to 3 people rolled from the
        /// unit and the step (`RollCondoHousehold`), the adults as residents and the children after them.
        /// The game itself brings households in through prospects (prospects.ts); this is for tests and
        /// tools that need a lived-in condo. Returns the new person ids, adults first.
        /// </summary>
        public static List<string> AddCondoHousehold(TowerState state, string unitId)
        {
            state.Units.TryGetValue(unitId, out var unit);
            var homeUnit = ParseUnitNumber(unitId);
            if (unit == null || homeUnit == null || unit.Type != "condo")
            {
                throw new InvalidOperationException("Unit " + unitId + " is not a condo");
            }
            var household = Children.RollCondoHousehold(homeUnit.Value, state.Step);
            var width = Balance.UnitCatalog["condo"].Width;
            var created = new List<string>();
            var firstColumn = unit.X;
            for (var index = 0; index < household.Adults; index++)
            {
                var column = unit.X + Rng.NextInt(state.Rng, 0, width - 1);
                if (index == 0) firstColumn = column;
                var id = AddPerson(state, new NewPerson { Kind = "resident", HomeUnit = homeUnit.Value, Level = unit.Level, Column = column });
                created.Add(PersonEntityId(id));
            }
            for (var index = 0; index < household.Children; index++)
            {
                var nameSeed = Children.ChildNameSeed(homeUnit.Value, state.Step, index);
                var column = firstColumn;
                var id = AddPerson(state, new NewPerson { Kind = "child", HomeUnit = homeUnit.Value, Level = unit.Level, Column = column, NameSeed = nameSeed });
                created.Add(PersonEntityId(id));
            }
            return created;
        }

        /// <summary>
        /// Removes every person who belongs to the unit, wherever they are (people spec 4.2), and
        /// returns their ids. Call it when the tenant leaves, the condo sale is reversed, the stay
        /// ends or the unit is demolished.
        /// </summary>
        public static List<string> RemovePeopleOfUnit(TowerState state, string unitId)
        {
            var homeUnit = ParseUnitNumber(unitId);
            if (homeUnit == null) return new List<string>();
            var home = homeUnit.Value;
            var removed = RemovePeopleWhere(state, state.People, (pool, slot) => pool.HomeUnit[slot] == home);
            ElevatorQueues.LeaveQueues(state, removed);
            ForgetTrips(state, removed);
            return removed;
        }

        private static void ForgetTrips(TowerState state, List<string> removed)
        {
            // TS builds a new record without the removed people; every reader goes through the state, so
            // removing the keys in place leaves the same entries in the same order.
            foreach (var person in removed) state.TripLedger.Remove(person.Substring(1));
        }

        /// <summary>Removes one person; returns false if there was no such person.</summary>
        public static bool RemovePerson(TowerState state, double personId)
        {
            var slot = SlotOfPerson(state.People, personId);
            if (slot < 0) return false;
            // Ids are unique, so this is RemovePeopleWhere with `id == personId`: the people after the
            // slot slide down by one.
            var pool = state.People;
            foreach (var array in PoolArrays(pool)) array.RemoveAt(slot);
            var removed = AfterRemoval(state, pool, new List<double> { personId });
            ElevatorQueues.LeaveQueues(state, removed);
            ForgetTrips(state, removed);
            return true;
        }

        /// <summary>Keeps the pool dense and in id order by sliding the kept people down over the removed ones.</summary>
        private static List<string> RemovePeopleWhere(TowerState state, PersonPool pool, Func<PersonPool, int, bool> shouldRemove)
        {
            var removed = new List<double>();
            var count = pool.Id.Count;
            var kept = 0;
            var arrays = PoolArrays(pool);
            for (var slot = 0; slot < count; slot++)
            {
                if (shouldRemove(pool, slot))
                {
                    removed.Add(pool.Id[slot]);
                }
                else
                {
                    if (kept != slot)
                    {
                        foreach (var array in arrays) array[kept] = array[slot];
                    }
                    kept += 1;
                }
            }
            foreach (var array in arrays) array.RemoveRange(kept, array.Count - kept);
            return AfterRemoval(state, pool, removed);
        }

        /// <summary>What goes with the removed people once their slots are gone: follows, names, parked vehicles.</summary>
        private static List<string> AfterRemoval(TowerState state, PersonPool pool, List<double> removed)
        {
            if (removed.Count > 0)
            {
                var removedIds = new HashSet<double>(removed);
                pool.Followed = pool.Followed.FindAll(id => !removedIds.Contains(id));
                foreach (var id in removed) pool.Names.Remove(JsNumber.ToJsString(id));
                // Their vehicles leave with them and the stay is paid.
                foreach (var id in removed) Parking.Unpark(state, id);
            }
            var ids = new List<string>(removed.Count);
            foreach (var id in removed) ids.Add(PersonEntityId(id));
            return ids;
        }

        /// <summary>The slot of the person with this id, or -1. Binary search: slots are sorted by id.</summary>
        public static int SlotOfPerson(PersonPool pool, double personId)
        {
            var low = 0;
            var high = pool.Id.Count - 1;
            while (low <= high)
            {
                var middle = (int)((uint)(low + high) >> 1);
                var middleId = pool.Id[middle];
                if (middleId == personId) return middle;
                if (middleId < personId) low = middle + 1;
                else high = middle - 1;
            }
            return -1;
        }

        /// <summary>The first slot whose person id is greater than `personId`.</summary>
        private static int FirstSlotAfter(PersonPool pool, double personId)
        {
            var low = 0;
            var high = pool.Id.Count;
            while (low < high)
            {
                var middle = (int)((uint)(low + high) >> 1);
                if (pool.Id[middle] <= personId) low = middle + 1;
                else high = middle;
            }
            return low;
        }

        public static PersonView PersonAt(PersonPool pool, int slot)
        {
            if (slot < 0 || slot >= pool.Id.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), "Slot " + slot + " is not in use");
            }
            var id = pool.Id[slot];
            var homeUnit = pool.HomeUnit[slot];
            var kindIndex = pool.Kind[slot];
            if (kindIndex < 0 || kindIndex >= Shared.People.PersonKinds.Length || kindIndex != Math.Floor(kindIndex))
            {
                throw new InvalidOperationException("Slot " + slot + " has an unknown person kind");
            }
            return new PersonView
            {
                Id = PersonEntityId(id),
                Kind = Shared.People.PersonKinds[(int)kindIndex],
                HomeUnit = homeUnit == NoHomeUnit ? null : "u" + JsNumber.ToJsString(homeUnit),
                Level = pool.Level[slot],
                Column = pool.Column[slot],
                Trip = pool.Trip[slot],
                DueStep = pool.DueStep[slot],
                Stress = pool.Stress[slot],
                StressBand = PersonStress.StressBand(pool.Stress[slot]),
                NameSeed = pool.NameSeed[slot],
                Name = NameOfPerson(pool, id),
                Followed = pool.Followed.Contains(id),
            };
        }

        public static PersonView? FindPerson(PersonPool pool, double personId)
        {
            var slot = SlotOfPerson(pool, personId);
            return slot < 0 ? null : PersonAt(pool, slot);
        }

        /// <summary>Every person in the pool, in increasing id.</summary>
        public static List<PersonView> ListPeople(PersonPool pool)
        {
            var people = new List<PersonView>();
            for (var slot = 0; slot < pool.Id.Count; slot++) people.Add(PersonAt(pool, slot));
            return people;
        }

        /// <summary>How many people belong to the unit, not counting couriers who only drop a package off.</summary>
        public static double CountPeopleOfUnit(PersonPool pool, string unitId)
        {
            var homeUnit = ParseUnitNumber(unitId);
            if (homeUnit == null) return 0;
            double count = 0;
            for (var slot = 0; slot < pool.HomeUnit.Count; slot++)
            {
                if (pool.HomeUnit[slot] == homeUnit.Value && pool.Kind[slot] != CourierKind) count++;
            }
            return count;
        }

        /// <summary>How many people of each kind are in the pool. Kinds with nobody are left out.</summary>
        public static JsRecord<double> CountPeopleByKind(PersonPool pool)
        {
            var counts = new JsRecord<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var kindIndex = pool.Kind[slot];
                if (kindIndex < 0 || kindIndex >= Shared.People.PersonKinds.Length) continue;
                var kind = Shared.People.PersonKinds[(int)kindIndex];
                counts.TryGetValue(kind, out var current);
                counts.Set(kind, current + 1);
            }
            return counts;
        }

        public static void SetDueStep(PersonPool pool, double personId, double step)
        {
            var slot = SlotOfPerson(pool, personId);
            if (slot < 0) throw new InvalidOperationException("Person " + PersonEntityId(personId) + " does not exist");
            pool.DueStep[slot] = step;
        }

        /// <summary>The name the player gave to the person, or null.</summary>
        public static string? NameOfPerson(PersonPool pool, double personId) =>
            pool.Names.TryGetValue(JsNumber.ToJsString(personId), out var name) ? name : null;

        /// <summary>Stores the name, or clears it with null. Clearing the name of a followed person unfollows them.</summary>
        public static string? RenamePerson(PersonPool pool, double personId, string? name)
        {
            if (SlotOfPerson(pool, personId) < 0) return ErrorCodes.UnknownEntity;
            if (name == null)
            {
                pool.Names.Remove(JsNumber.ToJsString(personId));
                pool.Followed = pool.Followed.FindAll(id => id != personId);
            }
            else
            {
                pool.Names.Set(JsNumber.ToJsString(personId), name);
            }
            return null;
        }

        /// <summary>Follows a named person; following someone already followed changes nothing.</summary>
        public static string? FollowPerson(PersonPool pool, double personId)
        {
            if (SlotOfPerson(pool, personId) < 0) return ErrorCodes.UnknownEntity;
            if (NameOfPerson(pool, personId) == null) return ErrorCodes.InvalidCommand;
            if (pool.Followed.Contains(personId)) return null;
            if (pool.Followed.Count >= MaxFollowedPeople) return ErrorCodes.FollowLimit;
            pool.Followed.Add(personId);
            JsArray.StableSort(pool.Followed, (a, b) => a.CompareTo(b));
            return null;
        }

        public static string? UnfollowPerson(PersonPool pool, double personId)
        {
            if (SlotOfPerson(pool, personId) < 0) return ErrorCodes.UnknownEntity;
            pool.Followed = pool.Followed.FindAll(id => id != personId);
            return null;
        }

        /// <summary>
        /// A step system that hands every person whose due step is the current step to `handle`, in
        /// increasing person id (people spec 1.2). The handler may add or remove people: people it
        /// adds come after everyone else and are handled in the same pass if they are due.
        /// </summary>
        public static SimulationSystem CreatePeopleSystem(PersonHandler handle)
        {
            return context =>
            {
                var currentStep = context.State.Step;
                var pool = context.State.People;
                var slot = 0;
                while (slot < pool.DueStep.Count)
                {
                    if (pool.DueStep[slot] != currentStep)
                    {
                        slot += 1;
                        continue;
                    }
                    var personId = pool.Id[slot];
                    handle(context, slot);
                    slot = FirstSlotAfter(pool, personId);
                }
            };
        }

        /// <summary>Every per-person array of the pool, in the order of the TS `poolArrays`.</summary>
        private static List<List<double>> PoolArrays(PersonPool pool)
        {
            var arrays = new List<List<double>>
            {
                pool.Id, pool.Kind, pool.HomeUnit, pool.Level, pool.Column, pool.Trip, pool.DueStep, pool.Stress,
                pool.TripSum, pool.TripSlowFloors, pool.TripPartStep, pool.TripPartCut, pool.Trek, pool.TrekLevel,
                pool.TrekColumn, pool.TrekBudget, pool.LegVia, pool.LegLevel, pool.LegColumn, pool.LegStep,
                pool.TripSwitches, pool.QueueRechecks, pool.LeftShafts, pool.Facing, pool.Energy, pool.NameSeed,
            };
            arrays.AddRange(CauseArrays(pool));
            return arrays;
        }
    }
}

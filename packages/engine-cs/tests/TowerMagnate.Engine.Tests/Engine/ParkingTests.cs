using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of parking.test.ts.</summary>
    public class ParkingTests
    {
        private static StepContext Context(TowerState state) => new StepContext(state);

        private static BuiltTower BasementTower(params double[] spaces)
        {
            var plan = new TowerPlan
            {
                Seed = 3,
                Lobby = (0, 79, null),
                Floors =
                {
                    new PlannedFloors { From = 2, To = 3, X0 = 0, X1 = 79 },
                    new PlannedFloors { From = -1, To = -1, X0 = 0, X1 = 79 },
                },
                Units =
                {
                    new PlannedUnit { Type = "office", Level = 2, X = 0 },
                    new PlannedUnit { Type = "parking-ramp", Level = -1, X = 0 },
                },
            };
            plan.Units.AddRange(spaces.Select(x => new PlannedUnit { Type = "parking-space", Level = -1, X = x }));
            var built = TowerBuilder.BuildTower(plan);
            built.State.Stars = 3;
            return built;
        }

        /// <summary>The first name seed from `from` that gives a person of `kind` a vehicle, or none.</summary>
        private static double SeedWith(bool vehicle, double from = 0, string kind = "officeWorker")
        {
            var state = State.CreateTower(1);
            var id = People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 1, Level = 2, Column = 0 });
            var slot = People.SlotOfPerson(state.People, id);
            for (var seed = from; ; seed++)
            {
                state.People.NameSeed[slot] = seed;
                if (Parking.HasVehicle(state.People, slot) == vehicle) return seed;
            }
        }

        private static List<double> AddDrivers(TowerState state, int count, string kind = "officeWorker")
        {
            var ids = new List<double>();
            double seed = 0;
            for (var index = 0; index < count; index++)
            {
                seed = SeedWith(true, seed + 1);
                ids.Add(People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 1, Level = 2, Column = 0, NameSeed = seed }));
            }
            return ids;
        }

        private static int SlotOf(TowerState state, double id) => People.SlotOfPerson(state.People, id);

        private static List<KeyValuePair<string, double>> SpacesOf(TowerState state) => state.Parking.Spaces.Entries.ToList();

        [Fact(DisplayName = "gives about one office worker in ten a vehicle, for good")]
        public void OfficeWorkerVehicles()
        {
            var state = State.CreateTower(1);
            const int samples = 4000;
            var drivers = 0;
            for (var index = 0; index < samples; index++)
            {
                var id = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 1, Level = 2, Column = 0 });
                var slot = SlotOf(state, id);
                if (Parking.HasVehicle(state.People, slot)) drivers += 1;
                Assert.Equal(Parking.HasVehicle(state.People, slot), Parking.HasVehicle(state.People, slot));
            }
            Assert.True((double)drivers / samples > Balance.OfficeWorkerVehicleChance - 0.02);
            Assert.True((double)drivers / samples < Balance.OfficeWorkerVehicleChance + 0.02);
        }

        [Fact(DisplayName = "gives about half the wedding guests a vehicle")]
        public void WeddingGuestVehicles()
        {
            var state = State.CreateTower(1);
            const int samples = 2000;
            var drivers = 0;
            for (var index = 0; index < samples; index++)
            {
                var id = People.AddPerson(state, new NewPerson { Kind = "weddingGuest", HomeUnit = 1, Level = 1, Column = 0 });
                if (Parking.HasVehicle(state.People, SlotOf(state, id))) drivers += 1;
            }
            Assert.True((double)drivers / samples > Balance.WeddingGuestVehicleChance - 0.04);
            Assert.True((double)drivers / samples < Balance.WeddingGuestVehicleChance + 0.04);
        }

        [Fact(DisplayName = "never gives residents, staff or the VIP a vehicle")]
        public void NoVehicleForSomeKinds()
        {
            // A seed under the lowest chance gives every kind that can drive a vehicle.
            var seed = SeedWith(true, 0, "hotelGuest");
            var state = State.CreateTower(1);
            foreach (var kind in new[] { "resident", "staff", "vip", "maid" })
            {
                var id = People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 1, Level = 2, Column = 0, NameSeed = seed });
                Assert.False(Parking.HasVehicle(state.People, SlotOf(state, id)));
            }
            foreach (var kind in new[] { "hotelGuest", "customer", "audience", "partyGuest" })
            {
                var id = People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 1, Level = 2, Column = 0, NameSeed = seed });
                Assert.True(Parking.HasVehicle(state.People, SlotOf(state, id)));
            }
        }

        [Fact(DisplayName = "parks each driver in the free connected space with the lowest unit id")]
        public void ParksInLowestSpace()
        {
            var built = BasementTower(16, 20);
            var state = built.State;
            var drivers = AddDrivers(state, 2);
            var at = Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0]));
            Assert.Equal(Parking.SpacePlace(-1, 16), at);
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[1]));
            Assert.Equal(new List<KeyValuePair<string, double>>
            {
                new KeyValuePair<string, double>(JsNumber.ToJsString(drivers[0]), Units.UnitNumber(built.UnitIds[2])),
                new KeyValuePair<string, double>(JsNumber.ToJsString(drivers[1]), Units.UnitNumber(built.UnitIds[3])),
            }, SpacesOf(state));
            Assert.Equal(new TrekPlace(-1, 22), Parking.ParkedPlace(state, SlotOf(state, drivers[1])));
            Assert.Null(state.LastParkingFailureStep);
        }

        [Fact(DisplayName = "lets a person without a vehicle come in as usual")]
        public void NoVehicleComesIn()
        {
            var state = BasementTower(16).State;
            var id = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 1, Level = 2, Column = 0, NameSeed = SeedWith(false) });
            Assert.Null(Parking.ParkOnArrival(Context(state), SlotOf(state, id)));
            Assert.Empty(SpacesOf(state));
            Assert.Null(state.LastParkingFailureStep);
        }

        [Fact(DisplayName = "counts a failure, adds stress and tells once a day when every space is taken")]
        public void CountsFailure()
        {
            var state = BasementTower(16).State;
            var drivers = AddDrivers(state, 3);
            var first = Context(state);
            Parking.ParkOnArrival(first, SlotOf(state, drivers[0]));
            Assert.Null(Parking.ParkOnArrival(first, SlotOf(state, drivers[1])));
            Parking.ParkOnArrival(first, SlotOf(state, drivers[2]));
            var slot = SlotOf(state, drivers[1]);
            Assert.True(state.People.CauseParking[slot] > 0);
            Assert.True(state.People.TripSum[slot] > 0);
            Assert.Equal(state.Step, state.LastParkingFailureStep);
            Assert.Single(first.Events.OfType<NewsEvent>());
            state.Step += Clock.StepsPerDay;
            var next = Context(state);
            Parking.ParkOnArrival(next, SlotOf(state, drivers[2]));
            Assert.Single(next.Events);
        }

        [Fact(DisplayName = "does not park in a space that reaches no ramp")]
        public void NoRampNoParking()
        {
            var state = BasementTower(30).State;
            var drivers = AddDrivers(state, 1);
            Assert.Null(Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0])));
            Assert.Equal(state.Step, state.LastParkingFailureStep);
        }

        [Fact(DisplayName = "gives a space a new vehicle every time someone parks")]
        public void NewVehicleEachTime()
        {
            var built = BasementTower(16);
            var state = built.State;
            var drivers = AddDrivers(state, 2);
            var space = built.UnitIds[2];
            var look = state.Units[space].Look;
            state.Step += 10;
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0]));
            var taken = state.Units[space].Look;
            Assert.NotEqual(look, taken);
            Parking.Unpark(state, drivers[0]);
            state.Step += 10;
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[1]));
            Assert.NotEqual(taken, state.Units[space].Look);
        }

        [Fact(DisplayName = "lets nobody drive in below 3 stars")]
        public void NobodyBelowThreeStars()
        {
            var state = BasementTower(16).State;
            var drivers = AddDrivers(state, 1);
            state.Stars = 2;
            Assert.Null(Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0])));
            Assert.Empty(SpacesOf(state));
            Assert.Null(state.LastParkingFailureStep);
        }

        /// <summary>Person stress in steps that reads as a score of `score` out of 10.</summary>
        private static double StressOfScore(double score) => Math.Ceiling(-180 * Math.Log(1 - score / 10));

        [Fact(DisplayName = "is always paid when free, whatever the stress")]
        public void FreeIsAlwaysPaid()
        {
            Assert.Equal(1, Parking.ParkingWillingness(0, 0));
            Assert.Equal(1, Parking.ParkingWillingness(0, StressOfScore(9)));
        }

        [Fact(DisplayName = "is paid by a calm person up to the base price, and half the time at twice that")]
        public void CalmPersonPays()
        {
            Assert.Equal(1, Parking.ParkingWillingness(90, 0));
            Vitest.ToBeCloseTo(0.5, Parking.ParkingWillingness(180, 0));
        }

        [Fact(DisplayName = "is a coin toss at half the base price for a very stressed person")]
        public void StressedCoinToss()
        {
            Vitest.ToBeCloseTo(0.5, Parking.ParkingWillingness(45, StressOfScore(7)), 2);
            Vitest.ToBeCloseTo(0, Parking.ParkingWillingness(90, StressOfScore(7)), 2);
        }

        [Fact(DisplayName = "weighs more on a person the more stressed they are")]
        public void WeighsMoreWhenStressed()
        {
            var calm = Parking.ParkingWillingness(90, StressOfScore(1));
            var tense = Parking.ParkingWillingness(90, StressOfScore(4));
            Assert.True(calm > tense);
            Assert.True(tense > 0);
        }

        [Fact(DisplayName = "turns a driver away with its own cause when they will not pay it")]
        public void TurnsAwayOverPrice()
        {
            var state = BasementTower(16).State;
            var drivers = AddDrivers(state, 1);
            var slot = SlotOf(state, drivers[0]);
            state.People.Stress[slot] = StressOfScore(9);
            var first = Context(state);
            Assert.Null(Parking.ParkOnArrival(first, slot));
            Assert.Empty(SpacesOf(state));
            Assert.True(state.People.CauseParkingPrice[slot] > 0);
            Assert.Equal(0, state.People.CauseParking[slot]);
            Assert.Equal(state.Step, state.LastParkingFailureStep);
            Assert.Contains(first.Events, engineEvent => engineEvent is NewsEvent news && news.Key == "news.parkingExpensive");
        }

        [Fact(DisplayName = "charges every hour begun when the vehicle leaves")]
        public void ChargesEveryHourBegun()
        {
            var state = BasementTower(16).State;
            var drivers = AddDrivers(state, 1);
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0]));
            var before = state.Money;
            state.Step += 2 * Calendar.StepsPerHour + 1;
            Parking.Unpark(state, drivers[0]);
            Assert.Equal(3 * 90, state.Money - before);
            Assert.Equal(270, state.Ledger.CurrentWeek["parking"].Income);
        }

        [Fact(DisplayName = "charges a driver who is removed with the vehicle parked")]
        public void ChargesOnRemoval()
        {
            var state = BasementTower(16).State;
            var drivers = AddDrivers(state, 1);
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0]));
            var before = state.Money;
            state.Step += Calendar.StepsPerHour;
            People.RemovePerson(state, drivers[0]);
            Assert.Equal(90, state.Money - before);
        }

        [Fact(DisplayName = "is set for every space at once from any space, free included")]
        public void PriceForEverySpace()
        {
            var built = BasementTower(16, 20);
            var state = built.State;
            CommandOutcome Run(string unitId, double price) =>
                SetPrice.Handle(new CommandContext(state), new SetPriceCommand { UnitId = unitId, Price = price });
            Assert.True(Run(built.UnitIds[3], 0).Ok);
            Assert.Equal(0, state.Parking.Price);
            Assert.False(Run(built.UnitIds[2], 271).Ok);
            Assert.True(Run(built.UnitIds[2], 120).Ok);
            Assert.Equal(120, state.Parking.Price);
        }

        [Fact(DisplayName = "frees the space when the driver leaves or is removed")]
        public void FreesSpace()
        {
            var state = BasementTower(16, 20).State;
            var drivers = AddDrivers(state, 2);
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0]));
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[1]));
            Parking.Unpark(state, drivers[0]);
            People.RemovePerson(state, drivers[1]);
            Assert.Empty(SpacesOf(state));
        }

        [Fact(DisplayName = "sends the vehicle away when its space is destroyed")]
        public void SpaceDestroyed()
        {
            var built = BasementTower(16);
            var state = built.State;
            var drivers = AddDrivers(state, 1);
            Parking.ParkOnArrival(Context(state), SlotOf(state, drivers[0]));
            Parking.ReleaseParkingSpace(state, Units.UnitNumber(built.UnitIds[2]));
            Assert.Empty(SpacesOf(state));
        }

        private const string NoMigrations = "n/a: the C# engine does not port migrations/";

        [Fact(DisplayName = "adds empty parking to a version 16 save", Skip = NoMigrations)]
        public void MigratesVersion16() { }

        [Fact(DisplayName = "drops the space holders of a version 48 save", Skip = NoMigrations)]
        public void MigratesVersion48() { }

        [Fact(DisplayName = "starts the stays of a version 49 save at its step and the price at 90", Skip = NoMigrations)]
        public void MigratesVersion49() { }
    }
}

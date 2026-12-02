using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of customers.test.ts.</summary>
    public class CustomersTests
    {
        private const double Tuesday = 1;
        private const double Saturday = 5;
        private static readonly double CustomerKind = Array.IndexOf(Shared.People.PersonKinds, "customer");
        private static readonly string[] VisitedTypes = { "fast-food", "restaurant", "retail-shop" };
        private const int StepsPerMinute = (int)Calendar.StepsPerMinute;

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + hour * Calendar.StepsPerHour + minute * Calendar.StepsPerMinute;

        private static readonly Engine PlanOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Scheduler.CreateScheduler(new[] { Customers.CreateCustomers().PlanHook }) }));

        private static void LetShop(TowerState tower, string id)
        {
            var unit = tower.Units.TryGetValue(id, out var found) ? found : throw new InvalidOperationException("no unit " + id);
            unit.Lease = new Lease { AnchorStep = 0, NextDueStep = At(30, 0), WeekVisits = 0, Rent = 10_000 };
        }

        private static VenueDay VenueOf(TowerState tower, string id) =>
            tower.Units[id].Venue ?? throw new InvalidOperationException("no venue counts on " + id);

        /// <summary>Runs the 00:00 plan of `day` and nothing else.</summary>
        private static TowerState PlanDay(TowerState tower, double day)
        {
            var state = tower.Clone();
            state.Step = At(day, 0) - 1;
            return PlanOnly.Step(state, Array.Empty<QueuedCommand>(), 1).State;
        }

        private static OutsideCustomerFactors Factors(string type, double priceRatio, bool weekend = false, double? averageStress = null, bool subway = false) =>
            new OutsideCustomerFactors { Type = type, PriceRatio = priceRatio, Weekend = weekend, AverageStress = averageStress, Subway = subway };

        private static double ShopRatio(string level) => Pricing.LevelRatio("retail-shop", level);

        [Fact(DisplayName = "matches floor(base x price x stress x subway) for every retail price level")]
        public void MatchesEveryPriceLevel()
        {
            var expected = new Dictionary<string, (double Weekday, double Weekend)>
            {
                ["high"] = (14, 17),
                ["normal"] = (20, 25),
                ["low"] = (24, 30),
                ["minimum"] = (28, 35),
            };
            foreach (var priceLevel in Shared.Units.PriceLevels)
            {
                Assert.Equal(expected[priceLevel].Weekday, Customers.OutsideCustomerCount(Factors("retail-shop", ShopRatio(priceLevel))));
                Assert.Equal(expected[priceLevel].Weekend, Customers.OutsideCustomerCount(Factors("retail-shop", ShopRatio(priceLevel), weekend: true)));
            }
        }

        [Fact(DisplayName = "ignores the price level of food venues")]
        public void IgnoresFoodPriceLevel()
        {
            foreach (var priceLevel in Shared.Units.PriceLevels)
            {
                var priceRatio = ShopRatio(priceLevel);
                Assert.Equal(20, Customers.OutsideCustomerCount(Factors("fast-food", priceRatio)));
                Assert.Equal(30, Customers.OutsideCustomerCount(Factors("restaurant", priceRatio, weekend: true)));
            }
        }

        [Fact(DisplayName = "takes 0.04 off per point of stress score, with 1.0 when nobody came yesterday")]
        public void TakesOffPerStressPoint()
        {
            var cases = new (double? Stress, double Count)[] { (null, 20), (0, 20), (89, 16), (90, 16), (179, 15), (180, 15), (540, 12) };
            foreach (var (averageStress, count) in cases)
            {
                Assert.Equal(count, Customers.OutsideCustomerCount(Factors("fast-food", 1, averageStress: averageStress)));
            }
        }

        [Fact(DisplayName = "applies the subway factor on top, flooring once at the end")]
        public void SubwayFactor()
        {
            Assert.Equal(24, Customers.OutsideCustomerCount(Factors("retail-shop", ShopRatio("normal"), subway: true)));
            Assert.Equal(33, Customers.OutsideCustomerCount(Factors("retail-shop", ShopRatio("minimum"), subway: true)));
            Assert.Equal(12, Customers.OutsideCustomerCount(Factors("retail-shop", ShopRatio("high"), averageStress: 200, subway: true)));
            Assert.Equal(29, Customers.OutsideCustomerCount(Factors("retail-shop", ShopRatio("low"), weekend: true, averageStress: 100, subway: true)));
        }

        private sealed class PlanTower
        {
            public TowerState State = null!;
            public string Food = "";
            public string Restaurant = "";
            public string Shop = "";
            public string EmptyShop = "";
        }

        private static PlanTower VenueTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 0, 60);
            plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 0, Level = 2 });
            plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 0, Level = 3 });
            plan.Units.Add(new PlannedUnit { Type = "retail-shop", X = 0, Level = 4 });
            plan.Units.Add(new PlannedUnit { Type = "retail-shop", X = 20, Level = 4 });
            var built = TowerBuilder.BuildTower(plan);
            LetShop(built.State, built.UnitIds[2]);
            return new PlanTower
            {
                State = built.State,
                Food = built.UnitIds[0],
                Restaurant = built.UnitIds[1],
                Shop = built.UnitIds[2],
                EmptyShop = built.UnitIds[3],
            };
        }

        [Fact(DisplayName = "plans 20 a weekday and 30, 30 and 25 on a weekend at normal price")]
        public void PlansWeekdayAndWeekend()
        {
            var tower = VenueTower();
            var tuesday = PlanDay(tower.State, Tuesday);
            Assert.Equal(20, VenueOf(tuesday, tower.Food).Customers.Count);
            Assert.Equal(20, VenueOf(tuesday, tower.Restaurant).Customers.Count);
            Assert.Equal(20, VenueOf(tuesday, tower.Shop).Customers.Count);
            var saturday = PlanDay(tower.State, Saturday);
            Assert.Equal(30, VenueOf(saturday, tower.Food).Customers.Count);
            Assert.Equal(30, VenueOf(saturday, tower.Restaurant).Customers.Count);
            Assert.Equal(25, VenueOf(saturday, tower.Shop).Customers.Count);
        }

        [Fact(DisplayName = "plans 28 for a shop at minimum price on a weekday")]
        public void PlansMinimumPrice()
        {
            var tower = VenueTower();
            tower.State.Units[tower.Shop].Price = Shared.Pricing.PriceOfLevel("retail-shop", "minimum");
            Assert.Equal(28, VenueOf(PlanDay(tower.State, Tuesday), tower.Shop).Customers.Count);
        }

        [Fact(DisplayName = "gives a shop without a tenant no customers")]
        public void EmptyShopNoCustomers()
        {
            var tower = VenueTower();
            Assert.Empty(VenueOf(PlanDay(tower.State, Tuesday), tower.EmptyShop).Customers);
        }

        [Fact(DisplayName = "applies the subway factor when the tower has a station")]
        public void SubwayStationFactor()
        {
            var tower = VenueTower();
            tower.State.Units.Set("u99", Units.NewUnit("u99", "subway-station", 0, -9));
            Assert.Equal(24, VenueOf(PlanDay(tower.State, Tuesday), tower.Food).Customers.Count);
        }

        [Fact(DisplayName = "rolls the day count into the previous-day count and uses its stress")]
        public void RollsDayCount()
        {
            var tower = VenueTower();
            var food = VenueOf(tower.State, tower.Food);
            food.CountToday = 37;
            food.StressSum = 37 * 100;
            food.StressTrips = 37;
            var shop = VenueOf(tower.State, tower.Shop);
            shop.CountToday = 22;
            shop.StressSum = 0;
            shop.StressTrips = 0;
            var next = PlanDay(tower.State, Tuesday);
            var nextFood = VenueOf(next, tower.Food);
            Assert.Equal(0, nextFood.CountToday);
            Assert.Equal(37, nextFood.PreviousDayCount);
            Assert.Equal(0, nextFood.StressSum);
            Assert.Equal(0, nextFood.StressTrips);
            Assert.Equal(16, nextFood.Customers.Count);
            Assert.Equal(22, VenueOf(next, tower.Shop).PreviousDayCount);
            Assert.Equal(20, VenueOf(next, tower.Shop).Customers.Count);
        }

        [Fact(DisplayName = "keeps every appearance inside the window, earliest first")]
        public void AppearancesInsideWindow()
        {
            var tower = VenueTower();
            var tuesday = PlanDay(tower.State, Tuesday);
            foreach (var (id, type) in new[] { (tower.Food, "fast-food"), (tower.Restaurant, "restaurant"), (tower.Shop, "retail-shop") })
            {
                var parts = PeopleSchedules.CustomerArrival[type];
                var first = At(Tuesday, 0) + parts[0].From * Calendar.StepsPerMinute;
                var last = At(Tuesday, 0) + (parts[parts.Length - 1].To - 1) * Calendar.StepsPerMinute;
                var steps = VenueOf(tuesday, id).Customers;
                Assert.Equal(steps.OrderBy(value => value), steps);
                foreach (var appears in steps)
                {
                    Assert.True(appears >= first);
                    Assert.True(appears <= last);
                    Assert.Equal(0, appears % Calendar.StepsPerMinute);
                }
            }
        }

        private const int VenuesPerType = 10;

        private static TowerState ManyVenues(double seed)
        {
            var plan = TowerBuilder.PlainTowerPlan(VisitedTypes.Length * VenuesPerType + 1, 0, 60);
            plan.Seed = seed;
            for (var typeIndex = 0; typeIndex < VisitedTypes.Length; typeIndex++)
            {
                for (var index = 0; index < VenuesPerType; index++)
                {
                    plan.Units.Add(new PlannedUnit { Type = VisitedTypes[typeIndex], X = 0, Level = typeIndex * VenuesPerType + index + 2 });
                }
            }
            var built = TowerBuilder.BuildTower(plan);
            foreach (var id in built.UnitIds)
            {
                if (built.State.Units[id].Type == "retail-shop") LetShop(built.State, id);
            }
            return built.State;
        }

        [Fact(DisplayName = "matches every window share within 3 points and the expected counts")]
        public void ArrivalSpread()
        {
            var minutesByType = new Dictionary<string, List<double>>();
            for (var seed = 1; seed <= 5; seed++)
            {
                var tower = PlanDay(ManyVenues(seed), Tuesday);
                foreach (var unit in tower.Units.Values)
                {
                    var minutes = (unit.Venue?.Customers ?? new List<double>()).Select(appears => (appears - At(Tuesday, 0)) / Calendar.StepsPerMinute);
                    if (!minutesByType.TryGetValue(unit.Type, out var list)) minutesByType[unit.Type] = list = new List<double>();
                    list.AddRange(minutes);
                }
            }
            foreach (var type in VisitedTypes)
            {
                var minutes = minutesByType.TryGetValue(type, out var found) ? found : new List<double>();
                var expectedCount = 20 * VenuesPerType * 5;
                Assert.True(Math.Abs(minutes.Count - expectedCount) <= expectedCount * 0.05);
                foreach (var part in PeopleSchedules.CustomerArrival[type])
                {
                    var inPart = minutes.Count(minute => minute >= part.From && minute < part.To);
                    var share = (double)inPart / minutes.Count * 100;
                    Assert.True(Math.Abs(share - part.Weight) <= 3, type + " " + part.From);
                }
            }
        }

        private static (TowerState State, string Id) StreetVenue(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(1, 0, 80);
            plan.Units.Add(new PlannedUnit { Type = type, X = 30, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            var id = built.UnitIds[0];
            if (type == "retail-shop") LetShop(built.State, id);
            return (built.State, id);
        }

        private static int CustomersIn(TowerState tower) => tower.People.Kind.Count(kind => kind == CustomerKind);

        private static StepResult Run(TowerState state, int steps) => Step.Run(state, Array.Empty<QueuedCommand>(), steps);

        [Fact(DisplayName = "come only while the venue is open and all leave by the end of the day")]
        public void ComeWhileOpen()
        {
            var (state, id) = StreetVenue("fast-food");
            state.Step = At(Tuesday, 0) - 1;
            var tower = Run(state, 1).State;
            Assert.Equal(20, VenueOf(tower, id).Customers.Count);

            var countedAt = new List<double>();
            while (tower.Step < At(Tuesday, 23, 59))
            {
                var before = VenueOf(tower, id).CountToday;
                tower = Run(tower, StepsPerMinute).State;
                var minute = (tower.Step % Clock.StepsPerDay) / Calendar.StepsPerMinute;
                for (var count = before; count < VenueOf(tower, id).CountToday; count++) countedAt.Add(minute);
            }
            // Customers walk in from the map edge, up to about an hour from the right side, so the last
            // ones can reach the venue after it has closed at 20:00.
            Assert.True(countedAt.Count >= 17);
            Assert.True(countedAt.Count <= 20);
            foreach (var minute in countedAt)
            {
                Assert.True(minute >= 8 * 60);
                Assert.True(minute <= 20 * 60);
            }
            Assert.Equal(0, CustomersIn(tower));

            tower = Run(tower, StepsPerMinute).State;
            Assert.Equal(countedAt.Count, VenueOf(tower, id).PreviousDayCount);
            Assert.Equal(0, VenueOf(tower, id).CountToday);
        }

        [Fact(DisplayName = "leave without a visit when they arrive after closing")]
        public void LeaveAfterClosing()
        {
            var (state, id) = StreetVenue("fast-food");
            state.Step = At(Tuesday, 19, 59);
            VenueOf(state, id).Customers = new List<double> { At(Tuesday, 20) };
            var tower = Run(state, 30 * StepsPerMinute).State;
            Assert.Equal(0, VenueOf(tower, id).CountToday);
            Assert.Equal(0, CustomersIn(tower));
        }

        private static (TowerState State, string Id) ShopWithCustomersInside(int inside)
        {
            var (state, id) = StreetVenue("retail-shop");
            state.Step = At(Tuesday, 11, 59);
            for (var index = 0; index < inside; index++)
            {
                var personId = People.AddPerson(state, new NewPerson { Kind = "customer", HomeUnit = Units.UnitNumber(id), Level = 1, Column = 35 });
                var slot = People.SlotOfPerson(state.People, personId);
                state.People.Trip[slot] = VenueVisitors.EncodeCustomerTrip(new CustomerTrip("atVenue", CustomerEntrance.Street(false)));
                state.People.DueStep[slot] = At(Tuesday, 18);
            }
            VenueOf(state, id).Customers = new List<double> { At(Tuesday, 12) };
            return (state, id);
        }

        [Fact(DisplayName = "are turned away by a full venue")]
        public void TurnedAwayWhenFull()
        {
            var (state, id) = ShopWithCustomersInside(25);
            var tower = Run(state, 30 * StepsPerMinute).State;
            Assert.Equal(0, VenueOf(tower, id).CountToday);
            Assert.Equal(25, CustomersIn(tower));
        }

        [Fact(DisplayName = "go in when one place is left, and record the trip stress")]
        public void GoInWithOnePlaceLeft()
        {
            var (state, id) = ShopWithCustomersInside(24);
            // The customer walks in from the map edge first, about an hour at most.
            var tower = Run(state, 90 * StepsPerMinute).State;
            Assert.Equal(1, VenueOf(tower, id).CountToday);
            Assert.Equal(1, VenueOf(tower, id).StressTrips);
            Assert.Equal(25, CustomersIn(tower));
        }

        [Fact(DisplayName = "count toward the shop's week, so a street shop they visit stays past its first week", Skip = "Task 13: the weekly lease check belongs to the leases system")]
        public void CountTowardShopWeek()
        {
            var (state, id) = StreetVenue("retail-shop");
            state.Units[id].Lease = new Lease { AnchorStep = At(Tuesday, 0), NextDueStep = At(Tuesday + 7, 0), WeekVisits = 0, Rent = 10_000 };
            state.Step = At(Tuesday, 0) - 1;
            var beforeCheck = Run(state, 7 * (int)Clock.StepsPerDay).State;
            var weekVisits = beforeCheck.Units[id].Lease?.WeekVisits ?? 0;
            Assert.True(weekVisits >= 70);

            var result = Run(beforeCheck, 1);
            var lease = result.State.Units[id].Lease!;
            Assert.Equal(At(Tuesday + 14, 0), lease.NextDueStep);
            Assert.Equal(0, lease.WeekVisits);
            Assert.Empty(result.Events.OfType<LeaseEndedEvent>());
        }

        [Fact(DisplayName = "file their trips to a shop door in the shop ledger, even when turned away")]
        public void FileTripsInShopLedger()
        {
            var (state, id) = StreetVenue("retail-shop");
            state.Step = At(Tuesday, 0) - 1;
            var tower = Run(state, (int)Clock.StepsPerDay).State;
            Assert.Equal(20, VenueOf(tower, id).CountToday);
            Assert.Equal(2 * 20, tower.UnitLedger[id].Count);

            var full = ShopWithCustomersInside(25);
            var turnedAway = Run(full.State, 30 * StepsPerMinute).State;
            Assert.Equal(0, VenueOf(turnedAway, full.Id).CountToday);
            Assert.Equal(2, turnedAway.UnitLedger[full.Id].Count);
        }

        [Fact(DisplayName = "file nothing in the ledger of a food venue")]
        public void NothingInFoodLedger()
        {
            var (state, id) = StreetVenue("fast-food");
            state.Step = At(Tuesday, 0) - 1;
            var tower = Run(state, (int)Clock.StepsPerDay).State;
            Assert.False(tower.UnitLedger.ContainsKey(id));
        }

        [Fact(DisplayName = "stay the venue time and then leave the tower")]
        public void StayThenLeave()
        {
            var (state, id) = StreetVenue("restaurant");
            state.Step = At(Tuesday, 17, 59);
            VenueOf(state, id).Customers = new List<double> { At(Tuesday, 18) };
            var inside = Run(state, 50 * StepsPerMinute).State;
            Assert.Equal(1, VenueOf(inside, id).CountToday);
            Assert.Equal(1, CustomersIn(inside));
            var gone = Run(inside, 30 * StepsPerMinute).State;
            Assert.Equal(0, CustomersIn(gone));
        }

        private const double StationX = 10;
        private static readonly double StationLastColumn = StationX + Balance.UnitCatalog["subway-station"].Width - 1;
        private const double LobbyRight = 80;
        private const int Burst = 200;

        private static (TowerState State, string Food) SubwayTower(double seed = 1, bool station = true, bool reachable = true)
        {
            var plan = TowerBuilder.PlainTowerPlan(1, 0, LobbyRight);
            plan.Seed = seed;
            plan.Floors = new List<PlannedFloors> { new PlannedFloors { From = -9, To = -1, X0 = 0, X1 = LobbyRight } };
            plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 40, Level = 1 });
            if (station) plan.Units.Add(new PlannedUnit { Type = "subway-station", X = StationX, Level = -9 });
            if (reachable) plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = -7, Top = 1 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0]);
        }

        private static readonly Engine AppearOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Customers.CreateCustomers().System }));

        private sealed class Arrival : IEquatable<Arrival>
        {
            public CustomerEntrance Entrance = null!;
            public double Level;
            public double Column;

            public bool Equals(Arrival? other) =>
                other != null && Entrance.Equals(other.Entrance) && Level == other.Level && Column == other.Column;

            public override bool Equals(object? obj) => Equals(obj as Arrival);

            public override int GetHashCode() => (Entrance, Level, Column).GetHashCode();
        }

        /// <summary>Sends `Burst` customers at 12:00 and reports where each one appeared.</summary>
        private static List<Arrival> BurstArrivals(double seed = 1, bool station = true, bool reachable = true)
        {
            var (state, food) = SubwayTower(seed, station, reachable);
            state.Step = At(Tuesday, 12) - 1;
            VenueOf(state, food).Customers = Enumerable.Repeat(At(Tuesday, 12), Burst).ToList();
            var tower = AppearOnly.Step(state, Array.Empty<QueuedCommand>(), 1).State;
            var arrivals = new List<Arrival>();
            for (var slot = 0; slot < tower.People.Id.Count; slot++)
            {
                var trip = VenueVisitors.CustomerTripAt(tower.People, slot);
                if (trip == null) continue;
                arrivals.Add(new Arrival { Entrance = trip.Entrance, Level = tower.People.Level[slot], Column = tower.People.Column[slot] });
            }
            return arrivals;
        }

        [Fact(DisplayName = "brings a quarter of customers by subway, at level -7 inside the station")]
        public void QuarterBySubway()
        {
            var arrivals = new[] { 1, 2, 3, 4, 5 }.SelectMany(seed => BurstArrivals(seed)).ToList();
            Assert.Equal(5 * Burst, arrivals.Count);
            var bySubway = arrivals.Where(arrival => arrival.Entrance.Kind == "subway").ToList();
            var share = (double)bySubway.Count / arrivals.Count * 100;
            Assert.True(Math.Abs(share - 25) <= 3);
            foreach (var arrival in bySubway)
            {
                Assert.Equal(-7, arrival.Level);
                Assert.True(arrival.Column >= StationX);
                Assert.True(arrival.Column <= StationLastColumn);
            }
            foreach (var arrival in arrivals.Where(each => each.Entrance.Kind == "street"))
            {
                Assert.Equal(1, arrival.Level);
                // Street customers appear at the map edge on the side of their lobby end.
                Assert.Contains(arrival.Column, new[] { 0, Levels.LastColumn });
            }
        }

        [Fact(DisplayName = "gives the same arrivals for the same seed")]
        public void SameSeedSameArrivals() => Assert.Equal(BurstArrivals(3), BurstArrivals(3));

        [Fact(DisplayName = "never uses the subway in a tower without a station")]
        public void NoStationNoSubway()
        {
            var arrivals = BurstArrivals(station: false);
            Assert.Equal(Burst, arrivals.Count);
            Assert.True(arrivals.All(arrival => arrival.Entrance.Kind == "street"));
        }

        [Fact(DisplayName = "switches everyone to the street when the station has no route")]
        public void NoRouteToStreet()
        {
            var arrivals = BurstArrivals(reachable: false);
            Assert.Equal(Burst, arrivals.Count);
            Assert.True(arrivals.All(arrival => arrival.Level == 1));
        }

        private sealed class DayOfCustomers
        {
            public Dictionary<double, List<CustomerEntrance>> Entrances = new Dictionary<double, List<CustomerEntrance>>();
            public Dictionary<double, (double Level, double Column)> Exits = new Dictionary<double, (double Level, double Column)>();
            public int FailedSearches;
            public string Food = "";
            public TowerState Tower = null!;
        }

        /// <summary>Runs a whole Tuesday minute by minute and follows every customer.</summary>
        private static DayOfCustomers RunDay(bool reachable = true)
        {
            var (state, food) = SubwayTower(reachable: reachable);
            state.Step = At(Tuesday, 0) - 1;
            var day = new DayOfCustomers { Food = food };
            var tower = Run(state, 1).State;
            while (tower.Step < At(Tuesday, 23, 59))
            {
                var result = Run(tower, StepsPerMinute);
                tower = result.State;
                day.FailedSearches += result.Events.OfType<RouteSearchFailedEvent>().Count();
                var pool = tower.People;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    var trip = VenueVisitors.CustomerTripAt(pool, slot);
                    if (trip == null) continue;
                    var id = pool.Id[slot];
                    if (!day.Entrances.TryGetValue(id, out var seen)) day.Entrances[id] = seen = new List<CustomerEntrance>();
                    seen.Add(trip.Entrance);
                    if (trip.Phase == "leaving") day.Exits[id] = (pool.TrekLevel[slot], pool.TrekColumn[slot]);
                }
            }
            day.Tower = tower;
            return day;
        }

        [Fact(DisplayName = "lets each customer leave by the entrance they came in by")]
        public void LeaveByEntrance()
        {
            var day = RunDay();
            var leftBySubway = day.Exits.Keys.Where(id => day.Entrances[id][0].Kind == "subway").ToList();
            Assert.NotEmpty(leftBySubway);
            foreach (var entry in day.Entrances)
            {
                var first = entry.Value[0];
                foreach (var entrance in entry.Value) Assert.Equal(first, entrance);
                if (!day.Exits.TryGetValue(entry.Key, out var exit)) continue;
                if (first.Kind == "subway") Assert.Equal((-7.0, first.Column), exit);
                else Assert.Equal((1.0, first.OnRight ? LobbyRight : 0), exit);
            }
        }

        [Fact(DisplayName = "sends everyone by the street with no extra stress when the station has no route")]
        public void StreetWithoutExtraStress()
        {
            var day = RunDay(reachable: false);
            Assert.Equal(24, day.Entrances.Count);
            foreach (var seen in day.Entrances.Values) Assert.True(seen.All(entrance => entrance.Kind == "street"));
            Assert.Equal(0, day.FailedSearches);
            var venue = VenueOf(day.Tower, day.Food);
            // A customer who walks in from the map edge late in the day can reach a closed venue.
            Assert.True(venue.CountToday >= 22);
            Assert.True(venue.CountToday <= 24);
            Assert.True(venue.StressSum / venue.CountToday < Balance.StressNoRoute);
        }
    }
}

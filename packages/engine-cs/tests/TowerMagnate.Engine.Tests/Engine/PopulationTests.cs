using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class PopulationTests
    {
        private const double SlotWidth = 32;
        private const double Wednesday = 2;
        private const double Thursday = 3;
        private const double StepsPerWeek = 7 * Clock.StepsPerDay;

        private static double At(double day, double hour) => day * Clock.StepsPerDay + hour * Calendar.StepsPerHour;

        private static (TowerState State, List<string> Ids) TowerWithUnits(params string[] types)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, Math.Max(1, types.Length) * SlotWidth);
            for (var index = 0; index < types.Length; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = types[index], X = index * SlotWidth, Level = 2 });
            }
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds);
        }

        private static Unit UnitOf(TowerState state, string id) => state.Units[id];

        private static void Lease(TowerState state, string id) =>
            UnitOf(state, id).Lease = new Lease { AnchorStep = 0, NextDueStep = StepsPerWeek, WeekVisits = 0, Rent = 10_000 };

        private static void Sell(TowerState state, string id) =>
            UnitOf(state, id).Sale = new CondoSale { Price = 150_000, AnchorStep = 0, NextEvaluationStep = 4 * StepsPerWeek };

        private static HotelRoom Stay() => new HotelRoom
        {
            State = "occupied",
            StayEndStep = At(Thursday, 10),
            CheckInStep = null,
            PaidRatio = null,
            ArrivalStep = null,
            RollDue = false,
            DirtyChecks = 0,
        };

        private static void Occupy(TowerState state, string id) => UnitOf(state, id).Hotel = Stay();

        private static void SetPreviousDayCount(TowerState state, string id, double count)
        {
            var venue = UnitOf(state, id).Venue;
            if (venue == null) throw new InvalidOperationException("No venue counts on " + id);
            venue.PreviousDayCount = count;
        }

        private static void Demolish(TowerState state, IEnumerable<string> ids)
        {
            var gone = new HashSet<string>(ids);
            var kept = new JsRecord<Unit>();
            foreach (var entry in state.Units.Entries.ToList())
            {
                if (!gone.Contains(entry.Key)) kept.Set(entry.Key, entry.Value);
            }
            state.Units = kept;
        }

        private static void AssertBreakdown(double offices, double condos, double hotel, double venues, double total, PopulationBreakdown actual) =>
            Assert.Equal(new PopulationBreakdown { Offices = offices, Condos = condos, Hotel = hotel, Venues = venues, Total = total }, actual);

        /// <summary>A copy of `template` under a new unit id; the TS test uses structuredClone.</summary>
        private static Unit CopyOf(Unit template) =>
            JsonConvert.DeserializeObject<Unit>(JsonConvert.SerializeObject(template, Serialization.Settings), Serialization.Settings)!;

        /// <summary>Copies `template` under `count` new unit ids, so large towers stay cheap to build.</summary>
        private static void AddCopies(TowerState state, Unit template, int count, Action<Unit> edit)
        {
            var start = state.Units.Count + 1_000;
            for (var index = 0; index < count; index++)
            {
                var unit = CopyOf(template);
                unit.Id = "u" + (start + index);
                edit(unit);
                state.Units.Set(unit.Id, unit);
            }
        }

        [Fact(DisplayName = "is 0 for an empty tower")]
        public void ZeroForEmptyTower() =>
            Assert.Equal(0, Population.PopulationOf(TowerWithUnits().State).Total);

        [Fact(DisplayName = "does not count an office without a tenant")]
        public void NoOfficeWithoutTenant() =>
            Assert.Equal(0, Population.PopulationOf(TowerWithUnits("office").State).Offices);

        [Fact(DisplayName = "counts 6 for each office with a tenant and nothing for a shop tenant")]
        public void CountsSixPerOffice()
        {
            var (state, ids) = TowerWithUnits("office", "office", "retail-shop");
            foreach (var id in ids) Lease(state, id);
            AssertBreakdown(12, 0, 0, 0, 12, Population.PopulationOf(state));
        }

        // TS steps the same untouched state more than once; the C# step changes its input in place, so
        // each run below steps a copy.
        private static TowerState RunCopy(Engine engine, TowerState state, double steps) =>
            engine.Step(state.Clone(), Array.Empty<QueuedCommand>(), (int)steps).State;

        [Fact(DisplayName = "changes at the exact step of move-in")]
        public void ChangesAtMoveIn()
        {
            var (state, ids) = TowerWithUnits("office");
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new SimulationSystem[]
                {
                    context =>
                    {
                        if (context.State.Step == 5) Leases.MoveInTenant(context, ids[0]);
                    },
                    Leases.CreateLeaseSystem(),
                }));
            Assert.Equal(0, Population.PopulationOf(RunCopy(engine, state, 4)).Total);
            Assert.Equal(6, Population.PopulationOf(RunCopy(engine, state, 5)).Total);
        }

        [Fact(DisplayName = "drops an office when its unit is demolished")]
        public void DropsDemolishedOffice()
        {
            var (state, ids) = TowerWithUnits("office", "office");
            foreach (var id in ids) Lease(state, id);
            Demolish(state, new[] { ids[0] });
            Assert.Equal(6, Population.PopulationOf(state).Total);
        }

        private const double SaleStep = 1_000;
        private const double EvaluationStep = SaleStep + 4 * StepsPerWeek;

        private static (TowerState State, Engine Engine) CondoRun()
        {
            var (state, ids) = TowerWithUnits("condo", "condo");
            var condoId = ids[0];
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new SimulationSystem[]
                {
                    context =>
                    {
                        if (context.State.Step == SaleStep) Condos.SellCondo(context, condoId);
                    },
                    Condos.CreateCondoSystem((_, _) => "poor"),
                }));
            return (state, engine);
        }

        [Fact(DisplayName = "counts 3 for a sold condo from the sale step and nothing for one for sale")]
        public void CountsSoldCondo()
        {
            var (state, engine) = CondoRun();
            Assert.Equal(0, Population.PopulationOf(RunCopy(engine, state, SaleStep - 1)).Condos);
            Assert.Equal(3, Population.PopulationOf(RunCopy(engine, state, SaleStep)).Condos);
        }

        [Fact(DisplayName = "drops the condo at the exact step of the buyback")]
        public void DropsCondoAtBuyback()
        {
            var (state, engine) = CondoRun();
            Assert.Equal(3, Population.PopulationOf(RunCopy(engine, state, EvaluationStep - 1)).Condos);
            Assert.Equal(0, Population.PopulationOf(RunCopy(engine, state, EvaluationStep)).Condos);
        }

        [Fact(DisplayName = "counts the party size of each room type: single 1, double 2, suite 2")]
        public void CountsPartySize()
        {
            var (state, ids) = TowerWithUnits("single-room", "double-room", "suite");
            foreach (var id in ids) Occupy(state, id);
            Assert.Equal(5, Population.PopulationOf(state).Hotel);
        }

        [Fact(DisplayName = "does not count clean or dirty rooms")]
        public void NoCleanOrDirtyRooms()
        {
            var (state, _) = TowerWithUnits("single-room", "double-room", "suite");
            var rooms = state.Units.Values.Where(unit => unit.Hotel != null).ToList();
            if (rooms.Count > 1) rooms[1].Hotel!.State = "dirty";
            Assert.Equal(0, Population.PopulationOf(state).Hotel);
        }

        private static double SeedDrawingOneNight()
        {
            for (var seed = 0; seed < 1_000; seed++)
            {
                if (Hotel.DrawStayNights(Rng.CreateRng(seed)) == 1) return seed;
            }
            throw new InvalidOperationException("No seed draws a 1-night stay first");
        }

        [Fact(DisplayName = "counts a double from its check-in step until its drawn check-out time on the check-out day")]
        public void CountsDoubleFromCheckIn()
        {
            var (state, ids) = TowerWithUnits("double-room");
            var roomId = ids[0];
            var checkInStep = At(Wednesday, 15);
            state.Rng = Rng.CreateRng(SeedDrawingOneNight());
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new SimulationSystem[]
                {
                    context =>
                    {
                        if (context.State.Step == checkInStep) Hotel.CheckIn(context, roomId);
                    },
                    Hotel.CreateHotelSystem(),
                }));
            double HotelAt(double step) => Population.PopulationOf(RunCopy(engine, state, step)).Hotel;

            Assert.Equal(0, HotelAt(checkInStep - 1));
            Assert.Equal(2, HotelAt(checkInStep));
            var checkOut = RunCopy(engine, state, checkInStep - state.Step).Units[roomId].Hotel!.StayEndStep!.Value;
            Assert.True(checkOut >= At(Thursday, 7));
            Assert.True(checkOut <= At(Thursday, 10));
            Assert.Equal(2, HotelAt(checkOut - 1));
            Assert.Equal(0, HotelAt(checkOut));
        }

        [Fact(DisplayName = "counts the previous-day count of fast foods, restaurants and retail shops only")]
        public void CountsPreviousDayCount()
        {
            var types = new[] { "fast-food", "restaurant", "retail-shop", "cinema", "party-hall" };
            var (state, ids) = TowerWithUnits(types);
            for (var index = 0; index < ids.Count; index++) SetPreviousDayCount(state, ids[index], 10 * (index + 1));
            Assert.Equal(10 + 20 + 30, Population.PopulationOf(state).Venues);
        }

        private static readonly Engine PlanOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Scheduler.CreateScheduler(new[] { Customers.CreateCustomers().PlanHook }) }));

        private static TowerState RollAt(TowerState state, double day)
        {
            var before = state.Clone();
            before.Step = At(day, 0) - 1;
            return PlanOnly.Step(before, Array.Empty<QueuedCommand>(), 1).State;
        }

        [Fact(DisplayName = "changes at the 00:00 roll to the count of the day that ended")]
        public void ChangesAtMidnightRoll()
        {
            var (state, ids) = TowerWithUnits("retail-shop");
            Lease(state, ids[0]);
            SetPreviousDayCount(state, ids[0], 7);
            var venue = UnitOf(state, ids[0]).Venue;
            if (venue != null) venue.CountToday = 25;
            Assert.Equal(7, Population.PopulationOf(state).Venues);
            Assert.Equal(25, Population.PopulationOf(RollAt(state, Wednesday)).Venues);
        }

        [Fact(DisplayName = "keeps a shop without a tenant at its count until the next 00:00, then counts 0")]
        public void KeepsShopWithoutTenant()
        {
            var (state, ids) = TowerWithUnits("retail-shop");
            SetPreviousDayCount(state, ids[0], 25);
            Assert.Equal(25, Population.PopulationOf(state).Venues);
            Assert.Equal(0, Population.PopulationOf(RollAt(state, Wednesday)).Venues);
        }

        [Fact(DisplayName = "counts 12 + 3 + 2 + 25 = 42 for the QA tower, and 0 once its units are demolished")]
        public void QaTowerExample()
        {
            var (state, ids) = TowerWithUnits("office", "office", "condo", "double-room", "retail-shop");
            Lease(state, ids[0]);
            Lease(state, ids[1]);
            Sell(state, ids[2]);
            Occupy(state, ids[3]);
            Lease(state, ids[4]);
            SetPreviousDayCount(state, ids[4], 25);

            AssertBreakdown(12, 3, 2, 25, 42, Population.PopulationOf(state));
            Demolish(state, ids);
            Assert.Equal(0, Population.PopulationOf(state).Total);
        }

        [Fact(DisplayName = "matches stars 8.1 for every source but the VIP")]
        public void MatchesStarsExample()
        {
            var types = new[] { "office", "condo", "single-room", "double-room", "suite", "fast-food", "restaurant", "retail-shop" };
            var (state, ids) = TowerWithUnits(types);
            var templates = ids.Select(id => CopyOf(UnitOf(state, id))).ToList();
            state.Units = new JsRecord<Unit>();
            var (office, condo, single, @double, suite, fastFood, restaurant, shop) =
                (templates[0], templates[1], templates[2], templates[3], templates[4], templates[5], templates[6], templates[7]);
            Action<Unit> CountOf(double perUnit) => unit =>
            {
                if (unit.Venue != null) unit.Venue.PreviousDayCount = perUnit;
            };
            AddCopies(state, office, 520, unit => unit.Lease = new Lease { AnchorStep = 0, NextDueStep = 1, WeekVisits = 0, Rent = 10_000 });
            AddCopies(state, condo, 300, unit => unit.Sale = new CondoSale { Price = 150_000, AnchorStep = 0, NextEvaluationStep = 1 });
            Action<Unit> stay = unit => unit.Hotel = Stay();
            AddCopies(state, single, 40, stay);
            AddCopies(state, @double, 30, stay);
            AddCopies(state, suite, 11, stay);
            AddCopies(state, fastFood, 20, CountOf(45));
            AddCopies(state, restaurant, 10, CountOf(40));
            AddCopies(state, shop, 30, CountOf(25));

            AssertBreakdown(3_120, 900, 122, 2_050, 6_192, Population.PopulationOf(state));
        }
    }
}

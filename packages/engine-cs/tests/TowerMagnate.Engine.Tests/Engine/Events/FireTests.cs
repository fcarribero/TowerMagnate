using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;
using FireModule = TowerMagnate.Engine.Fire;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>Port of events/fire.test.ts.</summary>
    public class FireTests
    {
        /// <summary>Seed 95 rolls 0 on its first draw of 1 in 84, a hit; seed 1 does not.</summary>
        private const double HitSeed = 95;
        private const double MissSeed = 1;
        private const double ThreePm = 15 * Calendar.StepsPerHour;
        private const double Wednesday = 2;
        private const double Saturday = 5;
        private const double OriginLevel = 40;
        private const double OriginColumn = 150;

        private static double Minutes(double count) => count * Calendar.StepsPerMinute;

        private static TowerState TowerWith(IEnumerable<PlannedUnit> units, double floors = 50, double x0 = 100, double x1 = 259)
        {
            var plan = TowerBuilder.PlainTowerPlan(floors, x0, x1);
            plan.Units.AddRange(units);
            var state = TowerBuilder.BuildTower(plan).State;
            state.Stars = 3;
            return state;
        }

        private static TowerState OfficeAt12() => TowerWith(new[] { new PlannedUnit { Type = "office", Level = 12, X = 120 } });

        private static StepContext AtThreePm(TowerState state, double day = Wednesday)
        {
            state.Step = day * Clock.StepsPerDay + ThreePm;
            return new StepContext(state);
        }

        private static Shared.Fire? FireOf(TowerState state) => state.ActiveEvents.OfType<Shared.Fire>().FirstOrDefault();

        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) => ProgressNews.NewsKeys(events);

        private static string RngJson(RngState rng) => JsonConvert.SerializeObject(rng);

        /// <summary>Runs the events phase alone, one step at a time, keeping every event.</summary>
        private static void Advance(StepContext context, double steps)
        {
            for (var at = 0; at < steps; at++)
            {
                context.State.Step += 1;
                TowerMagnate.Engine.Events.EventsPhase(context);
            }
        }

        /// <summary>A fire lit by hand at the events spec example origin: column 150 on level 40, at 15:00.</summary>
        private static (StepContext Context, Shared.Fire Fire) ExampleFire(TowerState state)
        {
            var context = AtThreePm(state);
            var fire = Decisions.OpenFire(context, OriginLevel)!;
            FireModule.IgniteLevel(context, fire, OriginLevel, OriginColumn, FireCells.NoDamage());
            return (context, fire);
        }

        private static BurningLevel? LevelOf(Shared.Fire fire, double level) =>
            fire.Levels.TryGetValue(JsNumber.ToJsString(level), out var burning) ? burning : null;

        private static double[]? Span(Shared.Fire fire, double level)
        {
            var burning = LevelOf(fire, level);
            return burning == null ? null : new[] { burning.Left.X, burning.Right.X };
        }

        private static string? OccupantKind(TowerState state, double level, double x) => Grid.OccupantAt(state.Grid, level, x)?.Kind;

        [Fact(DisplayName = "opens a fire with the decision, the alert and the origin cell burned on a hit")]
        public void OpensOnHit()
        {
            var state = OfficeAt12();
            state.Rng = Rng.CreateRng(HitSeed);
            var context = AtThreePm(state);
            TowerMagnate.Engine.Events.EventsPhase(context);

            var fire = FireOf(state)!;
            Assert.Equal(12, fire.Level);
            Assert.Equal(new List<string> { "helicopter", "burn" }, fire.Decision.Options);
            Assert.Equal("burn", fire.Decision.DefaultChoice);
            Assert.Equal(state.Step + Calendar.StepsPerHour, fire.Decision.DeadlineStep);
            var origin = LevelOf(fire, 12)!;
            var width = Balance.UnitCatalog["office"].Width;
            Assert.True(origin.IgnitionColumn >= 120);
            Assert.True(origin.IgnitionColumn < 120 + width);
            Assert.Empty(state.Units.Keys);
            Assert.Equal(new List<string> { "news.fire" }, NewsKeys(context.Events));
            Assert.Contains(context.Events.OfType<NewsEvent>(), news => news.Key == "news.fire" && news.Params.Level == 12);
            var disaster = Assert.Single(context.Events.OfType<DisasterEvent>());
            Assert.Equal("fire", disaster.Kind);
            var cell = Assert.Single(disaster.Cells);
            Assert.Equal(12, cell.Level);
            Assert.Equal(120, cell.X0);
            Assert.Equal(120 + width - 1, cell.X1);
        }

        [Fact(DisplayName = "draws and misses on another seed, and rolls only at 15:00")]
        public void MissesAndOnlyAtThree()
        {
            var state = OfficeAt12();
            state.Rng = Rng.CreateRng(MissSeed);
            TowerMagnate.Engine.Events.EventsPhase(AtThreePm(state));
            Assert.Null(FireOf(state));
            Assert.NotEqual(RngJson(Rng.CreateRng(MissSeed)), RngJson(state.Rng));

            var early = OfficeAt12();
            early.Rng = Rng.CreateRng(HitSeed);
            var context = AtThreePm(early);
            early.Step -= 1;
            TowerMagnate.Engine.Events.EventsPhase(context);
            Assert.Equal(RngJson(Rng.CreateRng(HitSeed)), RngJson(early.Rng));
        }

        [Theory(DisplayName = "makes no draw")]
        [InlineData("below 3 stars")]
        [InlineData("with a disaster active")]
        [InlineData("with only a lobby")]
        public void NoDraw(string name)
        {
            var state = OfficeAt12();
            state.Rng = Rng.CreateRng(HitSeed);
            var context = AtThreePm(state);
            switch (name)
            {
                case "below 3 stars":
                    state.Stars = 2;
                    break;
                case "with a disaster active":
                    Decisions.OpenFire(new StepContext(state), 12);
                    break;
                default:
                    state.Units = new JsRecord<Unit>();
                    break;
            }
            var before = state.ActiveEvents.Count;
            TowerMagnate.Engine.Events.EventsPhase(context);
            Assert.Equal(RngJson(Rng.CreateRng(HitSeed)), RngJson(state.Rng));
            Assert.Equal(before, state.ActiveEvents.Count);
        }

        [Fact(DisplayName = "makes no draw on the day of a wedding attempt, even after its guests left")]
        public void NoDrawOnWeddingDay()
        {
            var state = OfficeAt12();
            state.Rng = Rng.CreateRng(HitSeed);
            state.Wedding = null;
            state.LastWeddingDay = Saturday;
            TowerMagnate.Engine.Events.EventsPhase(AtThreePm(state, Saturday));
            Assert.Equal(RngJson(Rng.CreateRng(HitSeed)), RngJson(state.Rng));
            Assert.Null(FireOf(state));
        }

        [Fact(DisplayName = "rolls the day after a wedding attempt")]
        public void RollsDayAfterWedding()
        {
            var state = OfficeAt12();
            state.Rng = Rng.CreateRng(HitSeed);
            state.LastWeddingDay = Saturday - 1;
            TowerMagnate.Engine.Events.EventsPhase(AtThreePm(state, Saturday));
            Assert.NotNull(FireOf(state));
        }

        [Fact(DisplayName = "still rolls on a weekend at 5 stars with a cathedral when no attempt was made")]
        public void RollsWithCathedral()
        {
            var state = OfficeAt12();
            var office = state.Units.Values.First();
            var cathedral = JsonConvert.DeserializeObject<Unit>(JsonConvert.SerializeObject(office, Serialization.Settings), Serialization.Settings)!;
            cathedral.Id = "u900";
            cathedral.Type = "cathedral";
            cathedral.Level = 101;
            state.Units.Set("u900", cathedral);
            state.Stars = 5;
            state.Rng = Rng.CreateRng(HitSeed);
            TowerMagnate.Engine.Events.EventsPhase(AtThreePm(state, Saturday));
            Assert.NotNull(FireOf(state));
        }

        [Fact(DisplayName = "counts only units from level 2 to 100 on a floor of 32 structure columns or more")]
        public void Candidates()
        {
            var wide = TowerWith(new[]
            {
                new PlannedUnit { Type = "office", Level = 12, X = 120 },
                new PlannedUnit { Type = "office", Level = 3, X = 100 },
            });
            Assert.Equal(new double[] { 12, 3 }, FireModule.FireCandidates(wide).Select(unit => unit.Level).ToArray());

            var narrow = TowerWith(new[] { new PlannedUnit { Type = "office", Level = 5, X = 100 } }, 10, 100, 130);
            Assert.Empty(FireModule.FireCandidates(narrow));
            var justWide = TowerWith(new[] { new PlannedUnit { Type = "office", Level = 5, X = 100 } }, 10, 100, 131);
            Assert.Single(FireModule.FireCandidates(justWide));
        }

        [Fact(DisplayName = "moves each front one column a minute, burning empty structure to ruins")]
        public void FrontsMove()
        {
            var (context, fire) = ExampleFire(TowerWith(new PlannedUnit[0]));
            Advance(context, Minutes(1) - 1);
            Assert.Equal(new double[] { 150, 150 }, Span(fire, OriginLevel));
            Advance(context, 1);
            Assert.Equal(new double[] { 149, 151 }, Span(fire, OriginLevel));
            Advance(context, Minutes(6));
            Assert.Equal(new double[] { 143, 157 }, Span(fire, OriginLevel));
            for (var x = 143; x <= 157; x++) Assert.Equal("ruins", OccupantKind(context.State, OriginLevel, x));
            Assert.Null(Grid.OccupantAt(context.State.Grid, OriginLevel, 142));
        }

        [Fact(DisplayName = "reports the cells that became ruins once per step")]
        public void ReportsCells()
        {
            var (context, _) = ExampleFire(TowerWith(new PlannedUnit[0]));
            Advance(context, Minutes(1));
            var disaster = Assert.Single(context.Events.OfType<DisasterEvent>());
            Assert.Equal(context.State.Step, disaster.Step);
            Assert.Equal("fire", disaster.Kind);
            Assert.Equal(
                TestJson.Canonical(new[] { new { level = 40, x0 = 149, x1 = 149 }, new { level = 40, x0 = 151, x1 = 151 } }),
                TestJson.Canonical(disaster.Cells));
        }

        [Fact(DisplayName = "destroys a unit it reaches with no refund and the unit earns nothing again")]
        public void DestroysUnit()
        {
            var state = TowerWith(new[] { new PlannedUnit { Type = "office", Level = OriginLevel, X = 160 } });
            var officeId = state.Units.Keys.First();
            People.AddPeopleForUnit(state, officeId);
            var money = state.Money;
            var (context, _) = ExampleFire(state);
            Advance(context, Minutes(10));
            Assert.False(state.Units.ContainsKey(officeId));
            Assert.Equal(money, state.Money);
            var width = Balance.UnitCatalog["office"].Width;
            for (var x = 160; x < 160 + width; x++) Assert.Equal("ruins", OccupantKind(state, OriginLevel, x));
            Assert.Empty(People.ListPeople(state.People));
        }

        [Fact(DisplayName = "lights the level above at exactly 30 minutes, at the burned column nearest the origin")]
        public void LightsLevelAbove()
        {
            var state = TowerWith(new PlannedUnit[0]);
            var (context, fire) = ExampleFire(state);
            Advance(context, Minutes(30) - 1);
            Assert.Null(LevelOf(fire, 41));
            Advance(context, 1);
            var above = LevelOf(fire, 41)!;
            Assert.Equal(state.Step, above.IgnitionStep);
            Assert.Equal(150, above.IgnitionColumn);
        }

        private static IEnumerable<StructureSpan> Cut(StructureSpan span, double x)
        {
            if (x < span.X0 || x > span.X1)
            {
                yield return span;
                yield break;
            }
            if (span.X0 < x) yield return new StructureSpan { Kind = span.Kind, X0 = span.X0, X1 = x - 1 };
            if (x < span.X1) yield return new StructureSpan { Kind = span.Kind, X0 = x + 1, X1 = span.X1 };
        }

        [Fact(DisplayName = "climbs to the burned column nearest the origin with structure above, the lower on a tie")]
        public void ClimbsToNearestColumn()
        {
            var state = TowerWith(new PlannedUnit[0]);
            var (context, fire) = ExampleFire(state);
            foreach (var x in new double[] { 148, 149, 150, 151, 152 })
            {
                if (state.Grid.Levels.TryGetValue("41", out var row)) row.Structure = row.Structure.SelectMany(span => Cut(span, x)).ToList();
            }
            Advance(context, Minutes(30));
            Assert.Equal(147, LevelOf(fire, 41)?.IgnitionColumn);
        }

        [Fact(DisplayName = "never climbs above level 100")]
        public void NeverAbove100()
        {
            var state = TowerWith(new PlannedUnit[0], 100);
            var context = AtThreePm(state);
            var fire = Decisions.OpenFire(context, 100)!;
            FireModule.IgniteLevel(context, fire, 100, OriginColumn, FireCells.NoDamage());
            Advance(context, Minutes(31));
            Assert.Equal(new[] { "100" }, fire.Levels.Keys.ToArray());
        }

        [Fact(DisplayName = "helicopter charges $500,000, puts every level out and keeps the ruins")]
        public void Helicopter()
        {
            var state = TowerWith(new PlannedUnit[0]);
            var (context, fire) = ExampleFire(state);
            Advance(context, Minutes(10));
            var money = state.Money;
            var answer = Decisions.AnswerDecision(state, fire.Id, "helicopter");
            Assert.True(answer.Ok);
            Assert.Equal(Balance.HelicopterCost, answer.Cost);
            Assert.Null(answer.Error);
            Assert.Equal(money - Balance.HelicopterCost, state.Money);
            context.Events.Clear();
            Advance(context, 1);
            Assert.Null(FireOf(state));
            Assert.Equal(new List<string> { "news.fireHelicopter" }, NewsKeys(context.Events));
            Assert.Equal("ruins", OccupantKind(state, OriginLevel, 140));
            Assert.Null(Grid.OccupantAt(state.Grid, OriginLevel, 139));
        }

        [Fact(DisplayName = "a later helicopter saves less")]
        public void LaterHelicopterSavesLess()
        {
            int RuinsAfter(double answerMinute)
            {
                var state = TowerWith(new PlannedUnit[0]);
                var (context, fire) = ExampleFire(state);
                Advance(context, Minutes(answerMinute));
                Decisions.AnswerDecision(state, fire.Id, "helicopter");
                Advance(context, 1);
                return state.Grid.Levels.TryGetValue(JsNumber.ToJsString(OriginLevel), out var row) ? row.Occupants.Count : 0;
            }
            Assert.Equal(21, RuinsAfter(10));
            Assert.True(RuinsAfter(55) > RuinsAfter(10));
        }

        [Fact(DisplayName = "events 13.4: with no security it burns levels 40 to 47 and goes out at 19:00")]
        public void BurnsWithoutSecurity()
        {
            var state = TowerWith(new PlannedUnit[0]);
            var (context, fire) = ExampleFire(state);
            void ExpectFront(FireFront front, double x, bool isOut)
            {
                Assert.Equal(x, front.X);
                Assert.Equal(isOut, front.Out);
            }
            Advance(context, Minutes(50));
            ExpectFront(LevelOf(fire, 40)!.Left, 100, false);
            Advance(context, Minutes(1));
            ExpectFront(LevelOf(fire, 40)!.Left, 100, true);
            Advance(context, Minutes(58));
            ExpectFront(LevelOf(fire, 40)!.Right, 259, false);
            Advance(context, Minutes(1));
            ExpectFront(LevelOf(fire, 40)!.Right, 259, true);

            var start = fire.StartStep;
            Advance(context, 4 * Calendar.StepsPerHour - (state.Step - start) - 1);
            Assert.Equal(new[] { "40", "41", "42", "43", "44", "45", "46", "47" }, fire.Levels.Keys.ToArray());
            Assert.Equal(start + 7 * 30 * Calendar.StepsPerMinute, LevelOf(fire, 47)!.IgnitionStep);
            context.Events.Clear();
            Advance(context, 1);
            Assert.Null(FireOf(state));
            Assert.Null(LevelOf(fire, 48));
            Assert.Equal(new List<string> { "news.fireOut" }, NewsKeys(context.Events));
        }

        [Fact(DisplayName = "events 13.3: six guards arriving at 15:07:30 put level 40 out at 15:11")]
        public void SixGuards()
        {
            var plan = TowerBuilder.PlainTowerPlan(50, 100, 259);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = 20, X = 100 });
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            state.Stars = 3;
            People.AddPeopleForUnit(state, built.UnitIds[0]);
            Police.SeatShiftOnDuty(state, 6);
            var (context, fire) = ExampleFire(state);
            Advance(context, Minutes(7));
            Assert.Equal(new double[] { 143, 157 }, Span(fire, 40));

            Advance(context, Calendar.StepsPerMinute / 2);
            var pool = state.People;
            var sides = new[] { "left", "right" };
            var guards = People.ListPeople(pool).Take(6).ToList();
            for (var index = 0; index < guards.Count; index++)
            {
                var number = Units.UnitNumber(guards[index].Id);
                var slot = People.SlotOfPerson(pool, number);
                Trek.CancelTrek(context, slot);
                pool.Level[slot] = 40;
                pool.Column[slot] = 142;
                fire.Guards.Set(JsNumber.ToJsString(number), new FireGuard { Level = 40, Side = sides[index % 2], ArrivedStep = state.Step });
            }

            Advance(context, Calendar.StepsPerMinute / 2);
            Assert.Equal(new double[] { 142, 158 }, Span(fire, 40));
            Assert.Equal(3, LevelOf(fire, 40)!.Left.Progress);
            Advance(context, Minutes(2));
            Assert.Equal(new double[] { 140, 160 }, Span(fire, 40));
            context.Events.Clear();
            Advance(context, Minutes(1));
            Assert.Null(FireOf(state));
            var level40 = LevelOf(fire, 40)!;
            Assert.Equal(140, level40.Left.X);
            Assert.True(level40.Left.Out);
            Assert.Equal(160, level40.Right.X);
            Assert.Equal(new List<string> { "news.fireOut" }, NewsKeys(context.Events));
            Assert.Contains(context.Events.OfType<DecisionClosedEvent>(), closed => closed.Choice == "burn");
            Assert.Null(LevelOf(fire, 41));
        }

        private static TowerState FireDay(double seed)
        {
            var state = OfficeAt12();
            state.Rng = Rng.CreateRng(seed);
            state.Step = Wednesday * Clock.StepsPerDay + ThreePm - 1;
            return Step.Run(state, new QueuedCommand[0], (int)Minutes(20)).State;
        }

        [Fact(DisplayName = "the same seed gives the same fire and the same ruins")]
        public void SameSeedSameFire()
        {
            double seed = 1;
            while (!(FireDay(seed).Grid.Levels.TryGetValue("12", out var row) && row.Occupants.Any(span => span.Occupant.Kind == "ruins")))
            {
                seed += 1;
            }
            Assert.Equal(Serialization.SerializeState(FireDay(seed)), Serialization.SerializeState(FireDay(seed)));
            Assert.NotNull(LevelOf(FireOf(FireDay(seed))!, 12));
        }
    }
}

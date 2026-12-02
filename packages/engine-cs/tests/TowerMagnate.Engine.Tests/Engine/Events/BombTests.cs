using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>Port of events/bomb.test.ts.</summary>
    public class BombTests
    {
        /// <summary>Seed 95 rolls 0 on its first draw, a hit; seed 1 does not.</summary>
        private const double HitSeed = 95;
        private const double MissSeed = 1;
        private const double NineAm = 9 * Calendar.StepsPerHour;
        private const double TenAm = 10 * Calendar.StepsPerHour;
        private const double OnePm = 13 * Calendar.StepsPerHour;

        private static TowerState TowerWith(IEnumerable<PlannedUnit> units, double floors = 20, double x0 = 100, double x1 = 199)
        {
            var plan = TowerBuilder.PlainTowerPlan(floors, x0, x1);
            plan.Units.AddRange(units);
            var state = TowerBuilder.BuildTower(plan).State;
            state.Stars = 2;
            return state;
        }

        private static TowerState OfficeTower() => TowerWith(new[] { new PlannedUnit { Type = "office", Level = 5, X = 120 } });

        /// <summary>Unit ids in placing order.</summary>
        private static List<string> UnitIdsOf(TowerState state) => state.Units.Keys.ToList();

        private static StepContext AtStep(TowerState state, double stepOfDay, double day = 1)
        {
            state.Step = day * Clock.StepsPerDay + stepOfDay;
            return new StepContext(state);
        }

        private static BombThreat BombOf(TowerState state) => state.ActiveEvents.OfType<BombThreat>().First();

        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) => ProgressNews.NewsKeys(events);

        private static string RngJson(RngState rng) => JsonConvert.SerializeObject(rng);

        private static StepContext RollAtNine(TowerState state, double seed)
        {
            state.Rng = Rng.CreateRng(seed);
            var context = AtStep(state, NineAm);
            TowerMagnate.Engine.Events.EventsPhase(context);
            return context;
        }

        /// <summary>Opens a threat with the bomb at `bomb` and the clock at `stepOfDay` of day 1.</summary>
        private static BombThreat ThreatAt(TowerState state, double x, double level, double stepOfDay = NineAm)
        {
            var context = AtStep(state, stepOfDay);
            return Decisions.OpenBombThreat(context, 200_000, new BombCell { X = x, Level = level })!;
        }

        private static List<double> CellsOn(IEnumerable<CellRange> cells, double level) =>
            cells.Where(cell => cell.Level == level)
                .SelectMany(cell => Enumerable.Range(0, (int)(cell.X1 - cell.X0 + 1)).Select(i => cell.X0 + i))
                .OrderBy(x => x)
                .ToList();

        private static List<double> Columns(double x0, double x1) =>
            Enumerable.Range(0, (int)(x1 - x0 + 1)).Select(i => x0 + i).ToList();

        private static QueuedCommand Answer(string id, string eventId, string choice) =>
            new QueuedCommand { Id = id, Command = new AnswerEventCommand { EventId = eventId, Choice = choice } };

        private static string? OccupantKind(TowerState state, double level, double x) => Grid.OccupantAt(state.Grid, level, x)?.Kind;

        [Fact(DisplayName = "opens a threat at 09:00 when the seeded roll hits")]
        public void OpensOnHit()
        {
            var state = OfficeTower();
            var context = RollAtNine(state, HitSeed);
            var threat = BombOf(state);
            Assert.Equal(5, threat.Bomb.Level);
            Assert.True(threat.Bomb.X >= 120);
            Assert.True(threat.Bomb.X <= 128);
            Assert.Equal(200_000, threat.Ransom);
            Assert.Equal(state.Step + 360, threat.Decision.DeadlineStep);
            var opened = Assert.IsType<DecisionOpenedEvent>(context.Events[0]);
            Assert.Equal("bomb", opened.Kind);
            Assert.Equal(new List<string> { "news.bombThreat" }, NewsKeys(context.Events));
        }

        [Fact(DisplayName = "opens nothing when the roll misses")]
        public void NothingOnMiss()
        {
            var state = OfficeTower();
            RollAtNine(state, MissSeed);
            Assert.Empty(state.ActiveEvents);
        }

        [Fact(DisplayName = "rolls only at 09:00")]
        public void OnlyAtNine()
        {
            var state = OfficeTower();
            state.Rng = Rng.CreateRng(HitSeed);
            TowerMagnate.Engine.Events.EventsPhase(AtStep(state, NineAm + 1));
            Assert.Empty(state.ActiveEvents);
            Assert.Equal(RngJson(Rng.CreateRng(HitSeed)), RngJson(state.Rng));
        }

        [Theory(DisplayName = "makes no draw")]
        [InlineData("below 2 stars")]
        [InlineData("with a fire active")]
        [InlineData("with only lobbies")]
        public void NoDraw(string name)
        {
            var state = OfficeTower();
            switch (name)
            {
                case "below 2 stars":
                    state.Stars = 1;
                    break;
                case "with a fire active":
                    Decisions.OpenFire(AtStep(state, NineAm), 5);
                    break;
                default:
                    state.Units = new JsRecord<Unit>();
                    break;
            }
            var fireEvents = state.ActiveEvents.Count;
            RollAtNine(state, HitSeed);
            Assert.Equal(RngJson(Rng.CreateRng(HitSeed)), RngJson(state.Rng));
            Assert.Equal(fireEvents, state.ActiveEvents.Count);
        }

        private static Unit CopyUnit(Unit unit, string id, double level, string type)
        {
            var copy = JsonConvert.DeserializeObject<Unit>(JsonConvert.SerializeObject(unit, Serialization.Settings), Serialization.Settings)!;
            copy.Id = id;
            copy.Level = level;
            copy.Type = type;
            return copy;
        }

        [Fact(DisplayName = "never hides the bomb in a lobby or the cathedral")]
        public void NeverInLobbyOrCathedral()
        {
            var state = TowerWith(new[] { new PlannedUnit { Type = "office", Level = 3, X = 150 } });
            var office = state.Units[UnitIdsOf(state)[0]];
            state.Units.Set("u900", CopyUnit(office, "u900", 7, "lobby"));
            state.Units.Set("u901", CopyUnit(office, "u901", 8, "cathedral"));
            for (var seed = 1; seed <= 30; seed++)
            {
                state.ActiveEvents = new List<ActiveEvent>();
                state.Rng = Rng.CreateRng(seed);
                var threat = Bomb.OpenRandomBombThreat(AtStep(state, NineAm))!;
                Assert.Equal(3, threat.Bomb.Level);
            }
        }

        [Theory(DisplayName = "asks a ransom at stars of")]
        [InlineData(2, 200_000)]
        [InlineData(3, 300_000)]
        [InlineData(4, 1_000_000)]
        [InlineData(5, 1_000_000)]
        [InlineData(6, 1_000_000)]
        public void RansomByStars(double stars, double ransom)
        {
            var state = OfficeTower();
            state.Stars = stars;
            RollAtNine(state, HitSeed);
            Assert.Equal(ransom, BombOf(state).Ransom);
        }

        [Fact(DisplayName = "keeps the ransom when the stars change during the threat")]
        public void KeepsRansom()
        {
            var state = OfficeTower();
            RollAtNine(state, HitSeed);
            var id = BombOf(state).Id;
            state.Stars = 4;
            var paid = Step.Run(state, new[] { Answer("c1", id, "pay") }, 0);
            Assert.True(paid.Results[0].Ok);
            Assert.Equal(200_000, paid.Results[0].Cost);
        }

        private static (TowerState State, string Id) Threatened()
        {
            var state = OfficeTower();
            RollAtNine(state, HitSeed);
            return (state, BombOf(state).Id);
        }

        [Fact(DisplayName = "ends the threat at once when the ransom is paid, even with a negative balance")]
        public void PaidWithNegativeBalance()
        {
            var (state, id) = Threatened();
            state.Money = -50_000;
            var before = state.Money;
            var result = Step.Run(state, new[] { Answer("c1", id, "pay") }, 0);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(200_000, result.Results[0].Cost);
            Assert.Equal(before - 200_000, result.State.Money);
            Assert.Empty(result.State.ActiveEvents);
            Assert.Equal(new List<string> { "news.bombPaid" }, NewsKeys(result.Events));
        }

        [Fact(DisplayName = "refuses a security office during the threat and accepts it after the ransom")]
        public void SecurityDuringThreat()
        {
            var (state, id) = Threatened();
            state.Money = 10_000_000;
            QueuedCommand PlaceSecurity() => new QueuedCommand
            {
                Id = "c2",
                Command = new BuildUnitCommand { UnitType = "security", X = 150, Level = 7 },
            };
            var during = Step.Run(state, new[] { PlaceSecurity() }, 0);
            Assert.False(during.Results[0].Ok);
            Assert.Equal("BOMB_EVENT_ACTIVE", during.Results[0].Error);

            var after = Step.Run(state, new[] { Answer("c1", id, "pay"), PlaceSecurity() }, 0);
            Assert.True(after.Results[1].Ok);
        }

        [Fact(DisplayName = "starts the search with news.bombSearch when the player refuses")]
        public void SearchOnRefuse()
        {
            var (state, id) = Threatened();
            var result = Step.Run(state, new[] { Answer("c1", id, "refuse") }, 1);
            Assert.NotNull(BombOf(result.State).Search);
            Assert.Equal(new List<string> { "news.bombSearch" }, NewsKeys(result.Events));
        }

        [Fact(DisplayName = "starts the search at 10:00 when nobody answers")]
        public void SearchAtTen()
        {
            var (state, _) = Threatened();
            var result = Step.Run(state, new QueuedCommand[0], (int)(TenAm - NineAm));
            Assert.Equal(new List<string> { "news.decisionDefault", "news.bombSearch" }, NewsKeys(result.Events));
            Assert.Equal(5, BombOf(result.State).Search?.BombLevel);
        }

        /// <summary>A security office on level 3 and offices on 4 to 8, 64 columns wide, with an elevator.</summary>
        private static (TowerState State, string SecurityId) SecuredTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(8, 0, 63);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = 3, X = 0 });
            for (var level = 4; level <= 8; level++) plan.Units.Add(new PlannedUnit { Type = "office", Level = level, X = 20 });
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 8 });
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            state.Stars = 2;
            var securityId = built.UnitIds[0];
            People.AddPeopleForUnit(state, securityId);
            state.Step = NineAm;
            Police.SeatShiftOnDuty(state, 6);
            return (state, securityId);
        }

        [Fact(DisplayName = "finds the bomb before 13:00, ends the threat and sends every guard back")]
        public void FindsTheBomb()
        {
            var (state, securityId) = SecuredTower();
            ThreatAt(state, 25, 6);
            var unitCount = state.Units.Count;
            var result = Step.Run(state, new QueuedCommand[0], (int)(OnePm - NineAm - 1));
            Assert.Contains("news.bombFound", NewsKeys(result.Events));
            Assert.DoesNotContain(result.Events, engineEvent => engineEvent.Type == "disaster");
            Assert.Empty(result.State.ActiveEvents);
            Assert.Equal(unitCount, result.State.Units.Count);
            var pool = result.State.People;
            var guardHome = People.ParseUnitNumber(securityId);
            for (var slot = 0; slot < People.PeopleCount(pool); slot++)
            {
                if (pool.HomeUnit[slot] != guardHome) continue;
                // Still held by the event: on the way back or already in the office. The others are back on
                // their shift routine, so a patrol may be on any floor.
                if (PolicePhase.PolicePhaseAt(pool, slot) != "summoned") continue;
                Assert.True(pool.Level[slot] == 3 || Trek.IsOnTrek(pool, slot));
            }
        }

        [Fact(DisplayName = "accepts a security office again once the bomb is found")]
        public void SecurityAfterFound()
        {
            var (state, _) = SecuredTower();
            ThreatAt(state, 25, 6);
            var found = Step.Run(state, new QueuedCommand[0], (int)(OnePm - NineAm - 1)).State;
            found.Money = 10_000_000;
            var placed = Step.Run(found, new[]
            {
                new QueuedCommand { Id = "c1", Command = new BuildUnitCommand { UnitType = "security", X = 40, Level = 8 } },
            }, 0);
            Assert.NotEqual("BOMB_EVENT_ACTIVE", placed.Results[0].Error);
        }

        [Fact(DisplayName = "explodes at 13:00 when no guard searches")]
        public void ExplodesAtOne()
        {
            var state = OfficeTower();
            var officeId = UnitIdsOf(state)[0];
            var before = People.PeopleCount(state.People);
            People.AddPeopleForUnit(state, officeId);
            ThreatAt(state, 124, 5);
            var atOne = Step.Run(state, new QueuedCommand[0], (int)(OnePm - NineAm));
            var disaster = Assert.IsType<DisasterEvent>(atOne.Events.First(engineEvent => engineEvent.Type == "disaster"));
            Assert.Equal(atOne.State.Step, disaster.Step);
            Assert.Equal("bomb", disaster.Kind);
            Assert.Contains(atOne.Events.OfType<NewsEvent>(), news => news.Key == "news.bombExploded" && news.Params.Level == 5);
            Assert.False(atOne.State.Units.ContainsKey(officeId));
            Assert.Equal(before, People.PeopleCount(atOne.State.People));
            Assert.Empty(atOne.State.ActiveEvents);
        }

        [Fact(DisplayName = "sends the ruined ranges of the destroyed unit with the explosion and keeps no view of them")]
        public void RuinedRangesWithExplosion()
        {
            var state = OfficeTower();
            ThreatAt(state, 124, 5);
            var atOne = Step.Run(state, new QueuedCommand[0], (int)(OnePm - NineAm));
            var disaster = Assert.IsType<DisasterEvent>(atOne.Events.First(engineEvent => engineEvent.Type == "disaster"));
            Assert.Equal("bomb", disaster.Kind);
            Assert.Equal(Columns(104, 143), CellsOn(disaster.Cells, 5));
            Assert.Empty(View.BuildEventViews(atOne.State));
            var later = Step.Run(atOne.State, new QueuedCommand[0], 1);
            Assert.DoesNotContain(later.Events, engineEvent => engineEvent.Type == "disaster");
        }

        [Fact(DisplayName = "does not explode a step before 13:00")]
        public void NotBeforeOne()
        {
            var state = OfficeTower();
            ThreatAt(state, 124, 5);
            var result = Step.Run(state, new QueuedCommand[0], (int)(OnePm - NineAm - 1));
            Assert.DoesNotContain(result.Events, engineEvent => engineEvent.Type == "disaster");
            Assert.Single(result.State.ActiveEvents);
        }

        [Fact(DisplayName = "ruins exactly 40 columns on 6 levels around a bomb in an empty tower")]
        public void FortyColumnsSixLevels()
        {
            var state = TowerWith(new PlannedUnit[0]);
            var cells = Bomb.RuinBlastBox(state, new BombCell { X = 150, Level = 10 });
            foreach (var level in new double[] { 8, 9, 10, 11, 12, 13 })
            {
                Assert.Equal(Columns(130, 169), CellsOn(cells, level));
                Assert.Equal("ruins", OccupantKind(state, level, 130));
                Assert.Null(Grid.OccupantAt(state.Grid, level, 129));
                Assert.Null(Grid.OccupantAt(state.Grid, level, 170));
            }
            Assert.Equal(240, cells.Sum(cell => cell.X1 - cell.X0 + 1));
            Assert.Null(Grid.OccupantAt(state.Grid, 7, 150));
            Assert.Null(Grid.OccupantAt(state.Grid, 14, 150));
        }

        [Fact(DisplayName = "cuts the box at columns 0 and 374")]
        public void CutsColumns()
        {
            void Expect(double x, double x0, double x1)
            {
                var span = Bomb.BlastColumns(x);
                Assert.Equal(x0, span.X0);
                Assert.Equal(x1, span.X1);
            }
            Expect(5, 0, 24);
            Expect(370, 350, 374);
            Expect(150, 130, 169);
        }

        [Fact(DisplayName = "cuts the box at levels -9 and 100 and never includes 101")]
        public void CutsLevels()
        {
            Assert.Equal(new List<double> { -9, -8, -7, -6 }, Bomb.BlastLevels(-9));
            Assert.Equal(new List<double> { -9, -8, -7, -6, -5 }, Bomb.BlastLevels(-8));
            Assert.Equal(new List<double> { 98, 99, 100 }, Bomb.BlastLevels(100));
            Assert.Equal(new List<double> { 97, 98, 99, 100 }, Bomb.BlastLevels(99));
        }

        [Fact(DisplayName = "skips level 1, so a bomb on level 2 ruins -1 and 2 to 5")]
        public void SkipsLevelOne()
        {
            Assert.Equal(new List<double> { -1, 2, 3, 4, 5 }, Bomb.BlastLevels(2));
            Assert.Equal(new List<double> { -3, -2, -1, 2, 3 }, Bomb.BlastLevels(-1));

            var plan = TowerBuilder.PlainTowerPlan(6, 100, 199);
            plan.Floors = new List<PlannedFloors>
            {
                new PlannedFloors { From = 2, To = 6, X0 = 100, X1 = 199 },
                new PlannedFloors { From = -1, To = -1, X0 = 100, X1 = 199 },
            };
            var state = TowerBuilder.BuildTower(plan).State;
            var cells = Bomb.RuinBlastBox(state, new BombCell { X = 150, Level = 2 });
            Assert.Equal(new double[] { -1, 2, 3, 4, 5 }, cells.Select(cell => cell.Level).Distinct().OrderBy(level => level).ToArray());
            Assert.Null(Grid.OccupantAt(state.Grid, 1, 150));
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 1, 150));
        }

        [Fact(DisplayName = "destroys a unit with a cell in the box, ruins all its cells and removes its people")]
        public void DestroysUnitInBox()
        {
            var state = TowerWith(new[]
            {
                new PlannedUnit { Type = "office", Level = 13, X = 165 },
                new PlannedUnit { Type = "office", Level = 14, X = 150 },
            });
            var ids = UnitIdsOf(state);
            var hit = ids[0];
            var spared = ids[1];
            People.AddPeopleForUnit(state, hit);
            People.AddPeopleForUnit(state, spared);
            var keptPeople = People.CountPeopleOfUnit(state.People, spared);
            var cells = Bomb.RuinBlastBox(state, new BombCell { X = 150, Level = 10 });
            Assert.False(state.Units.ContainsKey(hit));
            Assert.True(state.Units.ContainsKey(spared));
            Assert.True(keptPeople > 0);
            Assert.Equal(Columns(130, 173), CellsOn(cells, 13));
            Assert.Equal("ruins", OccupantKind(state, 13, 173));
            Assert.Equal(keptPeople, People.PeopleCount(state.People));
        }

        [Fact(DisplayName = "charges nothing and refunds nothing for a destroyed sold condo")]
        public void SoldCondo()
        {
            var state = TowerWith(new[] { new PlannedUnit { Type = "condo", Level = 10, X = 150 } });
            var condoId = UnitIdsOf(state)[0];
            state.Units[condoId].Sale = new CondoSale { Price = 150_000, AnchorStep = 0, NextEvaluationStep = Clock.StepsPerDay };
            var money = state.Money;
            Bomb.RuinBlastBox(state, new BombCell { X = 150, Level = 10 });
            Assert.False(state.Units.ContainsKey(condoId));
            Assert.Equal(money, state.Money);
        }

        [Fact(DisplayName = "leaves stairs and elevator shafts standing")]
        public void ShaftsStand()
        {
            var plan = TowerBuilder.PlainTowerPlan(20, 100, 199);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 150, Bottom = 1, Top = 20 });
            var state = TowerBuilder.BuildTower(plan).State;
            var shaftId = state.Shafts.Keys.First();
            var cells = Bomb.RuinBlastBox(state, new BombCell { X = 150, Level = 10 });
            var occupant = Assert.IsType<ShaftOccupant>(Grid.OccupantAt(state.Grid, 10, 150));
            Assert.Equal(shaftId, occupant.Id);
            Assert.DoesNotContain(150, CellsOn(cells, 10));
            Assert.True(state.Shafts.ContainsKey(shaftId));
        }

        [Fact(DisplayName = "leaves the cathedral untouched")]
        public void CathedralUntouched()
        {
            var plan = TowerBuilder.PlainTowerPlan(2, 100, 127);
            plan.Floors = new List<PlannedFloors> { new PlannedFloors { From = 2, To = 104, X0 = 100, X1 = 127 } };
            plan.Units.Add(new PlannedUnit { Type = "cathedral", Level = 101, X = 100 });
            var state = TowerBuilder.BuildTower(plan).State;
            var cathedral = state.Units.Values.First(unit => unit.Type == "cathedral");
            var before = JsonConvert.SerializeObject(cathedral, Serialization.Settings);
            var cells = Bomb.RuinBlastBox(state, new BombCell { X = 110, Level = 100 });
            Assert.Same(cathedral, state.Units[cathedral.Id]);
            Assert.Equal(before, JsonConvert.SerializeObject(state.Units[cathedral.Id], Serialization.Settings));
            Assert.All(cells, cell => Assert.True(cell.Level <= 100));
            var occupant = Assert.IsType<UnitOccupant>(Grid.OccupantAt(state.Grid, 101, 110));
            Assert.Equal(cathedral.Id, occupant.Id);
        }
    }
}

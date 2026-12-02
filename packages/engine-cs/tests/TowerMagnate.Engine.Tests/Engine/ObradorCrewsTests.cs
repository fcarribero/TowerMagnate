using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of obrador-crews.test.ts.</summary>
    public class ObradorCrewsTests
    {
        private const string Obrador = "u1";
        private const double CrewSize = PeopleSchedules.BuilderCrewSize;

        private sealed class Seen
        {
            public double Crew { get; set; }
            public string? Phase { get; set; }
            public double? Site { get; set; }
            public bool Uniform { get; set; }
        }

        private static TowerPlan BasePlan()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 3, Cars = 2 });
            return plan;
        }

        private static TowerState Tower(JsRecord<double>? upgrades = null)
        {
            var plan = BasePlan();
            plan.Units.Add(new PlannedUnit { Type = "obrador", Level = 3, X = 100 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 99_999_999;
            state.Stars = 6;
            state.Step = 7 * Calendar.StepsPerHour;
            if (upgrades != null) state.Units[Obrador].Upgrades = upgrades;
            return state;
        }

        private static JsRecord<double> Upgrades(string id, double level)
        {
            var upgrades = new JsRecord<double>();
            upgrades.Set(id, level);
            return upgrades;
        }

        private static TowerState Build(TowerState state, double x, double level = 2)
        {
            var command = new QueuedCommand
            {
                Id = "c" + JsNumber.ToJsString(x),
                Command = new BuildUnitCommand { UnitType = "office", X = x, Level = level },
            };
            var result = Step.Run(state, new[] { command }, 0);
            Assert.True(result.Results[0].Ok);
            return result.State;
        }

        private static TowerState Advance(TowerState state, double steps) =>
            Step.Run(state, new QueuedCommand[0], (int)steps).State;

        private static List<Seen> Builders(TowerState state)
        {
            var pool = state.People;
            var seen = new List<Seen>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!Construction.IsBuilder(pool, slot)) continue;
                var task = Construction.DecodeBuilderTask(pool.Trip[slot]);
                seen.Add(new Seen
                {
                    Crew = Construction.CrewOf(pool, slot),
                    Phase = task?.Phase,
                    Site = task?.Site,
                    Uniform = Outfit.OutfitOf(pool, slot) == "uniform",
                });
            }
            return seen;
        }

        private static List<Seen> CrewOne(TowerState state) => Builders(state).Where(person => person.Crew == 1).ToList();

        [Fact(DisplayName = "brings the obrador crew in everyday clothes next to the crew from outside in work clothes")]
        public void BringsTheObradorCrew()
        {
            var state = Build(Build(Tower(), 0), 20);
            state = Advance(state, Calendar.StepsPerHour + 12);
            var people = Builders(state);
            var outside = people.Where(person => person.Crew == 0).ToList();
            var own = people.Where(person => person.Crew == 1).ToList();
            Assert.Equal((int)CrewSize, outside.Count);
            Assert.Equal((int)CrewSize, own.Count);
            Assert.All(outside, person => Assert.True(person.Uniform));
            Assert.All(own, person => Assert.True(!person.Uniform && person.Phase == "arriving"));
        }

        [Fact(DisplayName = "changes in the obrador and then works on a site the other crew does not hold")]
        public void ChangesThenWorks()
        {
            var state = Build(Build(Tower(), 0), 20);
            var changed = false;
            for (var minute = 0; minute < 150 && !changed; minute++)
            {
                state = Advance(state, 6);
                changed = Builders(state).Any(person => person.Crew == 1 && person.Phase == "changingIn");
            }
            Assert.True(changed);
            state = Advance(state, 2 * Calendar.StepsPerHour);
            var people = Builders(state);
            List<double?> SitesOf(double crew) =>
                people.Where(person => person.Crew == crew).Select(person => person.Site).Distinct().ToList();
            Assert.All(people.Where(person => person.Crew == 1), person => Assert.True(person.Uniform));
            Assert.Single(SitesOf(0));
            Assert.Single(SitesOf(1));
            Assert.NotEqual(SitesOf(0)[0], SitesOf(1)[0]);
        }

        [Fact(DisplayName = "does not bring the obrador crew while the crew from outside is enough for the sites")]
        public void OutsideCrewIsEnough()
        {
            var state = Build(Tower(), 0);
            state = Advance(state, Calendar.StepsPerHour + 12);
            Assert.Empty(CrewOne(state));
        }

        [Fact(DisplayName = "walks back to the obrador and changes before it leaves at the end of the day")]
        public void WalksBackAndChanges()
        {
            var state = Tower();
            foreach (var x in new double[] { 0, 10, 20, 30, 40, 70, 80 }) state = Build(state, x);
            var phases = new HashSet<string?>();
            for (var minute = 0; minute < 11 * 60; minute++)
            {
                state = Advance(state, 6);
                foreach (var person in CrewOne(state)) phases.Add(person.Phase);
            }
            Assert.Contains("returning", phases);
            Assert.Contains("changingOut", phases);
            state = Advance(state, 3 * Calendar.StepsPerHour);
            Assert.Empty(Builders(state));
        }

        [Fact(DisplayName = "adds a builder for each level of storage")]
        public void StorageAddsBuilders()
        {
            var state = Build(Build(Tower(Upgrades("storage", 2)), 0), 20);
            state = Advance(state, Calendar.StepsPerHour + 12);
            Assert.Equal((int)CrewSize + 2, CrewOne(state).Count);
        }

        [Fact(DisplayName = "builds faster with better tools")]
        public void BetterTools()
        {
            // At 09:30 neither site is done. The crew from outside takes the first site placed (x 0) and
            // works the same in both runs; the obrador crew takes the other one (x 20).
            (double Outside, double Own) PointsAt930(JsRecord<double> upgrades)
            {
                var state = Build(Build(Tower(upgrades), 0), 20);
                state = Advance(state, 2.5 * Calendar.StepsPerHour);
                Assert.Equal(2, state.Sites.Count);
                double PointsAt(double x) => state.Sites.Values.FirstOrDefault(site => site.X == x)?.Points ?? 0;
                return (PointsAt(0), PointsAt(20));
            }
            var plain = PointsAt930(new JsRecord<double>());
            var tooled = PointsAt930(Upgrades("tools", 3));
            Assert.Equal(plain.Outside, tooled.Outside);
            Assert.True(plain.Own > 0);
            Assert.True(tooled.Own > plain.Own * 1.4);
        }

        [Fact(DisplayName = "makes less noise with quiet equipment")]
        public void QuietEquipment()
        {
            var state = Tower(Upgrades("quietEquipment", 2));
            Vitest.ToBeCloseTo(0.6, Construction.CrewNoiseFactor(state, 1));
            Assert.Equal(1, Construction.CrewNoiseFactor(state, 0));
        }

        [Fact(DisplayName = "lets the crew walk out when its obrador is demolished")]
        public void CrewWalksOut()
        {
            var state = Build(Build(Tower(), 0), 20);
            state = Advance(state, 3 * Calendar.StepsPerHour);
            Assert.NotEmpty(CrewOne(state));
            var command = new QueuedCommand { Id = "d1", Command = new DemolishCommand { Target = new DemolishUnit { Id = Obrador } } };
            var result = Step.Run(state, new[] { command }, 0);
            Assert.True(result.Results[0].Ok);
            state = result.State;
            Assert.NotEmpty(CrewOne(state));
            state = Advance(state, 2 * Calendar.StepsPerHour);
            Assert.Empty(CrewOne(state));
        }

        [Fact(DisplayName = "keeps the crew from outside as the only crew on a tower with no obrador")]
        public void NoObrador()
        {
            var plain = TowerBuilder.BuildTower(BasePlan()).State;
            plain.Money = 99_999_999;
            plain.Step = 7 * Calendar.StepsPerHour;
            var state = Build(Build(plain, 0), 20);
            state = Advance(state, Calendar.StepsPerHour + 12);
            Assert.Equal((int)CrewSize, Builders(state).Count);
        }
    }
}

using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class HeatTests
    {
        private static void FloorsOn(TowerState state, double from, double to, double x1)
        {
            for (var level = from; level <= to; level++) Grid.SetStructure(state.Grid, level, 0, x1, "floor");
        }

        [Fact(DisplayName = "fades a unit noise in a straight line from its last cell over 15 cells")]
        public void FadesInStraightLine()
        {
            var heat = Heat.EmptyHeat();
            Heat.AddWithFade(heat.Noise, 2, 40, 49, 1, Balance.HeatNoiseCells);
            Assert.Equal(1, Heat.ValueAt(heat.Noise, 2, 40));
            Assert.Equal(1, Heat.ValueAt(heat.Noise, 2, 49));
            Vitest.ToBeCloseTo(15.0 / 16, Heat.ValueAt(heat.Noise, 2, 50));
            Vitest.ToBeCloseTo(1.0 / 16, Heat.ValueAt(heat.Noise, 2, 64));
            Assert.Equal(0, Heat.ValueAt(heat.Noise, 2, 65));
            Vitest.ToBeCloseTo(15.0 / 16, Heat.ValueAt(heat.Noise, 2, 39));
            Assert.Equal(0, Heat.ValueAt(heat.Noise, 3, 45));
        }

        [Fact(DisplayName = "stops the fade at the first cell with no floor")]
        public void StopsFadeAtGap()
        {
            var heat = Heat.EmptyHeat();
            var row = new byte[(int)Levels.LastColumn + 1];
            Array.Fill(row, (byte)1);
            row[55] = 0;
            Heat.AddWithFade(heat.Noise, 2, 40, 49, 1, Balance.HeatNoiseCells, new Dictionary<double, byte[]> { [2] = row });
            Vitest.ToBeCloseTo(11.0 / 16, Heat.ValueAt(heat.Noise, 2, 54));
            Assert.Equal(0, Heat.ValueAt(heat.Noise, 2, 55));
            Assert.Equal(0, Heat.ValueAt(heat.Noise, 2, 56));
            Vitest.ToBeCloseTo(15.0 / 16, Heat.ValueAt(heat.Noise, 2, 39));
        }

        [Fact(DisplayName = "keeps inside the site at the edges")]
        public void KeepsInsideSite()
        {
            var heat = Heat.EmptyHeat();
            Heat.AddWithFade(heat.Noise, 1, 0, 2, 1, Balance.HeatNoiseCells);
            Heat.AddWithFade(heat.Noise, 1, Levels.LastColumn - 2, Levels.LastColumn, 1, Balance.HeatNoiseCells);
            Assert.Equal((int)Levels.LastColumn + 1, heat.Noise["1"].Count);
        }

        [Fact(DisplayName = "adds up the small amounts many people leave in one cell")]
        public void AddsUpSmallAmounts()
        {
            var heat = Heat.EmptyHeat();
            for (var person = 0; person < 60; person++) Heat.AddToCell(heat.Noise, 1, 10, 0.02);
            Vitest.ToBeCloseTo(1.2, Heat.ValueAt(heat.Noise, 1, 10));
        }

        [Fact(DisplayName = "turns small stress per minute into whole steps that average out")]
        public void TurnsSmallStressIntoWholeSteps()
        {
            double total = 0;
            for (var minute = 0; minute < 2000; minute++) total += Heat.StepsFelt(0.4, 1, 7, minute);
            Assert.True(total / 2000 > 0.3);
            Assert.True(total / 2000 < 0.5);
        }

        [Fact(DisplayName = "gives a little back in a calm cell")]
        public void GivesBackInCalmCell()
        {
            double total = 0;
            for (var minute = 0; minute < 1000; minute++) total += Heat.StepsFelt(0, 1, 9, minute);
            Assert.True(total / 1000 < -0.1);
            Assert.True(total / 1000 > -0.3);
        }

        [Fact(DisplayName = "draws the same number for the same person and minute")]
        public void DrawsSameNumber()
        {
            Assert.Equal(Heat.Dither(5, 100), Heat.Dither(5, 100));
            Assert.NotEqual(Heat.Dither(5, 100), Heat.Dither(6, 100));
        }

        [Fact(DisplayName = "has a unit in use speak every minute, with a fade, and fades the maps every minute")]
        public void UnitInUseSpeaksEveryMinute()
        {
            var state = new TowerState { Step = 9 * 360 + 6 };
            var office = Units.NewUnit("u1", "office", 40, 2);
            office.Lease = new Lease();
            state.Units.Set("u1", office);
            FloorsOn(state, 2, 6, 120);
            Heat.HeatSystem(new StepContext(state));
            var row = state.Heat!.Noise["2"];
            Vitest.ToBeCloseTo(0.5 * 0.87055, row[40]);
            Assert.True(row[60] > 0);
            // no floor past column 120, so nothing is stored there
            Assert.Equal(0, row[121]);
            Assert.Equal(0, row[200]);
            // it fades a little each minute: after 5 minutes of nothing new, half is left
            var before = row[40];
            state.Units = new JsRecord<Unit>();
            for (var minute = 0; minute < 5; minute++)
            {
                state.Step += 6;
                Heat.HeatSystem(new StepContext(state));
            }
            Vitest.ToBeCloseTo(before * 0.5, state.Heat!.Noise["2"][40], 3);
        }

        [Fact(DisplayName = "keeps noise and dirt per elevator car")]
        public void KeepsNoiseAndDirtPerCar()
        {
            var state = new TowerState { Step = 0 };
            Heat.AddCarRider(state, "s1", 1);
            Heat.AddCarRider(state, "s1", 1);
            var car = Heat.CarLevels(state, "s1", 1);
            Vitest.ToBeCloseTo(0.6, car.Noise);
            Vitest.ToBeCloseTo(0.2, car.Dirt);
            Assert.Equal((0.0, 0.0), Heat.CarLevels(state, "s1", 0));
        }

        [Fact(DisplayName = "lets the dirt of a car fall by half in 12 game hours")]
        public void CarDirtFallsByHalf()
        {
            var state = new TowerState { Step = 0 };
            Heat.AddCarRider(state, "s1", 0);
            var start = Heat.CarLevels(state, "s1", 0).Dirt;
            for (var minute = 1; minute <= 12 * 60; minute++)
            {
                state.Step = minute * 6;
                Heat.HeatSystem(new StepContext(state));
            }
            Vitest.ToBeCloseTo(start / 2, Heat.CarLevels(state, "s1", 0).Dirt);
        }

        [Fact(DisplayName = "makes a worker in a passenger car noisier than a plain rider")]
        public void WorkerNoisierThanRider()
        {
            var state = new TowerState { Step = 0 };
            Heat.AddCarRider(state, "s1", 0, true);
            Heat.AddCarRider(state, "s2", 0);
            Vitest.ToBeCloseTo(0.5, Heat.CarLevels(state, "s1", 0).Noise);
            Vitest.ToBeCloseTo(0.3, Heat.CarLevels(state, "s2", 0).Noise);
            Vitest.ToBeCloseTo(0.1, Heat.CarLevels(state, "s1", 0).Dirt);
        }

        [Fact(DisplayName = "has a construction site speak on its own levels and on the levels above and below")]
        public void SiteSpeaksOnItsLevels()
        {
            var state = new TowerState { Step = 6 };
            FloorsOn(state, 2, 6, 120);
            state.Sites.Set("u9", new ConstructionSite { Id = "u9", Type = "office", Level = 5, X = 40 });
            state.Sites.Set("u10", new ConstructionSite { Id = "u10", Type = "office", Level = 2, X = 40 });
            state.People.Id.Add(1);
            state.People.Level.Add(5);
            state.People.Column.Add(42);
            state.People.Trip.Add(Construction.EncodeBuilderTask(new BuilderTask("working", 9)));
            state.People.HomeUnit.Add(0);
            state.People.Kind.Add(Array.IndexOf(Shared.People.PersonKinds, "builder"));
            Heat.HeatSystem(new StepContext(state));
            var noise = state.Heat!.Noise;
            var fade = Math.Pow(0.5, 1.0 / 5);
            // u10 has no builder working on it, so it makes no noise
            Assert.Equal(0, Heat.ValueAt(noise, 2, 42));
            Vitest.ToBeCloseTo(8 * fade, Heat.ValueAt(noise, 5, 42));
            Vitest.ToBeCloseTo(5 * fade, Heat.ValueAt(noise, 4, 42));
            Vitest.ToBeCloseTo(5 * fade, Heat.ValueAt(noise, 6, 42));
            Assert.Equal(0, Heat.ValueAt(noise, 7, 42));
            Assert.Equal(0, Heat.ValueAt(noise, 3, 42));
        }

        [Fact(DisplayName = "adds no dirt for a bag being carried")]
        public void NoDirtForCarriedBag()
        {
            var state = new TowerState { Step = 6 };
            Grid.SetStructure(state.Grid, 2, 0, 60, "floor");
            state.People.Id.Add(1);
            state.People.Level.Add(2);
            state.People.Column.Add(30);
            state.People.Trip.Add(Cleaning.EncodeCleanerTask(new CleanerTask("carrying", 2, 0)));
            state.People.HomeUnit.Add(0);
            state.People.Kind.Add(Array.IndexOf(Shared.People.PersonKinds, "cleaner"));
            Assert.True(VenueStaff.IsCarryingBag(state.People, 0));
            Heat.HeatSystem(new StepContext(state));
            Assert.Equal(0, Heat.ValueAt(state.Heat?.Dirt ?? new JsRecord<List<double>>(), 2, 30));
        }

        [Fact(DisplayName = "keeps dirt as it is and holds no heat where there is no floor")]
        public void KeepsDirtAsItIs()
        {
            var state = new TowerState { Step = 6 };
            // The TS unit is a bare object: no activeToday, no hours, and a venue with only its garbage.
            var unit = Units.NewUnit("u1", "fast-food", 40, 2);
            unit.ActiveToday = false;
            unit.Hours = null;
            unit.Venue = new VenueDay { Garbage = 1 };
            state.Units.Set("u1", unit);
            Grid.SetStructure(state.Grid, 2, 30, 60, "floor");
            Heat.HeatSystem(new StepContext(state));
            var dirt = state.Heat!.Dirt["2"];
            var first = dirt[52];
            Assert.True(first > 0);
            Assert.Equal(0, dirt[10]);
            Assert.Equal(0, dirt[70]);
            state.Units = new JsRecord<Unit>();
            for (var minute = 0; minute < 10; minute++)
            {
                state.Step += 6;
                Heat.HeatSystem(new StepContext(state));
            }
            Assert.Equal(first, state.Heat!.Dirt["2"][52]);
        }

        [Fact(DisplayName = "sees a floor added to the same grid record from the next step")]
        public void SeesFloorAddedInPlace()
        {
            var state = new TowerState { Step = 6 };
            Grid.SetStructure(state.Grid, 2, 0, 60, "floor");
            Heat.HeatSystem(new StepContext(state));
            state.Grid.Levels["2"]!.Structure.Add(new StructureSpan { Kind = "floor", X0 = 100, X1 = 150 });
            state.Step += 1;
            Heat.AddPersonNoise(state, 2, 120, 1);
            Assert.Equal(1, Heat.ValueAt(state.Heat!.Noise, 2, 120));
        }

        [Fact(DisplayName = "gives no stress for dirt up to the tolerance and counts only what is above it")]
        public void DirtTolerance()
        {
            Assert.Equal(0, Heat.StressPerMinute(0, Balance.DirtTolerance));
            Assert.Equal(0, Heat.StressPerMinute(0, Balance.DirtTolerance / 2));
            Vitest.ToBeCloseTo(2 * Balance.DirtStressPerLevel, Heat.StressPerMinute(0, Balance.DirtTolerance + 2));
        }
    }
}

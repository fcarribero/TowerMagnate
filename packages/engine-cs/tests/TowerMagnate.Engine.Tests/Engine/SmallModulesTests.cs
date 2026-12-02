using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Modules that have no TS test file: time-windows, sleep, units, pricing, police-phase, street,
    /// ambient-stress and layout-changes. The expected values were printed by the TS functions for the
    /// same inputs.
    /// </summary>
    public class SmallModulesTests
    {
        private static readonly List<WindowPart> Parts = new List<WindowPart>
        {
            new WindowPart(600, 720, 30),
            new WindowPart(720, 900, 70),
        };

        [Fact(DisplayName = "drawMinuteFromWindow gives the TS minutes for seed 99")]
        public void DrawMinuteMatchesTs()
        {
            var rng = Rng.CreateRng(99);
            var minutes = Enumerable.Range(0, 6).Select(_ => TimeWindows.DrawMinuteFromWindow(rng, Parts)).ToArray();
            Assert.Equal(new double[] { 877, 797, 608, 613, 856, 749 }, minutes);
        }

        [Fact(DisplayName = "drawMinuteFromWindow rejects a window with no weight")]
        public void DrawMinuteRejectsEmpty()
        {
            var rng = Rng.CreateRng(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => TimeWindows.DrawMinuteFromWindow(rng, new List<WindowPart>()));
        }

        [Fact(DisplayName = "bed, wake and wake delay draws give the TS steps and leave the TS rng state")]
        public void SleepMatchesTs()
        {
            // The TS script uses createTower(5), whose rng is createRng(5).
            var state = new TowerState { Rng = Rng.CreateRng(5) };
            var windows = new SleepWindows(Parts, new List<WindowPart> { new WindowPart(1380, 1440, 100) });
            var steps = new List<double>();
            foreach (var now in new double[] { 0, 3000, 8640 * 4 + 100, 8640 * 4 + 400 })
            {
                var bed = Sleep.DrawBedStep(state, now, windows);
                steps.Add(bed);
                steps.Add(Sleep.DrawWakeStep(state, bed, windows));
            }
            steps.Add(Sleep.DrawWakeDelay(state));
            Assert.Equal(new double[] { 0, 3714, 5238, 13080, 34660, 39144, 34960, 39180, 162 }, steps);
            Assert.Equal(2885032561u, state.Rng.A);
            Assert.Equal(4213249743u, state.Rng.B);
            Assert.Equal(598534387u, state.Rng.C);
            Assert.Equal(30u, state.Rng.D);
        }

        [Fact(DisplayName = "lookSeed gives the TS FNV-1a seeds")]
        public void LookSeedMatchesTs()
        {
            Assert.Equal(3262948642.0, Units.LookSeed("u12", 100, 5, 777));
            Assert.Equal(2385782551.0, Units.LookSeed("u1", 0, -3, 0));
        }

        [Fact(DisplayName = "unitNumber reads the number after the first letter")]
        public void UnitNumberMatchesTs()
        {
            Assert.Equal(12, Units.UnitNumber("u12"));
            Assert.Equal(0, Units.UnitNumber("u"));
            Assert.True(double.IsNaN(Units.UnitNumber("ux")));
        }

        [Fact(DisplayName = "newUnit gives the TS fields for an office, a fast food and a suite")]
        public void NewUnitMatchesTs()
        {
            var office = Units.NewUnit("u3", "office", 10, 4);
            // The TS text, compared as a JSON tree so the property order does not matter.
            var expectedOffice = JObject.Parse("{\"id\":\"u3\",\"type\":\"office\",\"x\":10,\"level\":4,\"name\":null,\"price\":10000,\"appraisal\":10000,\"listed\":true,\"enabled\":true,\"activeToday\":true,\"hours\":null,\"paid\":0,\"placedAtStep\":0,\"used\":false,\"lease\":null,\"sale\":null,\"hotel\":null,\"evaluation\":null,\"venue\":null}");
            Assert.True(JToken.DeepEquals(expectedOffice, JObject.Parse(Json(office))), Json(office));

            var fastFood = Units.NewUnit("u4", "fast-food", 10, 4);
            Assert.Equal(0, fastFood.Price);
            Assert.False(fastFood.Listed);
            Assert.Equal(8, fastFood.Hours!.Open);
            Assert.Equal(20, fastFood.Hours.Close);
            Assert.NotSame(PeopleSchedules.DefaultFastFoodHours, fastFood.Hours);
            Assert.Equal(-1, fastFood.Venue!.GarbageDay);
            Assert.Empty(fastFood.Venue.Customers);
            Assert.Null(fastFood.Venue.Yesterday);

            var suite = Units.NewUnit("u5", "suite", 10, 4);
            Assert.Equal(6000, suite.Price);
            Assert.Equal("clean", suite.Hotel!.State);
            Assert.True(suite.Hotel.RollDue);
            Assert.False(suite.Hotel.StayRateSpecified);
            Assert.Null(suite.Venue);
        }

        private static string Json(object value) => JsonConvert.SerializeObject(value, Serialization.Settings);

        [Fact(DisplayName = "venue and hotel type checks match the TS ones")]
        public void TypeChecks()
        {
            Assert.True(Units.IsVenueType("cinema"));
            Assert.True(Units.HoldsVenueDay("retail-shop"));
            Assert.False(Units.HoldsVenueDay("office"));
            Assert.True(Units.IsHotelRoomType("suite"));
            Assert.False(Units.IsHotelRoomType("office"));
        }

        [Fact(DisplayName = "withLook and reseedLook give a seed only to the types that have one")]
        public void LooksOnlyForSeededTypes()
        {
            var office = Units.NewUnit("u12", "office", 100, 5);
            office.PlacedAtStep = 777;
            Assert.Same(office, Units.WithLook(office));
            Assert.Equal(3262948642.0, office.Look);
            var cinema = Units.NewUnit("u13", "cinema", 100, 5);
            Assert.Null(Units.WithLook(cinema).Look);
            Units.ReseedLook(office, 0);
            Assert.Equal(Units.LookSeed("u12", 100, 5, 0), office.Look);
            Units.ReseedLook(cinema, 5);
            Assert.Null(cinema.Look);
        }

        [Fact(DisplayName = "priceRatio is price over appraisal, or 1 with no appraisal")]
        public void PriceRatioMatchesTs()
        {
            Assert.Equal(1.5, Pricing.PriceRatio(new Unit { Price = 150, Appraisal = 100 }));
            Assert.Equal(1, Pricing.PriceRatio(new Unit { Price = 150, Appraisal = 0 }));
        }

        [Fact(DisplayName = "levelRatio and byPriceRatio give the TS values")]
        public void LevelAndByPriceRatio()
        {
            Assert.Equal(new[] { 0.2, 0.5, 1, 1.5 }, new[] { "minimum", "low", "normal", "high" }.Select(level => Pricing.LevelRatio("office", level)));
            Assert.Equal(1, Pricing.LevelRatio("floor", "low"));
            var values = new PriceTable { Minimum = 1, Low = 2, Normal = 4, High = 8 };
            var ratios = new[] { 0.1, 0.2, 0.3, 0.5, 0.75, 1, 1.2, 1.5, 2 };
            var expected = new[] { 1, 1, 1.3333333333333333, 2, 3, 4, 5.6, 8, 8 };
            Assert.Equal(expected, ratios.Select(ratio => Pricing.ByPriceRatio("office", values, ratio)));
        }

        [Fact(DisplayName = "police routines pack and unpack as TS does")]
        public void PoliceRoutines()
        {
            Assert.Null(PolicePhase.DecodePoliceRoutine(0));
            Assert.Null(PolicePhase.DecodePoliceRoutine(27));
            var cases = new (double Trip, string Phase, bool Right)[]
            {
                (1, "off", false), (2, "arriving", false), (3, "changingIn", false),
                (20, "working", true), (25, "leaving", true), (26, "summoned", true),
            };
            foreach (var (trip, phase, right) in cases)
            {
                var routine = PolicePhase.DecodePoliceRoutine(trip)!;
                Assert.Equal(phase, routine.Phase);
                Assert.Equal(right, routine.EntranceOnRight);
                Assert.Equal(trip, PolicePhase.EncodePoliceRoutine(routine));
            }
            Assert.Equal(26, PolicePhase.EncodePoliceRoutine(new PoliceRoutine("summoned", true)));
            Assert.Equal(1, PolicePhase.EncodePoliceRoutine(new PoliceRoutine("off", false)));
        }

        [Fact(DisplayName = "police phases tell who is on duty and in uniform")]
        public void PolicePhases()
        {
            var pool = new PersonPool();
            pool.Id.Add(1);
            pool.Kind.Add(PolicePhase.PoliceKind);
            pool.Trip.Add(PolicePhase.EncodePoliceRoutine(new PoliceRoutine("patrolling", false)));
            pool.Id.Add(2);
            pool.Kind.Add(0);
            pool.Trip.Add(0);
            pool.Id.Add(3);
            pool.Kind.Add(PolicePhase.PoliceKind);
            pool.Trip.Add(0);
            Assert.True(PolicePhase.IsPolice(pool, 0));
            Assert.Equal("patrolling", PolicePhase.PolicePhaseAt(pool, 0));
            Assert.True(PolicePhase.IsPoliceOnDuty(pool, 0));
            Assert.False(PolicePhase.IsPoliceOnDuty(pool, 1));
            Assert.Equal("off", PolicePhase.PolicePhaseAt(pool, 2));
            Assert.False(PolicePhase.IsPoliceOnDuty(pool, 2));
            Assert.True(PolicePhase.IsPhaseUniform("changingOut"));
            Assert.False(PolicePhase.IsPhaseUniform("arriving"));
            Assert.True(PolicePhase.IsPhaseUniform("working"));
        }

        [Fact(DisplayName = "the main lobby ends and the street walk allowance match TS")]
        public void StreetMatchesTs()
        {
            var state = new TowerState();
            Assert.Null(Street.MainLobbyEnds(state));
            Assert.Equal(0, Street.StreetWalkAllowance(state));
            Assert.Equal(0, Street.NearestStreetColumn(187));
            Assert.Equal(374, Street.NearestStreetColumn(188));
            Assert.Equal(374, Street.StreetColumn(true));
            Assert.Equal((1.0, 0.0), Street.StreetPlace(false));

            Grid.SetStructure(state.Grid, 1, 100, 150, "lobby");
            Grid.SetStructure(state.Grid, 1, 151, 160, "floor");
            Grid.SetStructure(state.Grid, 1, 180, 200, "lobby");
            var ends = Street.MainLobbyEnds(state)!.Value;
            Assert.Equal((100.0, 200.0), ends);
            Assert.Equal(174, Street.StreetWalkAllowance(state));
        }

        [Fact(DisplayName = "ambient tells a cell inside a unit from a corridor")]
        public void AmbientMatchesTs()
        {
            var state = new TowerState();
            state.Units.Set("u1", Units.NewUnit("u1", "office", 10, 3));
            state.Units.Set("u2", Units.NewUnit("u2", "cinema", 50, 3));
            var ambient = AmbientStress.BuildAmbient(state);
            var cells = new (double, double)[]
            {
                (3, 9), (3, 10), (3, 19), (3, 20), (4, 10), (3, 50), (4, 50), (5, 50), (6, 50), (2, 55),
            };
            var expected = new[] { false, true, false, false, false, true, true, false, false, false };
            Assert.Equal(expected, cells.Select(cell => ambient.InsideUnit(cell.Item1, cell.Item2)));
        }

        [Fact(DisplayName = "ambientOf keeps the spans until a unit is added")]
        public void AmbientOfCaches()
        {
            var state = new TowerState { NextId = 3 };
            state.Units.Set("u1", Units.NewUnit("u1", "office", 10, 3));
            var first = AmbientStress.AmbientOf(state);
            Assert.Same(first, AmbientStress.AmbientOf(state));
            state.Units.Set("u2", Units.NewUnit("u2", "office", 40, 3));
            var second = AmbientStress.AmbientOf(state);
            Assert.NotSame(first, second);
            Assert.True(second.InsideUnit(3, 40));
        }

        [Fact(DisplayName = "layout commands and events are the ones that change the layout")]
        public void LayoutMatchesTs()
        {
            foreach (var command in new[] { "buildFloor", "buildLobby", "buildTransport", "buildUnit", "buildShaft", "resizeShaft", "demolish", "configureShaft" })
            {
                Assert.True(LayoutChanges.IsLayoutCommand(command));
            }
            Assert.False(LayoutChanges.IsLayoutCommand("setPrice"));
            Assert.True(LayoutChanges.IsLayoutEvent(new DisasterEvent { Kind = "fire" }));
            Assert.False(LayoutChanges.IsLayoutEvent(new LeaseSignedEvent { UnitId = "u1" }));
        }
    }
}

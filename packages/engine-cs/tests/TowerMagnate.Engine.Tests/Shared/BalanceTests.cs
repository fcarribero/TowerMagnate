using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class BalanceTests
    {
        public sealed class GddUnitRow
        {
            public string Type = "";
            public string Name = "";
            public double Width;
            // A number, a double[] for a choice of heights, or "shaft".
            public object Floors = 0.0;
            public UnitCost Cost = null!;
            public double? People;
            public double Stars;
        }

        private static UnitCost Unit(double amount) => UnitCost.PerUnit(amount);

        private static UnitCost Shaft(double shaftAmount, double perCarAmount) => UnitCost.Shaft(shaftAmount, perCarAmount);

        private static GddUnitRow Row(string type, string name, double width, object floors, UnitCost cost, double? people, double stars) =>
            new GddUnitRow { Type = type, Name = name, Width = width, Floors = floors, Cost = cost, People = people, Stars = stars };

        // One row per line of the GDD "Unidades y desbloqueos" table.
        private static readonly GddUnitRow[] GddUnitTable =
        {
            Row("floor", "Piso", 1, 1.0, UnitCost.PerCell(500), null, 1),
            Row("lobby", "Lobby", 1, new[] { 1.0, 2.0, 3.0 }, UnitCost.PerCell(5_000), null, 1),
            Row("stairs", "Escalera", 4, 1.0, Unit(5_000), null, 1),
            Row("escalator", "Escalera mec\u00e1nica", 8, 2.0, Unit(20_000), null, 1),
            Row("standard-elevator", "Ascensor est\u00e1ndar", 4, "shaft", Shaft(200_000, 80_000), 21, 1),
            Row("office", "Oficina", 9, 1.0, Unit(40_000), 6, 1),
            Row("condo", "Departamento", 16, 1.0, Unit(80_000), 3, 1),
            Row("fast-food", "Comida r\u00e1pida", 16, 1.0, Unit(100_000), null, 1),
            Row("single-room", "Habitaci\u00f3n simple", 4, 1.0, Unit(20_000), 1, 2),
            Row("double-room", "Habitaci\u00f3n doble", 6, 1.0, Unit(50_000), 2, 2),
            Row("suite", "Suite", 10, 1.0, Unit(150_000), 2, 2),
            Row("housekeeping", "Limpieza", 15, 1.0, Unit(50_000), 6, 2),
            Row("security", "Seguridad", 16, 1.0, Unit(100_000), 21, 2),
            Row("service-elevator", "Ascensor de servicio", 4, "shaft", Shaft(100_000, 50_000), 21, 2),
            Row("restaurant", "Restaurante", 24, 1.0, Unit(200_000), null, 3),
            Row("retail-shop", "Local comercial", 12, 1.0, Unit(100_000), null, 3),
            Row("cinema", "Cine", 31, 2.0, Unit(500_000), 120, 3),
            Row("party-hall", "Sal\u00f3n de fiestas", 24, 2.0, Unit(100_000), 50, 3),
            Row("express-elevator", "Ascensor expreso", 6, "shaft", Shaft(600_000, 250_000), 42, 3),
            Row("medical-center", "Centro m\u00e9dico", 26, 1.0, Unit(500_000), null, 3),
            Row("parking-ramp", "Rampa de estacionamiento", 16, 1.0, Unit(50_000), null, 3),
            Row("parking-space", "Cochera", 4, 1.0, Unit(3_000), null, 3),
            Row("recycling-center", "Centro de reciclaje", 25, 2.0, Unit(500_000), null, 3),
            Row("subway-station", "Estaci\u00f3n de subte", 30, 3.0, Unit(3_000_000), null, 4),
            Row("cathedral", "Catedral", 28, 4.0, Unit(35_000_000), 40, 5),
        };

        public static IEnumerable<object[]> GddRows() => GddUnitTable.Select(row => new object[] { row.Type });

        private static object FloorsOf(string type)
        {
            var height = Balance.UnitCatalog[type].Height;
            if (height is FixedHeight fixedHeight) return fixedHeight.Floors;
            if (height is ChoiceHeight choice) return choice.Floors.ToArray();
            return "shaft";
        }

        private static string[] Sorted(IEnumerable<string> items) => items.OrderBy(item => item, StringComparer.Ordinal).ToArray();

        [Fact(DisplayName = "has the 25 GDD units, the obrador, the cleaning room, the garden, the lounge, the library, the gym, the daycare, the spa, the coworking, the data center and the four rooftop units, keyed by their own type")]
        public void CatalogHasEveryUnit()
        {
            Assert.Equal(39, Shared.Units.UnitTypes.Length);
            Assert.Equal(Sorted(Shared.Units.UnitTypes), Sorted(Balance.UnitCatalog.Keys));
            foreach (var type in Shared.Units.UnitTypes)
            {
                Assert.Equal(type, Balance.UnitCatalog[type].Type);
            }
        }

        [Theory(DisplayName = "matches the GDD row for $type")]
        [MemberData(nameof(GddRows))]
        public void MatchesGddRow(string type)
        {
            var row = GddUnitTable.Single(candidate => candidate.Type == type);
            var definition = Balance.UnitCatalog[row.Type];
            Assert.Equal(row.Name, definition.Name);
            Assert.Equal(row.Width, definition.Width);
            TestJson.AssertEqual(row.Floors, FloorsOf(row.Type));
            TestJson.AssertEqual(row.Cost, definition.Cost);
            Assert.Equal(row.People, definition.Capacity?.People);
            Assert.Equal(row.Stars, definition.UnlockStars);
        }

        [Fact(DisplayName = "marks customer-driven units with a customer capacity and no fixed count")]
        public void CustomerDrivenUnits()
        {
            foreach (var type in new[] { "fast-food", "restaurant", "retail-shop" })
            {
                TestJson.AssertEqual(new UnitCapacity { Role = "customers", People = null }, Balance.UnitCatalog[type].Capacity);
            }
        }

        [Fact(DisplayName = "limits standard and service shafts to 30 floors and leaves express unlimited")]
        public void ShaftHeights()
        {
            TestJson.AssertEqual(new ShaftHeight { MaxFloorsServed = 30 }, Balance.UnitCatalog["standard-elevator"].Height);
            TestJson.AssertEqual(new ShaftHeight { MaxFloorsServed = 30 }, Balance.UnitCatalog["service-elevator"].Height);
            TestJson.AssertEqual(new ShaftHeight { MaxFloorsServed = null }, Balance.UnitCatalog["express-elevator"].Height);
        }

        [Theory(DisplayName = "keeps %s above ground")]
        [InlineData("office")]
        [InlineData("condo")]
        [InlineData("single-room")]
        [InlineData("double-room")]
        [InlineData("suite")]
        public void KeepsUnitsAboveGround(string unitType)
        {
            Assert.Equal("above-ground", Balance.UnitCatalog[unitType].Placement.Zone);
        }

        [Fact(DisplayName = "keeps parking, recycling and subway in basements")]
        public void KeepsParkingInBasements()
        {
            Assert.Equal("basement", Balance.UnitCatalog["parking-ramp"].Placement.Zone);
            Assert.Equal("basement", Balance.UnitCatalog["parking-space"].Placement.Zone);
            Assert.Equal("basement", Balance.UnitCatalog["recycling-center"].Placement.Zone);
            Assert.Equal("lowest-basement", Balance.UnitCatalog["subway-station"].Placement.Zone);
        }

        [Fact(DisplayName = "lets parking go anywhere in the basement and ties recycling to an existing one")]
        public void ParkingAndRecyclingPlacement()
        {
            TestJson.AssertEqual(new PlacementFlags { Zone = "basement" }, Balance.UnitCatalog["parking-space"].Placement);
            TestJson.AssertEqual(new PlacementFlags { Zone = "basement" }, Balance.UnitCatalog["parking-ramp"].Placement);
            Assert.True(Balance.UnitCatalog["recycling-center"].Placement.MustTouchExistingSameUnit);
        }

        [Fact(DisplayName = "lets escalators go on any floor and charges them $15,000 a week")]
        public void EscalatorPlacementAndUpkeep()
        {
            TestJson.AssertEqual(new PlacementFlags { Zone = "any" }, Balance.UnitCatalog["escalator"].Placement);
            TestJson.AssertEqual(
                new UpkeepRule
                {
                    Basis = "per-unit",
                    AmountByStars = new List<StarDependentAmount> { new StarDependentAmount { MinStars = 1, Amount = 15_000 } },
                },
                Balance.WeeklyUpkeep["escalator"]);
        }

        [Fact(DisplayName = "sets the elevator rules")]
        public void ElevatorRules()
        {
            foreach (var type in new[] { "standard-elevator", "service-elevator", "express-elevator" })
            {
                Assert.Equal(8, Balance.UnitCatalog[type].Placement.MaxCarsPerShaft);
                Assert.True(Balance.UnitCatalog[type].Placement.MustBeSeparatedFromOtherShafts);
            }
            Assert.Equal("basements-main-and-sky-lobbies", Balance.UnitCatalog["express-elevator"].Placement.ElevatorStops);
            Assert.True(Balance.UnitCatalog["service-elevator"].Placement.StaffOnly);
        }

        [Fact(DisplayName = "puts lobbies on lobby floors and the cathedral above floor 100")]
        public void LobbyAndCathedralPlacement()
        {
            Assert.Equal("lobby-floors", Balance.UnitCatalog["lobby"].Placement.Zone);
            Assert.Equal("above-top-floor", Balance.UnitCatalog["cathedral"].Placement.Zone);
            Assert.Equal(new double[] { 15, 30, 45, 60, 75, 90 }, Balance.TowerLayout.SkyLobbyFloors);
        }

        [Fact(DisplayName = "matches the GDD limits per tower")]
        public void MatchesGddLimits()
        {
            var expected = new JsRecord<double>();
            expected.Set("elevator-shafts", 24);
            expected.Set("stairs-and-escalators", 64);
            expected.Set("medical", 10);
            expected.Set("entertainment", 16);
            expected.Set("commercial", 512);
            expected.Set("parking", 512);
            expected.Set("subway", 1);
            expected.Set("cathedral", 1);
            TestJson.AssertEqual(expected, Balance.TowerLimits);
        }

        [Fact(DisplayName = "assigns each limited unit to its group")]
        public void AssignsLimitGroups()
        {
            string[] MembersOf(string group) =>
                Sorted(Shared.Units.UnitTypes.Where(type => Balance.UnitCatalog[type].LimitGroup == group));

            Assert.Equal(new[] { "express-elevator", "service-elevator", "standard-elevator" }, MembersOf("elevator-shafts"));
            Assert.Equal(new[] { "escalator", "stairs" }, MembersOf("stairs-and-escalators"));
            Assert.Equal(new[] { "medical-center" }, MembersOf("medical"));
            Assert.Equal(new[] { "cinema", "party-hall" }, MembersOf("entertainment"));
            Assert.Equal(new[] { "fast-food", "restaurant", "retail-shop" }, MembersOf("commercial"));
            Assert.Equal(new[] { "parking-space" }, MembersOf("parking"));
            Assert.Equal(new[] { "subway-station" }, MembersOf("subway"));
            Assert.Equal(new[] { "cathedral" }, MembersOf("cathedral"));
        }

        [Fact(DisplayName = "starts at $2,000,000 and caps at $99,999,999")]
        public void StartingMoneyAndCap()
        {
            Assert.Equal(2_000_000, Balance.StartingMoney);
            Assert.Equal(99_999_999, Balance.MoneyCap);
        }

        [Fact(DisplayName = "uses the GDD population thresholds")]
        public void PopulationThresholds()
        {
            var expected = new JsRecord<double>();
            expected.Set("1", 300);
            expected.Set("2", 1_000);
            expected.Set("3", 5_000);
            expected.Set("4", 10_000);
            expected.Set("5", 15_000);
            TestJson.AssertEqual(expected, Balance.StarPopulationThresholds);
        }

        [Fact(DisplayName = "defaults to the normal level")]
        public void DefaultsToNormal()
        {
            Assert.Equal("normal", Balance.DefaultPriceLevel);
        }

        private static PriceTable Table(double high, double normal, double low, double minimum) =>
            new PriceTable { High = high, Normal = normal, Low = low, Minimum = minimum };

        [Fact(DisplayName = "matches the weekly rents for all four levels")]
        public void WeeklyRents()
        {
            TestJson.AssertEqual(Table(15_000, 10_000, 5_000, 2_000), Balance.WeeklyRent["office"]);
            TestJson.AssertEqual(Table(20_000, 15_000, 10_000, 4_000), Balance.WeeklyRent["retail-shop"]);
        }

        [Fact(DisplayName = "matches the hotel nightly prices for all four levels")]
        public void HotelNightlyPrices()
        {
            TestJson.AssertEqual(Table(3_000, 2_000, 1_500, 500), Balance.HotelNightlyPrice["single-room"]);
            TestJson.AssertEqual(Table(4_500, 3_000, 2_000, 800), Balance.HotelNightlyPrice["double-room"]);
            TestJson.AssertEqual(Table(9_000, 6_000, 4_000, 1_500), Balance.HotelNightlyPrice["suite"]);
        }

        [Fact(DisplayName = "matches the condo sale prices for all four levels")]
        public void CondoSalePrices()
        {
            TestJson.AssertEqual(Table(230_000, 175_000, 115_000, 45_000), Balance.CondoSalePrice);
        }

        private static List<IncomeBracket> Brackets(params (double Min, double Amount)[] items) =>
            items.Select(item => new IncomeBracket { MinCustomers = item.Min, Amount = item.Amount }).ToList();

        [Fact(DisplayName = "matches fast food, restaurant, cinema and party hall")]
        public void DailyIncomeBrackets()
        {
            TestJson.AssertEqual(
                Brackets((0, -3_000), (25, 2_000), (35, 3_000), (50, 5_000)),
                Balance.DailyIncomeBrackets["fast-food"]);
            TestJson.AssertEqual(
                Brackets((0, -6_000), (25, 4_000), (35, 6_000), (50, 10_000)),
                Balance.DailyIncomeBrackets["restaurant"]);
            TestJson.AssertEqual(
                Brackets((0, 0), (40, 2_000), (80, 10_000), (100, 15_000)),
                Balance.DailyIncomeBrackets["cinema"]);
            TestJson.AssertEqual(
                Brackets((0, 0), (25, 5_000), (40, 10_000)),
                Balance.DailyIncomeBrackets["party-hall"]);
            Assert.Equal(300_000, Balance.CinemaMovieChangeCost);
        }

        [Fact(DisplayName = "keeps every bracket list sorted and starting at zero customers")]
        public void BracketsAreSorted()
        {
            foreach (var brackets in Balance.DailyIncomeBrackets.Values)
            {
                Assert.Equal(0, brackets[0].MinCustomers);
                var thresholds = brackets.Select(bracket => bracket.MinCustomers).ToArray();
                Assert.Equal(thresholds.OrderBy(value => value).ToArray(), thresholds);
            }
        }

        [Fact(DisplayName = "pays 0 under 25 guests, 5,000 from 25 and 10,000 from 40")]
        public void PartyHallPayoutTiers()
        {
            double? PayoutFor(double guests) =>
                Balance.DailyIncomeBrackets["party-hall"].Where(bracket => guests >= bracket.MinCustomers).LastOrDefault()?.Amount;

            Assert.Equal(0, PayoutFor(0));
            Assert.Equal(0, PayoutFor(24));
            Assert.Equal(5_000, PayoutFor(25));
            Assert.Equal(5_000, PayoutFor(39));
            Assert.Equal(10_000, PayoutFor(40));
            Assert.Equal(10_000, PayoutFor(Balance.UnitCatalog["party-hall"].Capacity?.People ?? 0));
        }

        private static UpkeepRule Flat(string basis, double amount) =>
            new UpkeepRule
            {
                Basis = basis,
                AmountByStars = new List<StarDependentAmount> { new StarDependentAmount { MinStars = 1, Amount = amount } },
            };

        [Fact(DisplayName = "matches the economy spec table, section 8.2")]
        public void MatchesUpkeepTable()
        {
            var expected = new JsRecord<UpkeepRule>();
            expected.Set("floor", Flat("per-unit", 0));
            expected.Set("lobby", new UpkeepRule
            {
                Basis = "per-column",
                AmountByStars = new List<StarDependentAmount>
                {
                    new StarDependentAmount { MinStars = 1, Amount = 0 },
                    new StarDependentAmount { MinStars = 3, Amount = 300 },
                    new StarDependentAmount { MinStars = 4, Amount = 1_000 },
                },
            });
            expected.Set("stairs", Flat("per-unit", 0));
            expected.Set("escalator", Flat("per-unit", 15_000));
            expected.Set("standard-elevator", Flat("per-car", 10_000));
            expected.Set("office", Flat("per-unit", 0));
            expected.Set("condo", Flat("per-unit", 0));
            expected.Set("fast-food", Flat("per-unit", 0));
            expected.Set("single-room", Flat("per-unit", 2_000));
            expected.Set("double-room", Flat("per-unit", 3_000));
            expected.Set("suite", Flat("per-unit", 10_000));
            expected.Set("housekeeping", Flat("per-unit", 10_000));
            expected.Set("security", Flat("per-unit", 20_000));
            expected.Set("service-elevator", Flat("per-car", 10_000));
            expected.Set("restaurant", Flat("per-unit", 0));
            expected.Set("retail-shop", Flat("per-unit", 0));
            expected.Set("cinema", Flat("per-unit", 0));
            expected.Set("party-hall", Flat("per-unit", 20_000));
            expected.Set("express-elevator", Flat("per-car", 30_000));
            expected.Set("medical-center", Flat("per-unit", 0));
            expected.Set("parking-ramp", Flat("per-unit", 10_000));
            expected.Set("parking-space", Flat("per-unit", 0));
            expected.Set("recycling-center", Flat("per-unit", 50_000));
            expected.Set("subway-station", Flat("per-unit", 250_000));
            expected.Set("cathedral", Flat("per-unit", 200_000));
            expected.Set("obrador", Flat("per-unit", 10_000));
            expected.Set("cleaning-room", Flat("per-unit", 10_000));
            expected.Set("garden", Flat("per-unit", 5_000));
            expected.Set("lounge", Flat("per-unit", 5_000));
            expected.Set("library", Flat("per-unit", 10_000));
            expected.Set("gym", Flat("per-unit", 10_000));
            expected.Set("daycare", Flat("per-unit", 15_000));
            expected.Set("spa", Flat("per-unit", 20_000));
            expected.Set("coworking", Flat("per-unit", 8_000));
            expected.Set("data-center", Flat("per-unit", 60_000));
            expected.Set("terrace", Flat("per-unit", 5_000));
            expected.Set("viewpoint", Flat("per-unit", 10_000));
            expected.Set("rooftop-pool", Flat("per-unit", 25_000));
            expected.Set("helipad", Flat("per-unit", 40_000));
            TestJson.AssertEqual(expected, Balance.WeeklyUpkeep);
        }

        [Fact(DisplayName = "has a line for every unit type")]
        public void UpkeepHasEveryType()
        {
            Assert.Equal(Sorted(Shared.Units.UnitTypes), Sorted(Balance.WeeklyUpkeep.Keys));
        }

        [Fact(DisplayName = "keeps star bands sorted and starting at 1 star")]
        public void StarBandsAreSorted()
        {
            foreach (var rule in Balance.WeeklyUpkeep.Values)
            {
                Assert.Equal(1, rule.AmountByStars[0].MinStars);
                var bands = rule.AmountByStars.Select(band => band.MinStars).ToArray();
                Assert.Equal(bands.OrderBy(value => value).ToArray(), bands);
            }
        }
    }
}

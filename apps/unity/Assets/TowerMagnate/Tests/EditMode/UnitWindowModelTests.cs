using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// UnitWindowModel, a port of the web's unitWindowModel.test.ts. The views are built from
    /// state-every-unit.json with InspectionBuilders; a case that needs values the tower does not
    /// have sets them on the built view, as the web's test spreads its fixtures.
    /// </summary>
    public sealed class UnitWindowModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        static TowerState? state;

        static TowerState State => state ??= EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-every-unit.json")));

        /// <summary>The view of a unit or site of every-unit, built afresh.</summary>
        static UnitInspection View(string id)
        {
            var view = new UnitInspection();
            Assert.IsTrue(InspectionBuilders.FillUnit(State, id, view), id + " is in every-unit");
            return view;
        }

        const string Office = "u1";
        const string Condo = "u3";
        const string FastFood = "u5";
        const string SingleRoom = "u7";
        const string Suite = "u11";
        const string Housekeeping = "u13";
        const string Security = "u15";
        const string Restaurant = "u17";
        const string Shop = "u19";
        const string Cinema = "u21";
        const string MedicalCenter = "u25";
        const string ParkingSpace = "u29";
        const string Cathedral = "u35";
        const string CleaningRoom = "u39";
        const string Gym = "u47";
        const string Site = "u67";

        /// <summary>The web test's leased office: occupied, fair, 10.500 a week against 10.000.</summary>
        static UnitInspection LeasedOffice()
        {
            var view = View(Office);
            var lease = view.Details;
            Assert.AreEqual(UnitDetails.Lease, lease.Group);
            view.Name = null;
            view.Level = 12;
            lease.State = "occupied";
            lease.Evaluation = "fair";
            lease.Price = 10_500;
            lease.Appraisal = 10_000;
            lease.PriceBand = "high";
            lease.PriceMin = 2_000;
            lease.PriceMax = 20_000;
            lease.PriceStep = 1;
            lease.Listed = true;
            lease.WeeklyRent = 10_500;
            lease.NextPaymentStep = (4 * 24 + 9) * 360;
            lease.Workers.Clear();
            lease.Workers.AddRange(new[] { "p1", "p2", "p3", "p4" });
            lease.Customers.Clear();
            lease.HasEvaluationParts = false;
            return view;
        }

        static List<string> Ids(List<UnitRow> rows) => rows.Select(row => row.Id).ToList();

        [Test]
        public void LabelsLevels()
        {
            CollectionAssert.AreEqual(new[] { "Piso 12", "S2", "Catedral" },
                new[] { UnitWindowModel.LevelText(Strings, 12), UnitWindowModel.LevelText(Strings, -2), UnitWindowModel.LevelText(Strings, 102) });
        }

        [Test]
        public void TitlesWithTheCustomNameOrTheTypeAndLevel()
        {
            var office = LeasedOffice();
            Assert.AreEqual("Oficina · Piso 12", UnitWindowModel.Build(office, Strings).Title);
            Assert.IsNull(UnitWindowModel.Build(office, Strings).Subtitle, "no subtitle without a name");
            office.Name = "Mi estudio";
            var rows = UnitWindowModel.Build(office, Strings);
            Assert.AreEqual("Mi estudio", rows.Title);
            Assert.AreEqual("Oficina · Piso 12", rows.Subtitle, "the type and level under the name");
            Assert.AreEqual("Piso 12", rows.Location, "the floor only");
            Assert.AreEqual("Oficina", rows.TypeName);
        }

        [Test]
        public void KeepsATypedOrDraggedPriceInsideTheLimitsAndOnTheStep()
        {
            Assert.AreEqual(2_000, UnitWindowModel.ClampPrice(500, 2_000, 20_000, 1));
            Assert.AreEqual(20_000, UnitWindowModel.ClampPrice(99_999, 2_000, 20_000, 1));
            Assert.AreEqual(7_000, UnitWindowModel.ClampPrice(7_000.4, 2_000, 20_000, 1));
            Assert.AreEqual(7_000, UnitWindowModel.ClampPrice(7_004, 2_000, 20_000, 10));
        }

        [Test]
        public void PlacesTheAppraisalAlongTheBar()
        {
            Assert.AreEqual(50, UnitWindowModel.AppraisalPercent(11_000, 2_000, 20_000));
            Assert.AreEqual(0, UnitWindowModel.AppraisalPercent(1, 2_000, 20_000));
            Assert.AreEqual(100, UnitWindowModel.AppraisalPercent(30_000, 2_000, 20_000));
            Assert.AreEqual(0, UnitWindowModel.AppraisalPercent(5, 10, 10));
        }

        [Test]
        public void ReadsThePriceControlAndNoneForASoldCondoOrACinema()
        {
            var price = UnitWindowModel.PriceControlOf(LeasedOffice());
            Assert.IsTrue(price.HasValue);
            Assert.AreEqual((10_500d, 10_000d, "high", 2_000d, 20_000d, 1d),
                (price!.Value.Price, price.Value.Appraisal, price.Value.Band, price.Value.Min, price.Value.Max, price.Value.Step));
            Assert.AreEqual("Bajo", UnitWindowModel.PriceBandLabel(Strings, "low"));
            Assert.AreEqual("Normal", UnitWindowModel.PriceBandLabel(Strings, "normal"));
            Assert.AreEqual("Alto", UnitWindowModel.PriceBandLabel(Strings, "high"));
            var condo = View(Condo);
            Assert.AreEqual("sold", condo.Details.State, "u3 is sold in every-unit");
            Assert.IsNull(UnitWindowModel.PriceControlOf(condo));
            condo.Details.State = "forSale";
            Assert.IsNotNull(UnitWindowModel.PriceControlOf(condo));
            Assert.IsNull(UnitWindowModel.PriceControlOf(View(Cinema)));
        }

        [Test]
        public void TheRowsCarryThePriceTitleBandAndFairPriceMark()
        {
            var rows = UnitWindowModel.Build(LeasedOffice(), Strings);
            Assert.AreEqual("Precio por semana", rows.PriceLabel);
            Assert.AreEqual("Alto", rows.PriceBandLabel);
            Assert.AreEqual("Precio justo $10.000", rows.AppraisalMark);
            var parking = UnitWindowModel.Build(View(ParkingSpace), Strings);
            Assert.AreEqual("Precio por hora, igual en todas las cocheras", parking.PriceLabel);
            Assert.IsNull(parking.PriceBandLabel, "the parking price has no band");
            Assert.IsNull(parking.AppraisalMark, "nor a fair price");
            Assert.IsNull(UnitWindowModel.Build(View(Cinema), Strings).PriceLabel);
        }

        [Test]
        public void ReadsTheBuildersPriorityOfASiteOnly()
        {
            var site = View(Site);
            Assert.IsTrue(site.IsSite);
            Assert.AreEqual(true, UnitWindowModel.PriorityOf(site), "u67 has priority in every-unit");
            site.Details.Priority = false;
            Assert.AreEqual(false, UnitWindowModel.PriorityOf(site));
            Assert.IsNull(UnitWindowModel.PriorityOf(LeasedOffice()));
            Assert.IsNull(UnitWindowModel.PriorityOf(View(Gym)));
        }

        [Test]
        public void ReadsWhetherACondoOfficeOrShopIsListed()
        {
            var office = LeasedOffice();
            Assert.AreEqual(true, UnitWindowModel.ListedOf(office));
            office.Details.Listed = false;
            Assert.AreEqual(false, UnitWindowModel.ListedOf(office));
            Assert.IsNotNull(UnitWindowModel.ListedOf(View(Condo)));
            Assert.IsNull(UnitWindowModel.ListedOf(View(Suite)));
            Assert.IsNull(UnitWindowModel.ListedOf(View(Gym)));
        }

        [Test]
        public void ASoldCondoHasNoListedSwitchAndOffersTheBuyback()
        {
            var condo = UnitWindowModel.Build(View(Condo), Strings);
            Assert.IsNull(condo.Listed);
            Assert.IsTrue(condo.BuyBack);
            var forSale = View(Condo);
            forSale.Details.State = "forSale";
            var rows = UnitWindowModel.Build(forSale, Strings);
            Assert.IsNotNull(rows.Listed);
            Assert.AreEqual("En venta", rows.ListedLabel);
            Assert.IsFalse(rows.BuyBack);
            Assert.AreEqual("En renta", UnitWindowModel.Build(LeasedOffice(), Strings).ListedLabel);
        }

        [Test]
        public void KeepsHoursAtLeastOneHourApart()
        {
            Assert.AreEqual((8, 20), UnitWindowModel.ClampHours(8, 20, true));
            Assert.AreEqual((19, 20), UnitWindowModel.ClampHours(21, 20, true));
            Assert.AreEqual((8, 9), UnitWindowModel.ClampHours(8, 8, false));
            Assert.AreEqual((23, 24), UnitWindowModel.ClampHours(24, 24, true));
            Assert.AreEqual((0, 1), UnitWindowModel.ClampHours(0, 0, false));
        }

        [Test]
        public void GroupsThePeopleOfEachUnitType()
        {
            List<string> Groups(UnitInspection view) => UnitWindowModel.PeopleGroups(view, Strings).Select(group => group.Id).ToList();
            CollectionAssert.AreEqual(new[] { "workers" }, Groups(LeasedOffice()));
            Assert.AreEqual(4, UnitWindowModel.PeopleGroups(LeasedOffice(), Strings)[0].People.Count);
            Assert.AreEqual(UnitWindowModel.OfficePeopleColumns, UnitWindowModel.PeopleGroups(LeasedOffice(), Strings)[0].Columns);
            CollectionAssert.AreEqual(new[] { "residents" }, Groups(View(Condo)));
            CollectionAssert.AreEqual(new[] { "tenants" }, Groups(View(Suite)));
            CollectionAssert.AreEqual(new[] { "staff", "customers" }, Groups(View(Shop)));
            CollectionAssert.AreEqual(new[] { "maids" }, Groups(View(Housekeeping)));
            CollectionAssert.AreEqual(new[] { "officers" }, Groups(View(Security)));
            CollectionAssert.AreEqual(new[] { "doctors", "customers" }, Groups(View(MedicalCenter)));
            CollectionAssert.AreEqual(new[] { "staff", "customers" }, Groups(View(Cathedral)));
            var cleaners = UnitWindowModel.PeopleGroups(View(CleaningRoom), Strings).Single();
            Assert.AreEqual(("cleaners", "Limpiadores", "cleaner"), (cleaners.Id, cleaners.Label, cleaners.Kind));
            var officers = UnitWindowModel.PeopleGroups(View(Security), Strings).Single();
            Assert.AreEqual(("Seguridad", "police"), (officers.Label, officers.Kind));
            var cinema = View(Cinema);
            cinema.Details.Workers.Clear();
            CollectionAssert.AreEqual(new[] { "audience" }, Groups(cinema), "a cinema without staff shows the audience only");
            cinema.Details.Workers.Add("p4");
            CollectionAssert.AreEqual(new[] { "staff", "audience" }, Groups(cinema));
            var parking = View(ParkingSpace);
            parking.Details.Holder = "p9";
            parking.Details.HolderKind = "resident";
            CollectionAssert.AreEqual(new[] { "holder" }, Groups(parking));
            parking.Details.Holder = null;
            CollectionAssert.IsEmpty(Groups(parking));
            var noDetails = View(Cinema);
            noDetails.HasDetails = false;
            CollectionAssert.IsEmpty(Groups(noDetails));
        }

        [Test]
        public void ShowsWhatAServiceUnitDoesAndWhatItCostsAWeek()
        {
            var gym = View(Gym);
            var service = gym.Details;
            Assert.AreEqual(UnitDetails.Service, service.Group);
            service.Upkeep = 10_000;
            service.HasSynergy = true;
            service.SynergyTargets.Clear();
            service.SynergyTargets.Add("condo");
            service.SynergyLevels = 2;
            service.SynergyCells = 30;
            service.SynergyPercent = 10;
            service.SynergyLifted = 3;
            service.HasCalm = false;
            var rows = UnitWindowModel.Rows(gym, Strings).Select(row => (row.Id, row.Value)).ToList();
            CollectionAssert.AreEqual(new[]
            {
                ("status", "En servicio"),
                ("synergy", "Departamento +10% (a 2 pisos y 30 casilleros)"),
                ("lifted", "3"),
                ("upkeep", "$10.000 por semana"),
            }, rows);
        }

        [Test]
        public void DescribesALeasedOffice()
        {
            var rows = UnitWindowModel.Rows(LeasedOffice(), Strings).Select(row => (row.Label, row.Value)).ToList();
            CollectionAssert.AreEqual(new[] { ("Estado", "Ocupada"), ("Evaluación", "Regular"), ("Renta semanal", "$10.500") }, rows);
        }

        [Test]
        public void NamesTheUnitThatUsesAParkingSpace()
        {
            var space = View(ParkingSpace);
            space.Details.State = "assigned";
            space.Details.HolderUnitId = "u3";
            var rows = UnitWindowModel.Rows(space, Strings, id => id == "u3" ? "Condominio · Piso 5" : null).Select(row => (row.Label, row.Value)).ToList();
            CollectionAssert.AreEqual(new[] { ("Estado", "Asignada"), ("Usada por", "Condominio · Piso 5") }, rows);
        }

        [Test]
        public void ShowsTheNextPaymentOfARentedShopAsAChip()
        {
            var shop = LeasedOffice();
            shop.Type = "retail-shop";
            var rows = UnitWindowModel.Rows(shop, Strings);
            CollectionAssert.AreEqual(new[] { "Estado", "Evaluación", "Próximo pago", "Renta semanal" }, rows.Select(row => row.Label).ToList());
            Assert.AreEqual("Viernes 09:00", rows[2].Value, "day 4 is a Friday");
            var built = UnitWindowModel.Build(shop, Strings);
            CollectionAssert.AreEqual(new[] { "status", "evaluation" }, Ids(built.Tiles));
            CollectionAssert.AreEqual(new[] { "nextPayment" }, Ids(built.Chips));
            CollectionAssert.AreEqual(new[] { "weeklyRent" }, Ids(built.Lines));
        }

        [Test]
        public void GivesAPricedConstructionSiteThePriceControlAndTheListingSwitch()
        {
            var site = View(Site);
            var price = UnitWindowModel.PriceControlOf(site);
            Assert.IsTrue(price.HasValue, "an office site is priced");
            Assert.AreEqual(12_000, price!.Value.Price, "the price the player chose");
            Assert.AreEqual(false, UnitWindowModel.ListedOf(site), "listed false in every-unit");
            CollectionAssert.AreEqual(new[] { ("status", "En construcción") }, UnitWindowModel.Rows(site, Strings).Select(row => (row.Id, row.Value)).ToList());
            var rows = UnitWindowModel.Build(site, Strings);
            Assert.AreEqual(true, rows.Priority);
            Assert.AreEqual("Precio por semana", rows.PriceLabel);
            site.Details.HasPricing = false;
            site.Details.HasListed = false;
            Assert.IsNull(UnitWindowModel.PriceControlOf(site));
            Assert.IsNull(UnitWindowModel.ListedOf(site));
        }

        [Test]
        public void DescribesAnOfficeForRentWithoutAContract()
        {
            var office = LeasedOffice();
            office.Details.State = "forRent";
            office.Details.Evaluation = null;
            office.Details.NextPaymentStep = null;
            office.Details.WeeklyRent = null;
            CollectionAssert.AreEqual(new[] { "En alquiler", "Sin evaluar" }, UnitWindowModel.Rows(office, Strings).Select(row => row.Value).ToList());
        }

        [Test]
        public void ShowsNoStatusTileNoNextEvaluationAndTheAppraisalForACondo()
        {
            var condo = View(Condo);
            Assert.IsTrue(UnitWindowModel.IsSoldCondo(condo));
            Assert.Greater(condo.Details.Appraisal, 0);
            CollectionAssert.AreEqual(new[] { "evaluation", "appraisal" }, Ids(UnitWindowModel.Rows(condo, Strings)));
            Assert.AreEqual("Tasación", UnitWindowModel.Rows(condo, Strings)[1].Label);
            condo.Details.State = "forSale";
            Assert.IsFalse(UnitWindowModel.IsSoldCondo(condo));
            CollectionAssert.AreEqual(new[] { "evaluation", "appraisal" }, Ids(UnitWindowModel.Rows(condo, Strings)));
        }

        [Test]
        public void ReadsAHotelRoomStateFromTheView()
        {
            string StateOf(string value)
            {
                var room = View(SingleRoom);
                room.Details.State = value;
                return UnitWindowModel.Rows(room, Strings)[0].Value;
            }
            Assert.AreEqual("Libre", StateOf("clean"));
            Assert.AreEqual("Sucia", StateOf("dirty"));
            Assert.AreEqual("Con plaga", StateOf("infested"));
            Assert.AreEqual("Ocupada", StateOf("occupied"));
        }

        [Test]
        public void NeverShowsTheCheckOutTime()
        {
            var room = View(Suite);
            room.Details.State = "occupied";
            room.Details.CheckoutStep = 1000;
            CollectionAssert.AreEqual(new[] { "status", "evaluation" }, Ids(UnitWindowModel.Rows(room, Strings)));
        }

        [Test]
        public void ShowsTheFilmWeekAndDayOfACinema()
        {
            var cinema = View(Cinema);
            cinema.Details.FilmWeek = 3;
            cinema.Details.FilmAgeDays = 15;
            var row = UnitWindowModel.Rows(cinema, Strings).Single();
            Assert.AreEqual(("film", "Película", "Semana 3 (día 15)", RowTone.Plain), (row.Id, row.Label, row.Value, row.Tone));
            Assert.IsTrue(UnitWindowModel.Build(cinema, Strings).FilmChange);
            cinema.Details.FilmWeek = null;
            cinema.Details.FilmAgeDays = null;
            CollectionAssert.IsEmpty(UnitWindowModel.Rows(cinema, Strings), "no film row while the film is unknown");
        }

        [Test]
        public void ShowsTheDirtyRoomsOfAHousekeepingUnitAndNoCountOfMaids()
        {
            var housekeeping = View(Housekeeping);
            housekeeping.Details.DirtyRooms = 11;
            var row = UnitWindowModel.Rows(housekeeping, Strings).Single();
            Assert.AreEqual(("dirtyRooms", "Habitaciones sucias en la torre", "11"), (row.Id, row.Label, row.Value));
            Assert.IsNull(UnitWindowModel.PriceControlOf(housekeeping));
        }

        static UnitInspection Venue(string id)
        {
            var food = View(id);
            if (!food.HasDetails || food.Details.Group != UnitDetails.Venue)
            {
                // A venue without a summary yet: the web test's details.
                food.HasDetails = true;
                food.Details.Group = UnitDetails.Venue;
            }
            var venue = food.Details;
            venue.Served = 30;
            venue.Opens = 8;
            venue.Closes = 20;
            venue.HoursOpen = 8;
            venue.HoursClose = 20;
            venue.Enabled = true;
            venue.ActiveToday = true;
            venue.ResultToday = -3_000;
            venue.Today.Clear();
            venue.Today.AddRange(new double[] { 0, 10 });
            venue.Average.Clear();
            venue.Average.AddRange(new double[] { 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 20 });
            return food;
        }

        static string Points(List<ChartPoint> points) =>
            string.Join(" ", points.Select(point => point.X.ToString(CultureInfo.InvariantCulture) + "," + point.Y.ToString(CultureInfo.InvariantCulture)));

        [Test]
        public void ShowsTheResultAndHoursOfAVenueAndChartsBothLines()
        {
            var food = Venue(FastFood);
            var row = UnitWindowModel.Rows(food, Strings).Single();
            Assert.AreEqual(("result", "Resultado de hoy", "-$3.000", RowTone.Bad), (row.Id, row.Label, row.Value, row.Tone));
            var restaurant = Venue(Restaurant);
            var last = UnitWindowModel.Rows(restaurant, Strings).Last();
            Assert.AreEqual(("hours", "08:00 a 20:00"), (last.Id, last.Value));
            Assert.AreEqual(1, UnitWindowModel.Build(food, Strings).Tiles.Count);
            CollectionAssert.AreEqual(new[] { "venues", "upkeep" }, UnitWindowModel.FinanceCategoriesOf("fast-food"));
            CollectionAssert.IsEmpty(UnitWindowModel.FinanceCategoriesOf("security"));

            var chart = UnitWindowModel.Chart(food.Details);
            Assert.AreEqual(20, chart.Max);
            // The chart spans the day: 08:30 is at 56.7 of 160, 09:30 at 63.3.
            Assert.AreEqual("56.7,48 63.3,24", Points(chart.Today));
            Assert.AreEqual(12, chart.Average.Count);
            Assert.IsTrue(Points(chart.Average).EndsWith("130,0"));
            Assert.AreEqual(("00:00", "24:00"), (chart.From, chart.To));
            // Closed before 08:00 and from 20:00.
            CollectionAssert.AreEqual(new[] { (0f, 53.3f), (133.3f, 26.7f) }, chart.Closed.Select(span => (span.X, span.Width)).ToList());
            Assert.AreEqual(12, chart.PointX.Count);
            // A fast food set to 11:00 to 14:00 is veiled outside those hours.
            food.Details.HoursOpen = 11;
            food.Details.HoursClose = 14;
            CollectionAssert.AreEqual(new[] { (0f, 73.3f), (93.3f, 66.7f) }, UnitWindowModel.Chart(food.Details).Closed.Select(span => (span.X, span.Width)).ToList());
            food.Details.Today.Clear();
            food.Details.Average.Clear();
            var empty = UnitWindowModel.Chart(food.Details);
            Assert.AreEqual(0, empty.Today.Count + empty.Average.Count);

            var built = UnitWindowModel.Build(food, Strings);
            Assert.IsNotNull(built.Chart);
            Assert.IsTrue(built.VenueControls, "a fast food has the switch and the hours");
            Assert.AreEqual((11, 14), (built.HoursOpen, built.HoursClose));
            Assert.IsFalse(UnitWindowModel.Build(restaurant, Strings).VenueControls, "a restaurant has no hours control");
            Assert.IsNotNull(UnitWindowModel.Build(restaurant, Strings).Chart, "a restaurant has the chart");
        }

        [Test]
        public void HasNoRowsOrPriceForATypeWithoutDetails()
        {
            var cinema = View(Cinema);
            cinema.HasDetails = false;
            CollectionAssert.IsEmpty(UnitWindowModel.Rows(cinema, Strings));
            Assert.IsNull(UnitWindowModel.PriceControlOf(cinema));
            var security = View(Security);
            security.HasDetails = false;
            CollectionAssert.AreEqual(new[] { "status" }, Ids(UnitWindowModel.Rows(security, Strings)), "security is in service without details");
        }

        [Test]
        public void ColorsTheEvaluationLikeTheOverlay()
        {
            Assert.AreEqual(RowTone.Good, UnitWindowModel.EvaluationView(Strings, "good").Tone);
            Assert.AreEqual(RowTone.Bad, UnitWindowModel.EvaluationView(Strings, "poor").Tone);
            Assert.AreEqual(("Sin evaluar", RowTone.Plain), UnitWindowModel.EvaluationView(Strings, null));
        }

        [Test]
        public void TonesTheStateAndEvaluationTiles()
        {
            var office = LeasedOffice();
            var rows = UnitWindowModel.Rows(office, Strings);
            Assert.AreEqual((RowTone.Good, RowTone.Warn), (rows[0].Tone, rows[1].Tone));
            office.Details.State = "forRent";
            office.Details.Evaluation = "good";
            rows = UnitWindowModel.Rows(office, Strings);
            Assert.AreEqual((RowTone.Plain, RowTone.Good), (rows[0].Tone, rows[1].Tone));
            office.Details.Evaluation = "poor";
            Assert.AreEqual(RowTone.Bad, UnitWindowModel.Rows(office, Strings)[1].Tone);
        }

        [Test]
        public void DisablesTheFilmChangeUnder300000WithAReason()
        {
            var poor = UnitWindowModel.FilmChange(299_999, false, Strings);
            Assert.AreEqual((true, "No alcanza el dinero."), (poor.Disabled, poor.Tooltip));
            var rich = UnitWindowModel.FilmChange(300_000, false, Strings);
            Assert.AreEqual((false, (string?)null), (rich.Disabled, rich.Tooltip));
            Assert.IsTrue(UnitWindowModel.FilmChange(1_000_000, true, Strings).Disabled);
        }

        [Test]
        public void ListsUpgradesWithLevelPriceAndWhatCannotBeBought()
        {
            var view = View(Security);
            view.Upgrades.Clear();
            view.Upgrades.Add(new UpgradeView { Id = "cameras", Level = 1, MaxLevel = 3, NextPrice = 50_000 });
            view.Upgrades.Add(new UpgradeView { Id = "accessControl", Level = 2, MaxLevel = 2, NextPrice = null });
            var rows = UnitWindowModel.UpgradeRows(view, 49_999, false, Strings);
            CollectionAssert.AreEqual(new[] { ("cameras", "Cámaras", "1/3", true), ("accessControl", "Control de acceso", "2/2", true) },
                rows.Select(row => (row.Id, row.Label, row.LevelText, row.Disabled)).ToList());
            Assert.IsNotNull(rows[0].Tooltip);
            Assert.IsNull(rows[1].PriceText);
            Assert.AreEqual("$50.000", rows[0].PriceText);
            Assert.IsFalse(UnitWindowModel.UpgradeRows(view, 50_000, false, Strings)[0].Disabled);
            Assert.IsTrue(UnitWindowModel.UpgradeRows(view, 50_000, true, Strings)[0].Disabled);
            view.Upgrades.Clear();
            CollectionAssert.IsEmpty(UnitWindowModel.UpgradeRows(view, 0, false, Strings));
        }

        [Test]
        public void EveryUnitOfTheTowerBuildsItsRows()
        {
            foreach (var id in State.Units.Keys.Concat(State.Sites.Keys))
            {
                var rows = UnitWindowModel.Build(View(id), Strings, other => other);
                Assert.IsNotEmpty(rows.Title, id);
            }
        }

        // ---- Evaluation reasons of an office ----

        static UnitInspection OfficeWith(double occupantScore = 2, double fairPrice = 10_500, string? mainCause = null, string? parking = null, bool parts = true)
        {
            var office = LeasedOffice();
            var details = office.Details;
            details.HasEvaluationParts = parts;
            var view = details.EvaluationParts;
            view.OccupantScore = occupantScore;
            view.FairPrice = fairPrice;
            view.Noisy = false;
            view.MainCause = mainCause;
            view.NeighborPull = false;
            view.Parking = parking;
            view.Synergies.Clear();
            return office;
        }

        static (string[] Good, string[] Bad) ReasonsOf(UnitInspection view)
        {
            var reasons = UnitWindowModel.Reasons(view, Strings);
            Assert.IsNotNull(reasons);
            return (reasons!.Good.ToArray(), reasons.Bad.ToArray());
        }

        [Test]
        public void HasNoReasonsForAUnitWithoutParts()
        {
            Assert.IsNull(UnitWindowModel.Reasons(OfficeWith(parts: false), Strings));
            Assert.IsNull(UnitWindowModel.Reasons(View(Gym), Strings));
        }

        [Test]
        public void ListsACalmPlaceInFavor()
        {
            var (good, bad) = ReasonsOf(OfficeWith());
            CollectionAssert.AreEqual(new[] { "Ambiente tranquilo" }, good);
            CollectionAssert.IsEmpty(bad);
        }

        [Test]
        public void ListsADearRentAndTheMainCauseOfStressAgainst()
        {
            var (good, bad) = ReasonsOf(OfficeWith(occupantScore: 3, fairPrice: 10_499, mainCause: "wait"));
            CollectionAssert.IsEmpty(good);
            CollectionAssert.AreEqual(new[] { "Alquiler caro", "Demasiada espera de ascensor" }, bad);
        }

        [Test]
        public void ListsParkingInFavorOrAgainst()
        {
            CollectionAssert.Contains(ReasonsOf(OfficeWith(parking: "has")).Good, "Con cochera");
            CollectionAssert.Contains(ReasonsOf(OfficeWith(parking: "missing")).Bad, "Sin cochera");
            var (good, bad) = ReasonsOf(OfficeWith());
            Assert.IsFalse(good.Concat(bad).Any(reason => reason.Contains("cochera")));
        }

        [Test]
        public void ListsARentUnderTheFairPriceAsCheapAndARentAtItAsNothing()
        {
            CollectionAssert.AreEqual(new[] { "Alquiler barato", "Ambiente tranquilo" }, ReasonsOf(OfficeWith(fairPrice: 10_501)).Good);
            CollectionAssert.AreEqual(new[] { "Ambiente tranquilo" }, ReasonsOf(OfficeWith(fairPrice: 10_500)).Good);
        }

        [Test]
        public void NamesEachCauseOfStressAsWhatIsWrongWithThePlace()
        {
            string[] CauseOf(string? cause) => ReasonsOf(OfficeWith(occupantScore: 3, mainCause: cause)).Bad;
            CollectionAssert.AreEqual(new[] { "Demasiado ruido" }, CauseOf("noise"));
            CollectionAssert.AreEqual(new[] { "Demasiada suciedad" }, CauseOf("dirt"));
            CollectionAssert.AreEqual(new[] { "Oficina demasiado lejos" }, CauseOf("walk"));
            CollectionAssert.AreEqual(new[] { "Demasiadas escaleras" }, CauseOf("stairs"));
            CollectionAssert.AreEqual(new[] { "Viajes en ascensor muy largos" }, CauseOf("ride"));
            CollectionAssert.AreEqual(new[] { "Colas de ascensor llenas" }, CauseOf("queue"));
            CollectionAssert.AreEqual(new[] { "Difícil de llegar" }, CauseOf("noRoute"));
            CollectionAssert.IsEmpty(CauseOf(null));
        }

        [Test]
        public void TurnsTheReasonsIntoTooltipLines()
        {
            var reasons = new UnitReasons();
            reasons.Good.Add("Con cochera");
            reasons.Bad.Add("Ruido cerca");
            reasons.Bad.Add("Sin x");
            CollectionAssert.AreEqual(new[] { ("+ Con cochera", RowTone.Good), ("- Ruido cerca", RowTone.Bad), ("- Sin x", RowTone.Bad) },
                UnitWindowModel.ReasonLines(reasons).Select(line => (line.Text, line.Tone)).ToList());
            var built = UnitWindowModel.Build(OfficeWith(parking: "has"), Strings);
            CollectionAssert.AreEqual(new[] { "+ Ambiente tranquilo", "+ Con cochera" }, built.Reasons.Select(line => line.Text).ToList());
        }

        [Test]
        public void OccupantStressHasNoRow()
        {
            foreach (var view in new[] { LeasedOffice(), View(Condo), View(Suite) })
            {
                CollectionAssert.DoesNotContain(Ids(UnitWindowModel.Rows(view, Strings)), "occupantStress");
            }
        }

        // ---- Evaluation reasons of other units ----

        static void SetParts(UnitInspection view, double occupantScore, string? mainCause, string? parking)
        {
            view.Details.HasEvaluationParts = true;
            var parts = view.Details.EvaluationParts;
            parts.OccupantScore = occupantScore;
            parts.FairPrice = 10_000;
            parts.MainCause = mainCause;
            parts.Parking = parking;
            parts.Synergies.Clear();
        }

        [Test]
        public void NamesTheResidentsOfACondoAndNeverItsPrice()
        {
            var condo = View(Condo);
            condo.Details.Price = 9_000;
            SetParts(condo, 4, "stairs", "missing");
            var (good, bad) = ReasonsOf(condo);
            CollectionAssert.IsEmpty(good);
            CollectionAssert.AreEqual(new[] { "Demasiadas escaleras", "Sin cochera" }, bad);
            condo.Details.Price = 10_001;
            CollectionAssert.DoesNotContain(ReasonsOf(condo).Bad, "Precio alto");
        }

        [Test]
        public void NamesTheGuestsAndTheRateOfAHotelRoom()
        {
            var room = View(Suite);
            room.Details.Price = 12_000;
            SetParts(room, 1, "stairs", "has");
            var (good, bad) = ReasonsOf(room);
            CollectionAssert.AreEqual(new[] { "Ambiente tranquilo", "Con cochera" }, good);
            CollectionAssert.AreEqual(new[] { "Tarifa cara" }, bad);
            room.Details.Price = 1;
            CollectionAssert.Contains(ReasonsOf(room).Good, "Tarifa barata");
            var single = View(SingleRoom);
            single.Details.Price = 1;
            SetParts(single, 4, "walk", "missing");
            CollectionAssert.Contains(ReasonsOf(single).Bad, "Habitación demasiado lejos");
        }

        [Test]
        public void ListsNothingForAStressedShopWithNoCauseNamed()
        {
            var shop = LeasedOffice();
            shop.Type = "retail-shop";
            shop.Details.Price = 10_000;
            SetParts(shop, 4, null, null);
            var (good, bad) = ReasonsOf(shop);
            CollectionAssert.IsEmpty(good);
            CollectionAssert.IsEmpty(bad);
        }

        [Test]
        public void ListsTheServicesNearbyInFavor()
        {
            var office = OfficeWith();
            office.Details.EvaluationParts.Synergies.Add("gym");
            CollectionAssert.Contains(ReasonsOf(office).Good, "Gimnasio cerca");
        }
    }
}

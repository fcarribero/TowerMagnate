using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>PersonWindowModel, a port of the web's personWindowModel.test.ts and personBio.test.ts.</summary>
    public sealed class PersonWindowModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        const double Day = 8640;

        static readonly NamedUnit Office = new NamedUnit(null, "office", 3);
        static readonly NamedUnit Named = new NamedUnit("Estudio", "office", -2);

        static NamedUnit? UnitOf(string id)
        {
            switch (id)
            {
                case "u1": return Office;
                case "u2": return Named;
                default: return null;
            }
        }

        static Dictionary<string, double> None() => new Dictionary<string, double>
        {
            ["wait"] = 0, ["ride"] = 0, ["stairs"] = 0, ["queue"] = 0, ["noRoute"] = 0, ["walk"] = 0,
            ["noise"] = 0, ["dirt"] = 0, ["calm"] = 0, ["parking"] = 0, ["parkingPrice"] = 0,
        };

        static Dictionary<string, double> With(params (string Cause, double Minutes)[] causes)
        {
            var all = None();
            foreach (var (cause, minutes) in causes) all[cause] = minutes;
            return all;
        }

        static PersonInspection Heading(bool has, string kind = "", string? unitId = null, int level = 0)
        {
            return new PersonInspection { HasDestination = has, DestinationKind = kind, DestinationUnitId = unitId, DestinationLevel = level };
        }

        // ---- person window text ----

        [Test]
        public void TitlesTheWindowWithTheNameOrTheKindWhenUnnamed()
        {
            Assert.AreEqual("Ana", PersonWindowModel.PersonTitle(Strings, "officeWorker", "Ana"));
            Assert.AreEqual("Oficinista", PersonWindowModel.PersonTitle(Strings, "officeWorker", null));
            Assert.AreEqual("Seguridad", PersonWindowModel.KindName(Strings, "police"));
            Assert.AreEqual("Mensajero", PersonWindowModel.KindName(Strings, "courier"));
            Assert.AreEqual("Niño", PersonWindowModel.KindName(Strings, "child"));
            Assert.AreEqual("Mensajero", PersonWindowModel.PersonTitle(Strings, "courier", null));
        }

        [Test]
        public void UsesTheTowerPaletteForStressColors()
        {
            Assert.AreEqual(0xf07aa8u, PersonWindowModel.StressColor("stressed"));
            Assert.AreEqual(0xd81e2au, PersonWindowModel.StressColor("veryStressed"));
            Assert.AreEqual(0x141218u, PersonWindowModel.StressColor("normal"));
            // The followed rows read the level from the score, as the engine's thresholds do.
            Assert.AreEqual("normal", PersonWindowModel.StressLevelOf(3.9));
            Assert.AreEqual("stressed", PersonWindowModel.StressLevelOf(4));
            Assert.AreEqual("veryStressed", PersonWindowModel.StressLevelOf(7));
        }

        [Test]
        public void NamesWhatThePersonIsDoing()
        {
            Assert.AreEqual("Caminando", PersonWindowModel.StateText(Strings, "walk", null));
            Assert.AreEqual("Con un adulto", PersonWindowModel.StateText(Strings, "walk", null, "child"));
            Assert.AreEqual("Con un adulto", PersonWindowModel.StateText(Strings, "ride", null, "child"));
            Assert.AreEqual("Fuera de la torre", PersonWindowModel.StateText(Strings, "outside", null, "child"));
            Assert.AreEqual("Esperando el ascensor", PersonWindowModel.StateText(Strings, "wait", null));
            Assert.AreEqual("En el ascensor", PersonWindowModel.StateText(Strings, "ride", null));
            Assert.AreEqual("En la escalera", PersonWindowModel.StateText(Strings, "stairs", null));
            Assert.AreEqual("Sin ruta", PersonWindowModel.StateText(Strings, "noRoute", null));
            Assert.AreEqual("Fuera de la torre", PersonWindowModel.StateText(Strings, "outside", null));
            Assert.AreEqual("En Estudio", PersonWindowModel.StateText(Strings, "inside", Named));
            Assert.AreEqual("En Oficina", PersonWindowModel.StateText(Strings, "inside", Office));
            Assert.AreEqual("Entregando un paquete", PersonWindowModel.StateText(Strings, "walk", null, "courier"));
            Assert.AreEqual("Entregando un paquete", PersonWindowModel.StateText(Strings, "inside", Office, "courier"));
            Assert.AreEqual("En el ascensor", PersonWindowModel.StateText(Strings, "ride", null, "courier"));
            Assert.AreEqual("Caminando", PersonWindowModel.StateText(Strings, "walk", null, "resident"));
        }

        [Test]
        public void WritesTheDestinationAsUnitAndLevelExitOrNone()
        {
            Assert.AreEqual("Oficina · Piso 3", PersonWindowModel.DestinationText(Strings, Heading(true, "unit", "u1", 3), UnitOf));
            Assert.AreEqual("Estudio · S2", PersonWindowModel.DestinationText(Strings, Heading(true, "unit", "u2", -2), UnitOf));
            Assert.AreEqual("Sale de la torre", PersonWindowModel.DestinationText(Strings, Heading(true, "exit"), UnitOf));
            Assert.AreEqual("Ninguno", PersonWindowModel.DestinationText(Strings, Heading(false), UnitOf));
        }

        [Test]
        public void ShowsTheHomeRowThatFitsTheKindAndHidesItForTheOthers()
        {
            var resident = PersonWindowModel.HomeRow(Strings, "resident", "u2", UnitOf);
            Assert.IsTrue(resident.HasValue);
            Assert.AreEqual("Vive en", resident!.Value.Label);
            Assert.AreEqual("Estudio · S2", resident.Value.Value);
            Assert.AreEqual("u2", resident.Value.UnitId);
            var worker = PersonWindowModel.HomeRow(Strings, "officeWorker", "u1", UnitOf);
            Assert.AreEqual("Trabaja en", worker!.Value.Label);
            Assert.AreEqual("Oficina · Piso 3", worker.Value.Value);
            Assert.AreEqual("Se aloja en", PersonWindowModel.HomeRow(Strings, "hotelGuest", "u1", UnitOf)!.Value.Label);
            Assert.IsNull(PersonWindowModel.HomeRow(Strings, "customer", "u1", UnitOf));
            Assert.IsNull(PersonWindowModel.HomeRow(Strings, "resident", null, UnitOf));
            Assert.IsNull(PersonWindowModel.HomeRow(Strings, "resident", "u9", UnitOf));
        }

        [Test]
        public void CountsTheFollowedPeopleInTheListTitle()
        {
            Assert.AreEqual("Personas seguidas (3 de 20)", PersonWindowModel.FollowedTitle(Strings, 3));
        }

        // ---- follow star ----

        [Test]
        public void FollowIsOnForANamedPersonWithRoomInTheList()
        {
            var follow = PersonWindowModel.Follow(Strings, true, false, 5, false);
            Assert.AreEqual("Seguir", follow.Label);
            Assert.IsFalse(follow.Active);
            Assert.IsFalse(follow.Disabled);
            Assert.IsNull(follow.Reason);
        }

        [Test]
        public void FollowIsDisabledWithAReasonForAnUnnamedPerson()
        {
            var follow = PersonWindowModel.Follow(Strings, false, false, 0, false);
            Assert.IsTrue(follow.Disabled);
            Assert.AreEqual("Poné un nombre para seguir a esta persona.", follow.Reason);
        }

        [Test]
        public void FollowIsDisabledWithTheLimitMessageAtTwentyFollowed()
        {
            var follow = PersonWindowModel.Follow(Strings, true, false, 20, false);
            Assert.IsTrue(follow.Disabled);
            Assert.AreEqual("Ya seguís a 20 personas.", follow.Reason);
        }

        [Test]
        public void UnfollowIsOnForAFollowedPersonEvenWithTwentyFollowed()
        {
            var follow = PersonWindowModel.Follow(Strings, true, true, 20, false);
            Assert.AreEqual("Dejar de seguir", follow.Label);
            Assert.IsTrue(follow.Active);
            Assert.IsFalse(follow.Disabled);
            Assert.IsNull(follow.Reason);
        }

        [Test]
        public void FollowIsDisabledWithoutAReasonOnceThePersonIsGone()
        {
            var follow = PersonWindowModel.Follow(Strings, true, false, 3, true);
            Assert.IsTrue(follow.Disabled);
            Assert.IsNull(follow.Reason);
            Assert.IsTrue(PersonWindowModel.Follow(Strings, true, true, 3, true).Disabled);
        }

        // ---- stress bar and reasons ----

        [Test]
        public void FillsTheBarFromZeroToTenAndWritesTheScoreWithOneDecimal()
        {
            var empty = PersonWindowModel.StressBar(Strings, 0);
            Assert.AreEqual(0, empty.Fill);
            Assert.AreEqual(0x141218u, empty.Color);
            Assert.AreEqual("0,0 / 10", empty.Text);
            var full = PersonWindowModel.StressBar(Strings, 10);
            Assert.AreEqual(1, full.Fill);
            Assert.AreEqual(0xd81e2au, full.Color);
            Assert.AreEqual("10,0 / 10", full.Text);
            var some = PersonWindowModel.StressBar(Strings, 3.44);
            Assert.AreEqual(0.344, some.Fill, 1e-12);
            Assert.AreEqual("3,4 / 10", some.Text);
        }

        [Test]
        public void MovesTheColorSmoothlyFromInkToRedWithTheScore()
        {
            Assert.AreEqual(0x761821u, PersonWindowModel.StressBar(Strings, 5).Color);
        }

        [Test]
        public void NamesNoiseAndDirtApart()
        {
            CollectionAssert.AreEqual(new[] { "Ruido", "Suciedad" }, PersonWindowModel.StressReasons(Strings, With(("noise", 10), ("dirt", 5))).Unhappy);
            CollectionAssert.AreEqual(new[] { "Ruido" }, PersonWindowModel.StressReasons(Strings, With(("noise", 10), ("dirt", 0))).Unhappy);
        }

        [Test]
        public void NamesAParkingFailureAndListsParkingAsAComfortOnlyWhileParked()
        {
            CollectionAssert.AreEqual(new[] { "No encontrar cochera" }, PersonWindowModel.StressReasons(Strings, With(("parking", 30), ("wait", 1))).Unhappy);
            var happy = PersonWindowModel.StressReasons(Strings, With(("wait", 30))).Happy;
            Assert.AreEqual(3, happy.Count);
            Assert.IsFalse(happy.Any(reason => reason.Contains("cochera")));
            Assert.AreEqual("Tener cochera", PersonWindowModel.StressReasons(Strings, With(("wait", 30)), true).Happy[0]);
            CollectionAssert.AreEqual(new[] { "Tener cochera" }, PersonWindowModel.StressReasons(Strings, None(), true).Happy);
            CollectionAssert.AreEqual(new[] { "La cochera es demasiado cara" }, PersonWindowModel.StressReasons(Strings, With(("parkingPrice", 30), ("wait", 1))).Unhappy);
        }

        [Test]
        public void ListsNothingBeforeThePersonHasFeltAnyStress()
        {
            var reasons = PersonWindowModel.StressReasons(Strings, None());
            CollectionAssert.IsEmpty(reasons.Unhappy);
            CollectionAssert.IsEmpty(reasons.Happy);
        }

        [Test]
        public void PutsTheHeaviestCausesFirstAndAtMostThree()
        {
            var causes = With(("wait", 5), ("ride", 10), ("stairs", 20), ("queue", 8), ("walk", 1));
            CollectionAssert.AreEqual(new[] { "Subir y bajar escaleras", "Viajes largos en ascensor", "Colas de ascensor llenas" },
                PersonWindowModel.StressReasons(Strings, causes).Unhappy);
        }

        [Test]
        public void IsHappyWithCalmPlacesFirstThenTheCausesThatBarelyWeigh()
        {
            var reasons = PersonWindowModel.StressReasons(Strings, With(("wait", 40), ("calm", 3)));
            CollectionAssert.AreEqual(new[] { "Esperas largas del ascensor" }, reasons.Unhappy);
            Assert.AreEqual("Lugares tranquilos", reasons.Happy[0]);
            Assert.AreEqual(3, reasons.Happy.Count);
            CollectionAssert.DoesNotContain(reasons.Happy, "Ascensores sin espera");
        }

        [Test]
        public void ReadsAMissingCauseAsNone()
        {
            var reasons = PersonWindowModel.StressReasons(Strings, new Dictionary<string, double> { ["noise"] = 10 });
            CollectionAssert.AreEqual(new[] { "Ruido" }, reasons.Unhappy);
        }

        // ---- personBio ----

        [Test]
        public void BioDrawsTheSameFactsForTheSamePersonEveryTime()
        {
            var facts = new BioFacts { Id = "p42", Kind = "resident", SinceStep = 0, TripsToday = 3, Step = Day * 10 };
            var lines = PersonWindowModel.Bio(Strings, facts);
            CollectionAssert.AreEqual(lines, PersonWindowModel.Bio(Strings, facts));
            StringAssert.IsMatch(@"^Tiene \d+ años y nació en .+\.$", lines[0]);
            StringAssert.IsMatch(@"^Le gusta .+\.$", lines[1]);
            CollectionAssert.Contains(lines, "Lleva 10 días en la torre.");
            CollectionAssert.Contains(lines, "Hoy hizo 3 viajes.");
        }

        [Test]
        public void BioNamesAJobOnlyForOfficeWorkersAndCountsYearsAfterAYear()
        {
            var worker = PersonWindowModel.Bio(Strings, new BioFacts { Id = "p7", Kind = "officeWorker", SinceStep = 0, TripsToday = 1, Step = Day * 800 });
            Assert.IsTrue(worker.Any(line => line.StartsWith("Trabaja en ")));
            CollectionAssert.Contains(worker, "Lleva 2 años en la torre.");
            CollectionAssert.Contains(worker, "Hoy hizo 1 viaje.");
            var guest = PersonWindowModel.Bio(Strings, new BioFacts { Id = "p8", Kind = "hotelGuest", SinceStep = null, TripsToday = 0, Step = 0 });
            Assert.IsFalse(guest.Any(line => line.StartsWith("Trabaja en ")));
            Assert.IsFalse(guest.Any(line => line.StartsWith("Lleva")));
        }

        [Test]
        public void BioHashesTheIdAsTheWeb()
        {
            // personBio.ts for p42: 18 + hashOf("p42", 1) % 60, towns[hashOf("p42", 2) % 12], hobbies[hashOf("p42", 3) % 12].
            var lines = PersonWindowModel.Bio(Strings, new BioFacts { Id = "p42", Kind = "resident", SinceStep = null, TripsToday = 0, Step = 0 });
            var expected = WebHash("p42", 1) % 60 + 18;
            StringAssert.StartsWith("Tiene " + expected + " años y nació en " + Strings.Get("window.person.bio.town." + WebHash("p42", 2) % 12) + ".", lines[0]);
            Assert.AreEqual("Le gusta " + Strings.Get("window.person.bio.hobby." + WebHash("p42", 3) % 12) + ".", lines[1]);
            Assert.IsTrue(Regex.IsMatch(lines[0], @"^Tiene \d+ años"));
        }

        /// <summary>hashOf in personBio.ts, written out with longs so it does not share the model's code.</summary>
        static long WebHash(string text, int salt)
        {
            long hash = (0x811c9dc5L ^ salt) & 0xffffffffL;
            foreach (var c in text)
            {
                hash = ((hash ^ c) * 0x01000193L) & 0xffffffffL;
            }
            return hash;
        }
    }
}

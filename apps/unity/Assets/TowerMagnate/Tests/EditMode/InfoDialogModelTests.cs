using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// InfoDialogModel: the cases of the web's infoDialogModel.test.ts, then the queue the web's
    /// InfoDialogs.tsx keeps: one message at a time in arrival order, the welcome once per tower
    /// and the stars message of a tower loaded with a pending rating.
    /// </summary>
    public sealed class InfoDialogModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        // ---- unitsUnlockedAt ----

        [Test]
        public void ListsTheUnitsEachRatingUnlocksWithoutElevators()
        {
            CollectionAssert.AreEqual(new[]
            {
                "Habitación simple", "Habitación doble", "Suite", "Limpieza", "Seguridad", "Cuarto de limpieza",
                "Sala de estar", "Gimnasio", "Coworking", "Terraza",
            }, InfoDialogModel.UnitsUnlockedAt(2, Strings));
            CollectionAssert.AreEqual(new[]
            {
                "Restaurante", "Local comercial", "Cine", "Salón de fiestas", "Centro médico", "Rampa de estacionamiento",
                "Cochera", "Centro de reciclaje", "Biblioteca", "Guardería", "Spa", "Mirador", "Pileta",
            }, InfoDialogModel.UnitsUnlockedAt(3, Strings));
            CollectionAssert.AreEqual(new[] { "Estación de subte", "Centro de datos", "Helipuerto" }, InfoDialogModel.UnitsUnlockedAt(4, Strings));
            CollectionAssert.AreEqual(new[] { "Catedral" }, InfoDialogModel.UnitsUnlockedAt(5, Strings));
        }

        // ---- messagesForEvents ----

        [Test]
        public void WordsTheNewStarsDialogWithTheUnitsTheRatingUnlocks()
        {
            var message = InfoDialogModel.MessagesForEvents(new EngineEvent[] { new StarsChangedEvent { Step = 5, Stars = 4 } }, Strings).Single();

            Assert.AreEqual("¡4 estrellas!", message.Title);
            Assert.AreEqual("La torre llegó a 4 estrellas. Ahora podés construir: Estación de subte, Centro de datos, Helipuerto.", message.Body);
            Assert.AreEqual(4, message.Stars);
        }

        [Test]
        public void OpensOnlyTheTowerRankDialogWhenTheWeddingBringsRatingSix()
        {
            var messages = InfoDialogModel.MessagesForEvents(new EngineEvent[]
            {
                new StarsChangedEvent { Step = 5, Stars = 6 },
                new WeddingCompletedEvent { Step = 5 },
            }, Strings);

            CollectionAssert.AreEqual(new[] { "¡Rango Torre!" }, messages.Select(message => message.Title));
            Assert.IsNull(messages[0].Stars);
        }

        [Test]
        public void KeepsTheOrderOfTheEventsAndIgnoresTheRest()
        {
            var messages = InfoDialogModel.MessagesForEvents(new EngineEvent[]
            {
                new StarsChangedEvent { Step = 5, Stars = 2 },
                new NewsEvent { Step = 5, Key = "news.starBlocked" },
                new StarsChangedEvent { Step = 5, Stars = 3 },
            }, Strings);

            CollectionAssert.AreEqual(new[] { "¡2 estrellas!", "¡3 estrellas!" }, messages.Select(message => message.Title));
        }

        // ---- isNewTower ----

        [Test]
        public void IsNewOnlyAtStepZeroWithNothingBuilt()
        {
            Assert.IsTrue(InfoDialogModel.IsNewTower(0, 0));
            Assert.IsFalse(InfoDialogModel.IsNewTower(0, 1));
            Assert.IsFalse(InfoDialogModel.IsNewTower(12, 0));
        }

        // ---- the queue ----

        [Test]
        public void ShowsOneMessageAtATimeInArrivalOrder()
        {
            var model = new InfoDialogModel(Strings);
            model.OnEvent(new StarsChangedEvent { Stars = 2 });
            model.OnEvent(new WeddingCompletedEvent());

            Assert.AreEqual("¡2 estrellas!", model.Current!.Title);
            model.CloseCurrent();
            Assert.AreEqual("¡Rango Torre!", model.Current!.Title);
            model.CloseCurrent();
            Assert.IsNull(model.Current);
        }

        [Test]
        public void WelcomesANewTowerOnce()
        {
            var model = new InfoDialogModel(Strings);
            model.OnTowerShown(0, 0, false, 1);
            model.OnTowerShown(0, 0, false, 1);

            Assert.AreEqual(1, model.Count);
            Assert.AreEqual("Bienvenida", model.Current!.Title);
            Assert.AreEqual("Tenés $2.000.000 para empezar. Construí el lobby en el piso 1 y después los pisos, las oficinas y los ascensores.", model.Current.Body);
            Assert.IsNull(model.Current.Stars);
        }

        [Test]
        public void ATowerWithUnitsOrStepsGetsNoWelcome()
        {
            var model = new InfoDialogModel(Strings);
            model.OnTowerShown(0, 3, false, 1);
            model.OnTowerShown(120, 0, false, 1);

            Assert.IsNull(model.Current);
        }

        [Test]
        public void AClearedModelWelcomesTheNextTower()
        {
            var model = new InfoDialogModel(Strings);
            model.OnTowerShown(0, 0, false, 1);
            model.Clear();
            model.OnTowerShown(0, 0, false, 1);

            Assert.AreEqual("Bienvenida", model.Current!.Title);
        }

        [Test]
        public void AClearForAShotCountsTheWelcomeAsShown()
        {
            var model = new InfoDialogModel(Strings);
            model.Clear(welcomed: true);
            model.OnTowerShown(0, 0, false, 1);

            Assert.IsNull(model.Current);
        }

        [Test]
        public void ATowerLoadedWithPendingStarsShowsItsRating()
        {
            var model = new InfoDialogModel(Strings);
            model.OnTowerShown(5000, 40, true, 3);

            Assert.AreEqual("¡3 estrellas!", model.Current!.Title);
            Assert.AreEqual(3, model.Current.Stars);
        }

        [Test]
        public void APendingRatingWithoutADialogShowsNothing()
        {
            var model = new InfoDialogModel(Strings);
            model.OnTowerShown(5000, 40, true, 6);

            Assert.IsNull(model.Current);
        }

        [Test]
        public void TheStarsMessageQueuesOnceWhetherTheEventOrTheTowerCameFirst()
        {
            var eventFirst = new InfoDialogModel(Strings);
            eventFirst.OnEvent(new StarsChangedEvent { Stars = 3 });
            eventFirst.OnTowerShown(5000, 40, true, 3);
            Assert.AreEqual(1, eventFirst.Count);

            var towerFirst = new InfoDialogModel(Strings);
            towerFirst.OnTowerShown(5000, 40, true, 3);
            towerFirst.OnEvent(new StarsChangedEvent { Stars = 3 });
            Assert.AreEqual(1, towerFirst.Count);
        }
    }
}

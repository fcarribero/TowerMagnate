using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// GoalsModel against the web's goalsModel.ts and GoalsWindow.tsx rules: the contract goal
    /// texts, progress capped at the target, the reward, days left from the start of the game day
    /// (at least 1), requests, the visit, the awards and the last ceremony. The every-unit cases
    /// read the goals block built through UiStateRefresher (progress-every-unit.json).
    /// </summary>
    public sealed class GoalsModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        static UiState Fill(string name)
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            var ui = new UiState();
            new UiStateRefresher().Refresh(state, 0, true, false, ui);
            return ui;
        }

        const double Day = 8640;

        [Test]
        public void EveryUnitListsItsThreeContracts()
        {
            var ui = Fill("every-unit");
            // Step 38881 is on day 4: the days left count from step 34560.
            var view = GoalsModel.Build(ui.Goals, 38881, Strings);

            Assert.AreEqual(3, view.Contracts.Count);
            CollectionAssert.AreEqual(new[] { 1, 4, 5 }, view.Contracts.Select(line => line.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "Restaurante: llegar a 7", "Llegar a 250 de población", "Tener 6 unidades con nota buena" },
                view.Contracts.Select(line => line.Goal).ToArray());
            CollectionAssert.AreEqual(new[] { 2, 71, 0 }, view.Contracts.Select(line => line.Current).ToArray());
            CollectionAssert.AreEqual(new[] { 7, 250, 6 }, view.Contracts.Select(line => line.Target).ToArray());
            CollectionAssert.AreEqual(new[] { 4, 6, 7 }, view.Contracts.Select(line => line.DaysLeft).ToArray());
            CollectionAssert.AreEqual(new[]
            {
                "2 de 7 · Paga $1.500.000 · Quedan 4 días",
                "71 de 250 · Paga $1.500.000 · Quedan 6 días",
                "0 de 6 · Paga $1.500.000 · Quedan 7 días",
            }, view.Contracts.Select(line => line.Meta).ToArray());
            Assert.AreEqual(2.0 / 7, view.Contracts[0].Progress, 1e-9);
            Assert.AreEqual("Contratos cumplidos: 2", view.ContractsDone);
        }

        [Test]
        public void EveryUnitHasNoRequestsNoVisitAndNoCeremonyYet()
        {
            var view = GoalsModel.Build(Fill("every-unit").Goals, 38881, Strings);
            CollectionAssert.IsEmpty(view.Requests);
            Assert.AreEqual("Pedidos cumplidos: 0", view.RequestsDone);
            Assert.AreEqual(Strings.Get("window.goals.noVisit"), view.Visit);
            Assert.AreEqual("Visitas terminadas: 0", view.VisitsDone);
            Assert.IsNull(view.LastAwards);
            Assert.AreEqual("Premios ganados: 0", view.AwardsWon);
        }

        [Test]
        public void ListsTheFiveAwardsInOrder()
        {
            var view = GoalsModel.Build(new GoalsBlock(), 0, Strings);
            CollectionAssert.AreEqual(new[] { "hotel", "business", "housing", "growth", "profit" }, view.Awards.Select(line => line.Id).ToArray());
            Assert.AreEqual("Mejor hotel (reputación de hotel 70 o más)", view.Awards[0].Text);
        }

        [Test]
        public void TheDaysLeftAreAtLeastOneAndChangeOnlyAtMidnight()
        {
            Assert.AreEqual(1, GoalsModel.DaysLeft(5 * Day, GoalsModel.DayStart(5 * Day - 1)));
            Assert.AreEqual(1, GoalsModel.DaysLeft(4 * Day, GoalsModel.DayStart(5 * Day)));
            Assert.AreEqual(2, GoalsModel.DaysLeft(6 * Day, GoalsModel.DayStart(4 * Day + 100)));
            Assert.AreEqual(2, GoalsModel.DaysLeft(6 * Day, GoalsModel.DayStart(4 * Day + 8000)));
            Assert.AreEqual("Queda 1 día", GoalsModel.DaysLeftText(Strings, 1));
            Assert.AreEqual("Quedan 3 días", GoalsModel.DaysLeftText(Strings, 3));
        }

        [Test]
        public void ProgressIsCappedAtTheTarget()
        {
            var line = GoalsModel.ContractLine(Strings,
                new ContractEntry { Id = 9, Kind = "guests", Target = 4, Current = 6, Reward = 250000, DeadlineStep = 2 * Day }, Day);
            Assert.AreEqual("Tener 4 habitaciones de hotel con huéspedes a la vez", line.Goal);
            Assert.AreEqual(4, line.Current);
            Assert.AreEqual(1, line.Progress);
            Assert.AreEqual("4 de 4 · Paga $250.000 · Queda 1 día", line.Meta);
        }

        [Test]
        public void AUnitsContractWithoutATypeNamesOffices()
        {
            Assert.AreEqual("Oficina: llegar a 5", GoalsModel.GoalText(Strings, new ContractEntry { Kind = "units", Target = 5 }));
        }

        [Test]
        public void ARequestNamesWhatTheyWantAndTheDaysLeft()
        {
            var goals = new GoalsBlock { RequestsDone = 3 };
            goals.Requests.Add(new RequestEntry { Id = 12, Wants = "medical-center", DeadlineStep = 3 * Day });
            var view = GoalsModel.Build(goals, Day + 10, Strings);
            Assert.AreEqual("12", view.Requests[0].Id);
            Assert.AreEqual("Quieren: Centro médico · Quedan 2 días", view.Requests[0].Text);
            Assert.AreEqual("Pedidos cumplidos: 3", view.RequestsDone);
        }

        [Test]
        public void TheVisitLineSaysWhoIsInHowItGoesAndTheDaysLeft()
        {
            var goals = new GoalsBlock { HasStory = true, StoryKind = "critic", StoryPleased = true, StoryEndStep = 2 * Day, StoriesDone = 1 };
            var view = GoalsModel.Build(goals, Day, Strings);
            Assert.AreEqual("Una crítica de hoteles mira las habitaciones. Por ahora se va conforme. Queda 1 día", view.Visit);
            Assert.AreEqual("Visitas terminadas: 1", view.VisitsDone);
            goals.StoryPleased = false;
            StringAssert.Contains("Por ahora se va disconforme.", GoalsModel.Build(goals, Day, Strings).Visit);
        }

        [Test]
        public void TheLastCeremonyListsTheShortNamesOrNone()
        {
            var goals = new GoalsBlock { HasLastAwards = true, LastAwardsYear = 1, LastAwardsMonth = 3, AwardsWon = 2 };
            goals.LastAwardsWon.Add("hotel");
            goals.LastAwardsWon.Add("profit");
            var view = GoalsModel.Build(goals, 0, Strings);
            Assert.AreEqual("Último mes (marzo): hotel, finanzas", view.LastAwards);
            Assert.AreEqual("Premios ganados: 2", view.AwardsWon);
            goals.LastAwardsWon.Clear();
            Assert.AreEqual("Último mes (marzo): ningún premio", GoalsModel.Build(goals, 0, Strings).LastAwards);
        }

        [Test]
        public void EveryVisitAwardAndContractKindHasAText()
        {
            foreach (var kind in TowerMagnate.Engine.Shared.Progress.StoryKinds) Assert.IsTrue(Strings.Has(GoalsModel.VisitPrefix + kind), kind);
            foreach (var award in TowerMagnate.Engine.Shared.Progress.AwardIds)
            {
                Assert.IsTrue(Strings.Has(GoalsModel.AwardPrefix + award), award);
                Assert.IsTrue(Strings.Has(GoalsModel.AwardShortPrefix + award), award);
            }
            foreach (var kind in TowerMagnate.Engine.Shared.Progress.ContractKinds)
                Assert.IsNotEmpty(GoalsModel.GoalText(Strings, new ContractEntry { Kind = kind, UnitType = "office", Target = 1 }), kind);
        }
    }
}

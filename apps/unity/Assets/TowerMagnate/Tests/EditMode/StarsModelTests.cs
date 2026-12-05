using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// StarsModel: the cases of the web's starsModel.test.ts and StarsWindow.test.tsx, then the
    /// window built from fixture towers through UiStateRefresher.
    /// </summary>
    public sealed class StarsModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        static UiState Fill(string name)
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            var ui = new UiState();
            new UiStateRefresher().Refresh(state, 0, true, false, ui);
            return ui;
        }

        static StatusBlock Status(int stars, params (string Requirement, bool Met)[] requirements)
        {
            var status = new StatusBlock { Stars = stars, TowerRank = stars == 6 };
            foreach (var (requirement, met) in requirements)
            {
                status.NextStarRequirements.Add(requirement);
                if (!met) status.MissingRequirements.Add(requirement);
            }
            return status;
        }

        // ---- starsView ----

        [Test]
        public void PointsOneStarAtTheTwoStarRequirementAnd300Population()
        {
            var next = StarsModel.NextStep(1)!.Value;
            Assert.AreEqual(2, next.Rank);
            Assert.AreEqual("stars.req.2", next.RequirementKey);
            Assert.AreEqual(300, next.TargetPopulation);
        }

        [Test]
        public void PointsThreeStarsAtTheFourStarRequirementAnd5000Population()
        {
            var next = StarsModel.NextStep(3)!.Value;
            Assert.AreEqual(4, next.Rank);
            Assert.AreEqual("stars.req.4", next.RequirementKey);
            Assert.AreEqual(5000, next.TargetPopulation);
        }

        [Test]
        public void PointsFiveStarsAtTheTorreRequirement()
        {
            var next = StarsModel.NextStep(5)!.Value;
            Assert.AreEqual("window.stars.nextTower", next.TitleKey);
            Assert.IsNull(next.Rank);
            Assert.AreEqual("stars.req.tower", next.RequirementKey);
            Assert.AreEqual(15000, next.TargetPopulation);
        }

        [Test]
        public void HasNoNextStepAtTorre()
        {
            Assert.AreEqual("window.stars.currentTower", StarsModel.CurrentRankKey(6));
            Assert.IsNull(StarsModel.NextStep(6));
        }

        // ---- populationProgress ----

        [Test]
        public void ProgressIsTheShareOfTheTargetKeptBetween0And1()
        {
            Assert.AreEqual(0.4, StarsModel.PopulationProgress(120, 300), 1e-9);
            Assert.AreEqual(1, StarsModel.PopulationProgress(900, 300));
            Assert.AreEqual(0, StarsModel.PopulationProgress(-5, 300));
        }

        // ---- nextStarChecklist ----

        [Test]
        public void ChecklistPutsThePopulationFirstCappedAtTheTargetThenEachRequirement()
        {
            var items = StarsModel.Checklist(2, 1500, new[] { ("security", false) }, value => value.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual(2, items.Count);
            Assert.AreEqual("stars.check.population", items[0].Key);
            CollectionAssert.AreEqual(new[] { ("n", "1000"), ("target", "1000") }, items[0].Params);
            Assert.IsTrue(items[0].Met);
            Assert.AreEqual("stars.check.security", items[1].Key);
            CollectionAssert.IsEmpty(items[1].Params);
            Assert.IsFalse(items[1].Met);
        }

        [Test]
        public void ChecklistIsEmptyAtTorre()
        {
            CollectionAssert.IsEmpty(StarsModel.Checklist(6, 20000, new (string, bool)[0], value => value.ToString(CultureInfo.InvariantCulture)));
        }

        // ---- the window (StarsWindow.test.tsx) ----

        [Test]
        public void ShowsTheTwoStarStepAtOneStarWithPopulation120()
        {
            var view = StarsModel.Build(Status(1), 120, Strings);
            Assert.AreEqual("Rango actual: 1 estrella", view.Current);
            Assert.AreEqual("Para 2 estrellas:", view.NextTitle);
            Assert.AreEqual("Población de 300.", view.Requirement);
            Assert.AreEqual("Población 120 de 300", view.PopulationText);
            Assert.AreEqual(0.4, view.Progress, 1e-9);
            Assert.IsFalse(view.IsTop);
            CollectionAssert.IsEmpty(view.Checklist);
        }

        [Test]
        public void KeepsThePluralFromTwoStarsOn()
        {
            Assert.AreEqual("Rango actual: 2 estrellas", StarsModel.Build(Status(2), 500, Strings).Current);
        }

        [Test]
        public void ShowsTheFourStarStepAndTargetAtThreeStars()
        {
            var view = StarsModel.Build(Status(3), 2000, Strings);
            Assert.AreEqual("Para 4 estrellas:", view.NextTitle);
            Assert.AreEqual("Población 2.000 de 5.000", view.PopulationText);
            Assert.AreEqual(Strings.Get("stars.req.4"), view.Requirement);
        }

        [Test]
        public void ListsEachRequirementOfTheNextStepWithWhetherItIsMet()
        {
            var view = StarsModel.Build(Status(3, ("vip", true), ("suites", false)), 6000, Strings);
            // The bar shows the population: no "Población: 5.000 de 5.000" line.
            Assert.AreEqual(2, view.Checklist.Count);
            Assert.AreEqual("vip", view.Checklist[0].Id);
            Assert.AreEqual("Visita del VIP aprobada", view.Checklist[0].Text);
            Assert.IsTrue(view.Checklist[0].Met);
            Assert.AreEqual("Al menos 2 suites", view.Checklist[1].Text);
            Assert.IsFalse(view.Checklist[1].Met);
            Assert.AreEqual(1, view.Progress);
        }

        [Test]
        public void ShowsTheTorreStepAtFiveStars()
        {
            var view = StarsModel.Build(Status(5), 12000, Strings);
            Assert.AreEqual("Para el rango Torre:", view.NextTitle);
            Assert.AreEqual("Población 12.000 de 15.000", view.PopulationText);
            Assert.AreEqual(Strings.Get("stars.req.tower"), view.Requirement);
        }

        [Test]
        public void ShowsTheMaxRankLineAtTorre()
        {
            var view = StarsModel.Build(Status(6), 20000, Strings);
            Assert.AreEqual("Rango actual: Torre", view.Current);
            Assert.IsTrue(view.IsTop);
            Assert.AreEqual("La torre llegó al rango máximo.", view.MaxText);
            Assert.AreEqual("", view.NextTitle);
            Assert.AreEqual("", view.PopulationText);
            CollectionAssert.IsEmpty(view.Checklist);
        }

        [Test]
        public void EveryRequirementAndStepHasAText()
        {
            foreach (var requirement in new[] { "security", "vip", "suites", "recycling", "medical", "parking", "subway", "cathedral", "wedding" })
                Assert.IsTrue(Strings.Has(StarsModel.CheckPrefix + requirement), requirement);
            for (var stars = 1; stars < StarsModel.TowerRank; stars++)
                Assert.IsTrue(Strings.Has(StarsModel.NextStep(stars)!.Value.RequirementKey), "stars " + stars);
            foreach (var group in Progress.MilestoneGroups) Assert.IsTrue(Strings.Has(StarsModel.GroupPrefix + group), group);
            foreach (var segment in Progress.ReputationSegments) Assert.IsTrue(Strings.Has(StarsModel.SegmentPrefix + segment), segment);
            for (var level = 0; level <= Progress.ReputationLevels.Length; level++)
                Assert.IsTrue(Strings.Has(StarsModel.LevelPrefix + level), "level " + level);
        }

        // ---- milestoneLines ----

        [Test]
        public void MilestoneLineNamesTheNextThresholdAndTheBonusEarned()
        {
            var line = StarsModel.MilestoneText(Strings, new MilestoneEntry { Group = "office", Count = 12, Tier = 1 });
            Assert.AreEqual("Oficinas: 12 de 25. Bonus actual: 5%", line);
        }

        [Test]
        public void MilestoneLineAtTheLastTierShowsTheTopBonus()
        {
            var line = StarsModel.MilestoneText(Strings, new MilestoneEntry { Group = "hotel", Count = 130, Tier = 4 });
            Assert.AreEqual("Habitaciones de hotel: 130. Bonus máximo: 25%", line);
        }

        // ---- fixture towers ----

        [Test]
        public void EveryUnitIsATorreWithItsReputationAndMilestones()
        {
            var ui = Fill("every-unit");
            var view = StarsModel.Build(ui.Status, ui.Goals, 0, Strings);
            Assert.AreEqual("Rango actual: Torre", view.Current);
            Assert.IsTrue(view.IsTop);
            CollectionAssert.IsEmpty(ui.Status.NextStarRequirements);

            // progress-every-unit.json: hotel 72, business 67, residential 69.
            CollectionAssert.AreEqual(new[] { "Hotel", "Negocios", "Vivienda" }, view.Reputation.Select(line => line.Name).ToArray());
            CollectionAssert.AreEqual(new[] { 72, 67, 69 }, view.Reputation.Select(line => line.Value).ToArray());
            CollectionAssert.AreEqual(new[] { "Buena", "Buena", "Buena" }, view.Reputation.Select(line => line.Level).ToArray());

            // office 2, condo 2, hotel 6, food 4, shop 2, all at tier 0.
            CollectionAssert.AreEqual(new[]
            {
                "Oficinas: 2 de 10. Bonus actual: 0%",
                "Departamentos: 2 de 10. Bonus actual: 0%",
                "Habitaciones de hotel: 6 de 10. Bonus actual: 0%",
                "Locales de comida: 4 de 10. Bonus actual: 0%",
                "Locales comerciales: 2 de 10. Bonus actual: 0%",
            }, view.Milestones.Select(line => line.Text).ToArray());
        }

        [Test]
        public void EventShowcaseListsTheTorreRequirementsAsTheEngineSeesThem()
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-event-showcase.json")));
            var ui = new UiState();
            new UiStateRefresher().Refresh(state, 0, true, false, ui);
            var expected = TowerMagnate.Engine.Stars.NextStarRequirements(state);
            var population = (int)TowerMagnate.Engine.Population.PopulationOf(state).Total;

            var view = StarsModel.Build(ui.Status, ui.Goals, population, Strings);
            Assert.AreEqual("Rango actual: 5 estrellas", view.Current);
            Assert.AreEqual("Para el rango Torre:", view.NextTitle);
            Assert.AreEqual(Strings.Format("window.stars.population", ("n", UiFormat.Count(population)), ("target", "15.000")), view.PopulationText);
            CollectionAssert.AreEqual(new[] { "cathedral", "wedding" }, view.Checklist.Select(line => line.Id).ToArray());
            CollectionAssert.AreEqual(expected.Select(status => status.Met).ToArray(), view.Checklist.Select(line => line.Met).ToArray());
            CollectionAssert.AreEqual(new[] { "Catedral construida", "Una boda completa" }, view.Checklist.Select(line => line.Text).ToArray());
        }

        [Test]
        public void TheStatusBlockCopiesTheRequirementList()
        {
            var source = Status(3, ("vip", true), ("suites", false));
            var copy = new StatusBlock();
            copy.CopyFrom(source);
            CollectionAssert.AreEqual(new List<string> { "vip", "suites" }, copy.NextStarRequirements);
            CollectionAssert.AreEqual(new List<string> { "suites" }, copy.MissingRequirements);
        }

        // ---- StatusPanel.tsx StarsButton title ----

        [Test]
        public void BlockTitleListsTheRankTheCountMetAndWhatIsMissing()
        {
            Assert.AreEqual("Rango actual: 1 estrella\nPróxima estrella: 0 de 1 requisitos\nFalta: Población: 100 de 300",
                StarsModel.BlockTitle(Strings, Status(1), 100));
            Assert.AreEqual("Rango actual: 3 estrellas\nPróxima estrella: 2 de 3 requisitos\nFalta: Visita del VIP aprobada",
                StarsModel.BlockTitle(Strings, Status(3, ("vip", false), ("suites", true)), 6000));
        }

        [Test]
        public void BlockTitleSaysAllIsReadyAndIsTheRankAloneAtTorre()
        {
            Assert.AreEqual("Rango actual: 2 estrellas\nPróxima estrella: 2 de 2 requisitos\nTodo listo para la próxima estrella",
                StarsModel.BlockTitle(Strings, Status(2, ("security", true)), 1000));
            Assert.AreEqual("Rango actual: Torre", StarsModel.BlockTitle(Strings, Status(6), 20000));
        }
    }
}

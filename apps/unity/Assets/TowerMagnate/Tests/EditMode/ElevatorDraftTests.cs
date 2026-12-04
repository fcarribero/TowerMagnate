using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// ElevatorDraft: a port of the web's elevatorDraft.test.ts, then the draft the window holds:
    /// what a refresh of the shaft's slot does to it, Discard, and the command Aplicar sends.
    /// </summary>
    public sealed class ElevatorDraftTests
    {
        [Test]
        public void SkipsLevel0BetweenBasementsAndGround()
        {
            CollectionAssert.AreEqual(new[] { -2, -1, 1, 2 }, ElevatorDraft.LevelsBetween(-2, 2));
        }

        [Test]
        public void OffersEveryLevelOnAStandardShaftTopFirst()
        {
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1 }, ElevatorDraft.OfferedLevels("standard", 1, 4));
        }

        [Test]
        public void OffersOnlyBasementsLevel1AndSkyLobbiesOnAnExpressShaft()
        {
            CollectionAssert.AreEqual(new[] { 30, 15, 1, -1, -2 }, ElevatorDraft.OfferedLevels("express", -2, 31));
        }

        [Test]
        public void TogglesAStopAndKeepsStopsSorted()
        {
            CollectionAssert.AreEqual(new[] { 1, 5, 15 }, ElevatorDraft.ToggleStop(new[] { 1, 15 }, 5));
            CollectionAssert.AreEqual(new[] { 1, 15 }, ElevatorDraft.ToggleStop(new[] { 1, 5, 15 }, 5));
        }

        [Test]
        public void MovesACarHomeToTheLowestStopWhenItsStopIsRemoved()
        {
            CollectionAssert.AreEqual(new[] { 1, 1, 30 }, ElevatorDraft.HomesOnStops(new[] { 1, 15, 30 }, new[] { 1, 30 }));
        }

        [Test]
        public void DetectsChangesInStopsOrHomes()
        {
            Assert.IsFalse(ElevatorDraft.HasChanges(new[] { 1, 15 }, new[] { 1 }, new[] { 1, 15 }, new[] { 1 }));
            Assert.IsTrue(ElevatorDraft.HasChanges(new[] { 1, 15 }, new[] { 1 }, new[] { 1 }, new[] { 1 }));
            Assert.IsTrue(ElevatorDraft.HasChanges(new[] { 1, 15 }, new[] { 1 }, new[] { 1, 15 }, new[] { 15 }));
        }

        [Test]
        public void LimitsCarsBetween1And8()
        {
            Assert.IsTrue(ElevatorDraft.CanAddCar(7));
            Assert.IsFalse(ElevatorDraft.CanAddCar(8));
            Assert.IsTrue(ElevatorDraft.CanRemoveCar(2));
            Assert.IsFalse(ElevatorDraft.CanRemoveCar(1));
        }

        // ---- The window's draft ----

        static ShaftInspection Shaft(int bottom = 1, int top = 3, int[]? stops = null, int[]? homes = null)
        {
            var view = new ShaftInspection { Id = "s4", Type = "standard", Bottom = bottom, Top = top, Enabled = true };
            view.Stops.AddRange(stops ?? new[] { 1, 2, 3 });
            var index = 0;
            foreach (var home in homes ?? new[] { 1 }) view.Cars.Add(new CarInspection { Index = index++, HomeLevel = home, Load = 0 });
            for (var band = 0; band < 6; band++)
            {
                view.Weekday.Add(new ScheduleBand { Mode = "normal", DwellSeconds = 30, ResponseDistance = 5 });
                view.Weekend.Add(new ScheduleBand { Mode = "normal", DwellSeconds = 30, ResponseDistance = 5 });
            }
            return view;
        }

        static ElevatorDraft Synced(ShaftInspection view)
        {
            var draft = new ElevatorDraft();
            Assert.IsTrue(draft.Sync(view), "the first sync fills the draft");
            return draft;
        }

        [Test]
        public void StartsCleanOnTheSavedSettings()
        {
            var draft = Synced(Shaft());
            Assert.IsFalse(draft.Dirty);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, draft.Stops);
            CollectionAssert.AreEqual(new[] { 1 }, draft.Homes);
            Assert.AreEqual(1, draft.From);
            Assert.AreEqual(3, draft.To);
            CollectionAssert.IsEmpty(draft.ToCommands("s4"));
        }

        [Test]
        public void AppliesToggledStopsWithConfigureShaft()
        {
            var draft = Synced(Shaft());
            draft.ToggleStop(2);
            Assert.IsTrue(draft.Dirty);
            var commands = draft.ToCommands("s4");
            Assert.AreEqual(1, commands.Length, "Aplicar sends one configureShaft, as the web does");
            var configure = commands[0] as ConfigureShaftCommand;
            Assert.IsNotNull(configure);
            Assert.AreEqual("s4", configure!.ShaftId);
            CollectionAssert.AreEqual(new double[] { 1, 3 }, configure.Stops);
            CollectionAssert.AreEqual(new double[] { 1 }, configure.CarHomes);
            Assert.AreEqual(6, configure.Schedule.Weekday.Count);
            Assert.AreEqual(6, configure.Schedule.Weekend.Count);
        }

        [Test]
        public void RemovingTheHomeStopMovesTheCarToTheLowestStop()
        {
            var draft = Synced(Shaft(homes: new[] { 2 }));
            draft.ToggleStop(2);
            CollectionAssert.AreEqual(new[] { 1 }, draft.Homes);
            draft.NoStops();
            CollectionAssert.IsEmpty(draft.Stops);
            CollectionAssert.AreEqual(new[] { 1 }, draft.Homes, "with no stop left a home stays");
            draft.AllStops();
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, draft.Stops);
        }

        [Test]
        public void ChangesACarHome()
        {
            var draft = Synced(Shaft(homes: new[] { 1, 1 }));
            draft.SetHome(1, 3);
            CollectionAssert.AreEqual(new[] { 1, 3 }, draft.Homes);
            Assert.IsTrue(draft.Dirty);
        }

        [Test]
        public void ARefreshWithTheSameSettingsKeepsTheEdits()
        {
            var draft = Synced(Shaft());
            draft.ToggleStop(3);
            draft.Schedule.SetDwell(DayType.Weekday, 2, "50");
            var refreshed = Shaft();
            refreshed.Cars[0] = new CarInspection { Index = 0, HomeLevel = 1, Load = 4 };
            Assert.IsFalse(draft.Sync(refreshed), "a refresh where only the load moved leaves the draft alone");
            CollectionAssert.AreEqual(new[] { 1, 2 }, draft.Stops);
            Assert.AreEqual("50", draft.Schedule.Weekday[2].Dwell);
            Assert.IsTrue(draft.Dirty);
        }

        [Test]
        public void ASavedChangeResyncsTheDraftAsTheWebDoes()
        {
            var draft = Synced(Shaft());
            draft.ToggleStop(3);
            draft.SetFrom(-1);
            // Another command added a car: the saved settings changed, so the draft takes them.
            Assert.IsTrue(draft.Sync(Shaft(homes: new[] { 1, 1 })));
            Assert.IsFalse(draft.Dirty);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, draft.Stops);
            CollectionAssert.AreEqual(new[] { 1, 1 }, draft.Homes);
            Assert.AreEqual(1, draft.From);
            // The shaft resized: the range and the stops follow.
            Assert.IsTrue(draft.Sync(Shaft(bottom: 1, top: 4, stops: new[] { 1, 2, 3, 4 }, homes: new[] { 1, 1 })));
            Assert.AreEqual(4, draft.To);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, draft.Stops);
        }

        [Test]
        public void DiscardRestoresStopsHomesAndScheduleButNotTheRange()
        {
            var draft = Synced(Shaft());
            draft.ToggleStop(1);
            draft.Schedule.SetMode(DayType.Weekend, 0, "expressDown");
            draft.SetTo(5);
            draft.Discard();
            Assert.IsFalse(draft.Dirty);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, draft.Stops);
            Assert.AreEqual("normal", draft.Schedule.Weekend[0].Mode);
            Assert.AreEqual(5, draft.To, "the web's Descartar leaves the Desde and Hasta choices");
        }

        [Test]
        public void TheRangeIsNotPartOfTheDraftChanges()
        {
            var draft = Synced(Shaft());
            draft.SetFrom(-2);
            draft.SetTo(10);
            Assert.IsFalse(draft.Dirty, "Cambiar recorrido sends at once; the range never lights the asterisk");
            var resize = draft.Resize("s4");
            Assert.AreEqual("s4", resize.ShaftId);
            Assert.AreEqual(-2, resize.Bottom);
            Assert.AreEqual(10, resize.Top);
        }

        [Test]
        public void SendsNothingWhileAFieldIsOutOfRange()
        {
            var draft = Synced(Shaft());
            draft.Schedule.SetDwell(DayType.Weekday, 0, "25");
            Assert.IsTrue(draft.Dirty);
            Assert.IsFalse(draft.CanApply);
            CollectionAssert.IsEmpty(draft.ToCommands("s4"));
        }

        [Test]
        public void ADifferentShaftStartsAFreshDraft()
        {
            var draft = Synced(Shaft());
            draft.ToggleStop(2);
            var other = Shaft();
            other.Id = "s9";
            Assert.IsTrue(draft.Sync(other));
            Assert.IsFalse(draft.Dirty);
        }
    }
}

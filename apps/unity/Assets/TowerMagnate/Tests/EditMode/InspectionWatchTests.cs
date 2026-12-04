using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The watch list: SimHost.Watch and Unwatch, the slots in the frames and their refresh.</summary>
    public sealed class InspectionWatchTests
    {
        static string StatePath(string name) => Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json");

        static TowerState LoadState(string name) => EngineApi.DeserializeState(File.ReadAllText(StatePath(name)));

        static SimHost NewHost(FakeTicks ticks, TestLog log) =>
            new SimHost(new SimHostOptions { Ticks = ticks, Log = log, InitialSpeed = 0 });

        static readonly InspectTarget FastFood = InspectTarget.Unit("u5");

        static HostReader.Snapshot StartEveryUnit(SimHost host, HostReader reader)
        {
            host.Start(TowerSource.FromJson(File.ReadAllText(StatePath("every-unit"))));
            return reader.WaitFor(frame => frame.Phase == HostPhase.Running);
        }

        static HostReader.Snapshot WaitForLive(HostReader reader, InspectTarget target) =>
            reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.SlotOf(target)?.Status == SlotStatus.Live);

        static CommandResult Run(SimHost host, Command command)
        {
            var results = new ConcurrentQueue<CommandResult>();
            host.Submit(command, results.Enqueue);
            HostReader.Until(() => results.Count == 1, "the result of " + command.Type);
            results.TryPeek(out var result);
            return result!;
        }

        [Test]
        public void WatchedUnitRefreshesOncePerSecond()
        {
            var ticks = new FakeTicks();
            var log = new TestLog();
            using var host = NewHost(ticks, log);
            using var reader = new HostReader(host);
            var loaded = StartEveryUnit(host, reader);
            host.Watch(FastFood);
            var first = WaitForLive(reader, FastFood).SlotOf(FastFood)!.Value;

            // Half a second later a published step carries the same slot.
            ticks.Advance(0.5);
            host.Dev(DevRequest.RunSteps(1));
            var half = reader.WaitFor(frame => frame.Step == loaded.Step + 1).SlotOf(FastFood)!.Value;
            Assert.AreEqual(first.Version, half.Version, "not refreshed at 500 ms");

            // At a full second the slot refreshes by itself, with the clock paused.
            ticks.Advance(0.5);
            var second = reader.WaitFor(frame => frame.SlotOf(FastFood)!.Value.Version != first.Version).SlotOf(FastFood)!.Value;
            Assert.AreEqual(first.Version + 1, second.Version, "one refresh at 1,000 ms");
            Assert.AreEqual(SlotStatus.Live, second.Status);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void CommandResultRefreshesItsTargetAtOnce()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log);
            using var reader = new HostReader(host);
            StartEveryUnit(host, reader);
            host.Watch(FastFood);
            var before = WaitForLive(reader, FastFood).SlotOf(FastFood)!.Value;
            Assert.IsNull(before.UnitName, "unnamed in the fixture");

            var result = Run(host, new RenameUnitCommand { UnitId = FastFood.Id, Name = "Kiosco" });
            Assert.IsTrue(result.Ok, result.Error);
            // The ticks never move, so only the command result can refresh the slot.
            var after = reader.WaitFor(frame => frame.SlotOf(FastFood)?.UnitName == "Kiosco").SlotOf(FastFood)!.Value;
            Assert.Greater(after.Version, before.Version);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void DemolishedUnitSlotTurnsGone()
        {
            var ticks = new FakeTicks();
            var log = new TestLog();
            using var host = NewHost(ticks, log);
            using var reader = new HostReader(host);
            StartEveryUnit(host, reader);
            host.Watch(FastFood);
            WaitForLive(reader, FastFood);

            var result = Run(host, new DemolishCommand { Target = new DemolishUnit { Id = FastFood.Id } });
            Assert.IsTrue(result.Ok, result.Error);
            var goneFrame = reader.WaitFor(frame => frame.SlotOf(FastFood)?.Status == SlotStatus.Gone);
            var gone = goneFrame.SlotOf(FastFood)!.Value;

            // A gone slot stays gone: later refreshes and steps never bring a view back.
            ticks.Advance(2);
            host.Dev(DevRequest.RunSteps(1));
            ticks.Advance(2);
            host.Dev(DevRequest.RunSteps(1));
            var last = reader.WaitFor(frame => frame.Step == goneFrame.Step + 2);
            Assert.AreEqual(SlotStatus.Gone, last.SlotOf(FastFood)!.Value.Status, "still gone");
            Assert.AreEqual(gone.Version, last.SlotOf(FastFood)!.Value.Version, "never refreshed again");

            // The block finds the slot as Gone, so a window knows not to send commands for it.
            var block = new InspectionBlock();
            block.Units[0].Target = FastFood;
            block.Units[0].Status = SlotStatus.Gone;
            Assert.IsTrue(block.TryFind(FastFood, out InspectionSlot<UnitInspection> found));
            Assert.AreEqual(SlotStatus.Gone, found.Status);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void FifthUnitWatchIsRefusedWithALogError()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log);
            using var reader = new HostReader(host);
            StartEveryUnit(host, reader);
            var targets = new[] { "u1", "u2", "u3", "u4", "u5" }.Select(InspectTarget.Unit).ToArray();
            foreach (var target in targets) host.Watch(target);
            var frame = reader.WaitFor(snapshot => targets.Take(4).All(target => snapshot.SlotOf(target)?.Status == SlotStatus.Live));
            HostReader.Until(() => log.Errors.Length > 0, "the refusal in the log");
            Assert.AreEqual(1, log.Errors.Length, string.Join("\n", log.Errors));
            StringAssert.Contains("u5", log.Errors[0]);
            Assert.IsNull(frame.SlotOf(targets[4]), "the fifth unit has no slot");

            // Once a window closes its slot is free again.
            host.Unwatch(targets[0]);
            host.Watch(targets[4]);
            var after = reader.WaitFor(snapshot => snapshot.SlotOf(targets[4])?.Status == SlotStatus.Live);
            Assert.IsNull(after.SlotOf(targets[0]), "unwatched");
            Assert.AreEqual(1, log.Errors.Length);
        }

        [Test]
        public void ReplaceDropsEveryWatch()
        {
            var ticks = new FakeTicks();
            var log = new TestLog();
            using var host = NewHost(ticks, log);
            using var reader = new HostReader(host);
            StartEveryUnit(host, reader);
            var state = LoadState("every-unit");
            var person = TowerMagnate.Engine.People.PersonEntityId(state.People.Id[0]);
            var targets = new[]
            {
                FastFood,
                InspectTarget.Person(person),
                InspectTarget.Shaft("s65"),
                InspectTarget.Lobby(Lobbies.LobbiesOf(state.Grid)[0].Id),
            };
            foreach (var target in targets) host.Watch(target);
            reader.WaitFor(frame => targets.All(target => frame.SlotOf(target)?.Status == SlotStatus.Live));

            // vertical-slice has a u5 and a lobby too: nothing of the old tower's watches may show on it.
            var epoch = host.Replace(TowerSource.FromJson(File.ReadAllText(StatePath("vertical-slice"))));
            var replaced = reader.WaitFor(frame => frame.TowerEpoch == epoch && frame.Phase == HostPhase.Running);
            Assert.IsTrue(replaced.Slots.All(slot => slot.Status == SlotStatus.Empty), "every slot empty on the new tower");
            ticks.Advance(1.5);
            host.Dev(DevRequest.RunSteps(1));
            var later = reader.WaitFor(frame => frame.TowerEpoch == epoch && frame.Step == replaced.Step + 1);
            Assert.IsTrue(later.Slots.All(slot => slot.Status == SlotStatus.Empty), "still empty a second later");
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void RefreshReusesTheViewObjects()
        {
            var state = LoadState("every-unit");
            var refresher = new UiStateRefresher();
            Assert.IsTrue(refresher.Watch(FastFood));
            var front = new UiState();
            var back = new UiState();
            refresher.Refresh(state, 0, true, false, front);
            refresher.Refresh(state, 0, true, false, back);
            var slot = front.Inspections.Units[0];
            Assert.AreEqual(SlotStatus.Live, slot.Status);
            var view = slot.View;
            var inside = view.Inside;
            var details = view.Details;
            var version = slot.Version;
            Assert.Greater(view.Inside.Count, 0, "people inside the fast food");

            // A second later the same objects are filled again.
            refresher.Refresh(state, 1000, false, false, front);
            Assert.Greater(slot.Version, version, "refreshed");
            Assert.AreSame(view, front.Inspections.Units[0].View);
            Assert.AreSame(inside, front.Inspections.Units[0].View.Inside);
            Assert.AreSame(details, front.Inspections.Units[0].View.Details);

            // Two frames never share a view or a list, so the main thread reads only its own.
            Assert.AreNotSame(front.Inspections.Units[0].View, back.Inspections.Units[0].View);
            Assert.AreNotSame(front.Inspections.Units[0].View.Inside, back.Inspections.Units[0].View.Inside);
            Assert.AreNotSame(front.Inspections.Units[0].View.Details.Workers, back.Inspections.Units[0].View.Details.Workers);
            CollectionAssert.AreEqual(front.Inspections.Units[0].View.Inside, back.Inspections.Units[0].View.Inside);

            // The strings are the state's own: the name and type of the unit.
            Assert.AreSame(state.Units["u5"].Type, view.Type);
        }

        [Test]
        public void NoticesQueryReturnsStoredNoticesOldestFirst()
        {
            var state = LoadState("every-unit");
            // A notice with a basement level and a loss, to check the param texts of notice-params.ts.
            state.Notices.Add(new TowerMagnate.Engine.Shared.Notice
            {
                Id = "n99999.0",
                Step = state.Step,
                Key = "news.fire",
                UnitId = null,
                Params = new NoticeParams { Level = -2, Amount = -1500 },
            });
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log);
            using var reader = new HostReader(host);
            host.Start(TowerSource.FromJson(EngineApi.SerializeState(state)));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            StoredNotice[]? notices = null;
            host.Ask(new NoticesQuery(), answer => notices = answer);
            HostReader.Until(() => notices != null, "the notices");

            Assert.AreEqual(state.Notices.Count, notices!.Length);
            for (var index = 0; index < notices.Length; index++)
            {
                var expected = state.Notices[index];
                var notice = notices[index];
                Assert.AreEqual(expected.Id, notice.Id, "id " + index);
                Assert.AreEqual(expected.Key, notice.Key, "key " + index);
                Assert.AreEqual(expected.Step, notice.Step, "step " + index);
                Assert.AreEqual(expected.UnitId, notice.UnitId, "unit " + index);
                Assert.AreEqual(NewsRules.Rules.TryGetValue(expected.Key, out var rule) && rule.Alert, notice.Alert, "alert " + index);
                if (index > 0) Assert.LessOrEqual(notices[index - 1].Step, notice.Step, "oldest first");
            }

            var report = notices.First(notice => notice.Key == "news.morningReport");
            CollectionAssert.AreEquivalent(new[] { "amount", "n" }, report.Params.Keys);
            Assert.AreEqual("$363.228", report.Params["amount"]);
            Assert.AreEqual("67", report.Params["n"]);
            Assert.AreEqual("u23", notices[0].UnitId);
            CollectionAssert.IsEmpty(notices[0].Params);

            var fire = notices[notices.Length - 1];
            Assert.AreEqual("S2", fire.Params["level"]);
            Assert.AreEqual("-$1.500", fire.Params["amount"]);
            Assert.IsTrue(fire.Alert, "a fire is an alert");
            CollectionAssert.IsEmpty(log.Errors);
        }
    }
}

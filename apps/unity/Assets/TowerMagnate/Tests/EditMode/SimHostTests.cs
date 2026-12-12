using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class SimHostTests
    {
        sealed class StepQuery : SimQuery<double>
        {
            internal override double Run(TowerState state) => state.Step;
        }

        sealed class ThrowingQuery : SimQuery<int>
        {
            internal override int Run(TowerState state) => throw new InvalidOperationException("query broke");
        }

        static SimHost NewHost(ITickSource ticks, TestLog log, int initialSpeed = 1) =>
            new SimHost(new SimHostOptions { Ticks = ticks, Log = log, InitialSpeed = initialSpeed });

        /// <summary>A new tower with a main lobby on level 1 from x 10 to 40, so floors above it are supported.</summary>
        static TowerSource TowerWithLobby()
        {
            var state = EngineApi.NewTower(1);
            var lobby = new QueuedCommand { Id = "lobby", Command = new BuildLobbyCommand { Level = 1, X0 = 10, X1 = 40, Height = 1 } };
            var result = EngineApi.Step(state, new[] { lobby }, 0);
            Assert.IsTrue(result.Results[0].Ok, "lobby: " + result.Results[0].Error);
            return TowerSource.FromJson(EngineApi.SerializeState(state));
        }

        static BuildFloorCommand Floor(double level, double x0, double x1) =>
            new BuildFloorCommand { Level = level, X0 = x0, X1 = x1 };

        /// <summary>Asks on the reader's side and waits for the answer.</summary>
        static T AskAndWait<T>(SimHost host, SimQuery<T> query)
        {
            var answers = new ConcurrentQueue<T>();
            host.Ask(query, answers.Enqueue);
            HostReader.Until(() => !answers.IsEmpty, "the answer to " + query.GetType().Name);
            answers.TryDequeue(out var answer);
            return answer;
        }

        [Test]
        public void StartsAndPublishesAtSpeedOne()
        {
            var ticks = new FakeTicks();
            var log = new TestLog();
            using var host = NewHost(ticks, log);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            ticks.Advance(10);
            var reached = reader.WaitFor(frame => frame.Step == 60);
            Assert.AreEqual(1, reached.Speed);
            Assert.AreEqual(1, host.Speed);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void ResultsArriveInSubmitOrder()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            var results = new ConcurrentQueue<CommandResult>();
            var ids = new[]
            {
                host.Submit(Floor(2, 10, 40), results.Enqueue),
                host.Submit(Floor(2, 40, 10), results.Enqueue),
                host.Submit(Floor(3, 10, 40), results.Enqueue),
            };
            CollectionAssert.AreEqual(new[] { "c1", "c2", "c3" }, ids);
            HostReader.Until(() => results.Count == 3, "three results");
            var got = results.ToArray();
            CollectionAssert.AreEqual(new[] { "c1", "c2", "c3" }, got.Select(result => result.Id).ToArray());
            Assert.IsTrue(got[0].Ok, got[0].Error);
            Assert.IsFalse(got[1].Ok);
            Assert.AreEqual(ErrorCodes.InvalidCommand, got[1].Error);
            Assert.IsTrue(got[2].Ok, got[2].Error);
        }

        [Test]
        public void CommandsApplyBeforeTheNextStep()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            var results = new ConcurrentQueue<CommandResult>();
            host.Submit(Floor(2, 10, 40), results.Enqueue);
            host.Dev(DevRequest.RunSteps(5));
            HostReader.Until(() => results.Count == 1, "the result");
            reader.WaitFor(frame => frame.Step == 5);
            results.TryPeek(out var result);
            Assert.IsTrue(result.Ok, result.Error);
            Assert.AreEqual(0, result.Step);
        }

        [Test]
        public void SubmitJsonRejectsBadJsonWithInvalidCommand()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            var results = new ConcurrentQueue<CommandResult>();
            var broken = host.SubmitJson("{\"type\":\"buildFloor\",", results.Enqueue);
            var unknown = host.SubmitJson("{\"type\":\"noSuchCommand\"}", results.Enqueue);
            var good = host.SubmitJson("{\"type\":\"buildFloor\",\"level\":2,\"x0\":10,\"x1\":40}", results.Enqueue);
            HostReader.Until(() => results.Count == 3, "three results");
            var got = results.ToArray();
            CollectionAssert.AreEqual(new[] { broken, unknown, good }, got.Select(result => result.Id).ToArray());
            Assert.IsFalse(got[0].Ok);
            Assert.AreEqual(ErrorCodes.InvalidCommand, got[0].Error);
            Assert.IsFalse(got[1].Ok);
            Assert.AreEqual(ErrorCodes.InvalidCommand, got[1].Error);
            Assert.IsTrue(got[2].Ok, got[2].Error);
        }

        [Test]
        public void CommandResolvedComesBeforeTheCallbackWithItsCommand()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            var order = new ConcurrentQueue<string>();
            host.CommandResolved += (command, result) => order.Enqueue("resolved " + command.Type + " " + result.Id);
            host.Submit(Floor(2, 10, 40), result => order.Enqueue("callback " + result.Id));
            host.SubmitJson("{\"type\":\"buildFloor\",\"level\":3,\"x0\":10,\"x1\":40}", result => order.Enqueue("callback " + result.Id));
            host.SubmitJson("{\"type\":\"buildFloor\",", result => order.Enqueue("callback " + result.Id));
            HostReader.Until(() => order.Count == 5, "five entries");
            CollectionAssert.AreEqual(
                new[] { "resolved buildFloor c1", "callback c1", "resolved buildFloor c2", "callback c2", "callback c3" },
                order.ToArray());
        }

        [Test]
        public void SetSpeedZeroBeforeAQueryStopsTheStep()
        {
            var ticks = new FakeTicks();
            var log = new TestLog();
            using var host = NewHost(ticks, log, 3);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            ticks.Advance(1);
            reader.WaitFor(frame => frame.Step > 0);
            host.SetSpeed(0);
            var hashBefore = AskAndWait(host, new HashQuery());
            var stepBefore = AskAndWait(host, new StepQuery());
            ticks.Advance(10);
            // Longer than MaxIdleWaitMs, so a host that still ran would have stepped by now.
            System.Threading.Thread.Sleep(300);
            var hashAfter = AskAndWait(host, new HashQuery());
            var stepAfter = AskAndWait(host, new StepQuery());
            Assert.Greater(stepBefore, 0);
            Assert.AreEqual(stepBefore, stepAfter);
            Assert.AreEqual(hashBefore, hashAfter);
            Assert.AreEqual(0, host.Speed);
        }

        [Test]
        public void QueryAnswersOnTheMainSide()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            var answers = new ConcurrentQueue<(int Population, double Money, int Thread)>();
            host.Ask(new PopulationAndMoneyQuery(), answer =>
                answers.Enqueue((answer.Population, answer.Money, System.Threading.Thread.CurrentThread.ManagedThreadId)));
            HostReader.Until(() => !answers.IsEmpty, "the answer");
            answers.TryDequeue(out var got);
            Assert.AreEqual(0, got.Population);
            Assert.AreEqual(EngineApi.NewTower(1).Money, got.Money);
            Assert.AreEqual(reader.ThreadId, got.Thread);
        }

        [Test]
        public void InfiniteMoneyKeepsTheCapAndRestoresRealMoney()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            var realMoney = AskAndWait(host, new PopulationAndMoneyQuery()).Money;
            Assert.AreNotEqual(Balance.MoneyCap, realMoney);

            host.Dev(DevRequest.InfiniteMoney(true));
            Assert.AreEqual(Balance.MoneyCap, AskAndWait(host, new PopulationAndMoneyQuery()).Money);

            var results = new ConcurrentQueue<CommandResult>();
            host.Submit(Floor(2, 10, 40), results.Enqueue);
            HostReader.Until(() => results.Count == 1, "the result");
            results.TryPeek(out var result);
            Assert.IsTrue(result.Ok, result.Error);
            Assert.Greater(result.Cost ?? 0, 0);
            Assert.AreEqual(Balance.MoneyCap, AskAndWait(host, new PopulationAndMoneyQuery()).Money);
            reader.WaitFor(frame => frame.Money == Balance.MoneyCap);

            host.Dev(DevRequest.InfiniteMoney(false));
            Assert.AreEqual(realMoney, AskAndWait(host, new PopulationAndMoneyQuery()).Money);
        }

        [Test]
        public void CommandLogHasEveryAppliedCommandWithItsStep()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            var results = new ConcurrentQueue<CommandResult>();
            var first = host.Submit(Floor(2, 10, 40), results.Enqueue);
            host.Dev(DevRequest.RunSteps(10));
            reader.WaitFor(frame => frame.Step == 10);
            var second = host.SubmitJson("{\"type\":\"buildFloor\",\"level\":3,\"x0\":10,\"x1\":40}", results.Enqueue);
            HostReader.Until(() => results.Count == 2, "two results");

            var applied = AskAndWait(host, new CommandLogQuery());
            Assert.AreEqual(2, applied.Length);
            Assert.AreEqual(first, applied[0].Id);
            Assert.AreEqual(0, applied[0].Step);
            StringAssert.Contains("\"type\":\"buildFloor\"", applied[0].Json);
            StringAssert.Contains("\"level\":2", applied[0].Json);
            Assert.AreEqual(second, applied[1].Id);
            Assert.AreEqual(10, applied[1].Step);
            StringAssert.Contains("\"level\":3", applied[1].Json);
        }

        [Test]
        public void ReplaceBumpsTheEpochAndKeepsTheSpeed()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 2);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            var first = reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            host.Replace(TowerSource.New(2));
            var replaced = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.TowerEpoch == first.TowerEpoch + 1);
            Assert.AreEqual(2, replaced.Speed);
            Assert.AreEqual(replaced.Step, replaced.FromStep);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void PhaseShowsLoadingDuringASlowReplace()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 2);
            using var reader = new HostReader(host);
            var gate = new System.Threading.ManualResetEventSlim(false);
            host.BeforeLoad = source => { if (source.Label.Contains("seed 2")) gate.Wait(TimeSpan.FromSeconds(10)); };
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            Assert.AreEqual(HostPhase.Running, host.Phase);

            host.Replace(TowerSource.New(2));
            HostReader.Until(() => host.Phase == HostPhase.Loading, "the Loading phase");
            // The load is held, so the phase stays Loading and the speed keeps the value set.
            System.Threading.Thread.Sleep(200);
            Assert.AreEqual(HostPhase.Loading, host.Phase);
            Assert.AreEqual(2, host.Speed);

            gate.Set();
            var replaced = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.TowerEpoch == 1);
            Assert.AreEqual(HostPhase.Running, host.Phase);
            Assert.AreEqual(2, replaced.Speed);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void FailedLoadAnswersEveryRequestWithAFailure()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 1);
            using var reader = new HostReader(host);
            host.Start(TowerSource.FromJson("{bad"));
            reader.WaitFor(frame => frame.Phase == HostPhase.Failed);
            Assert.AreEqual(HostPhase.Failed, host.Phase);

            var results = new ConcurrentQueue<CommandResult>();
            var failures = new ConcurrentQueue<string>();
            var answers = new ConcurrentQueue<string>();
            host.Submit(Floor(2, 10, 40), results.Enqueue);
            host.SubmitJson("{\"type\":\"acceptStars\"}", results.Enqueue);
            host.Ask(new HashQuery(), answers.Enqueue, failures.Enqueue);
            host.Dev(DevRequest.RunSteps(1), failures.Enqueue);
            HostReader.Until(() => results.Count == 2 && failures.Count == 2, "two results and two failures");

            foreach (var result in results)
            {
                Assert.IsFalse(result.Ok);
                Assert.AreEqual(HostErrors.HostFailed, result.Error);
            }
            CollectionAssert.AreEqual(new[] { HostErrors.HostFailed, HostErrors.HostFailed }, failures.ToArray());
            CollectionAssert.IsEmpty(answers);
            Assert.AreEqual(1, host.Speed);
        }

        [Test]
        public void EngineThatCannotStartPublishesAFailedFrame()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 1);
            host.EngineFactory = () => throw new InvalidOperationException("broken install");
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Failed);
            Assert.AreEqual(HostPhase.Failed, host.Phase);
            Assert.IsTrue(host.IsThreadAlive, "the simulation thread keeps running");
            Assert.IsTrue(log.Errors.Any(error => error.Contains("broken install")), "the error is logged");

            var results = new ConcurrentQueue<CommandResult>();
            host.Submit(Floor(2, 10, 40), results.Enqueue);
            HostReader.Until(() => results.Count == 1, "the result");
            results.TryPeek(out var result);
            Assert.AreEqual(HostErrors.HostFailed, result.Error);

            // Another tower cannot load without an engine either, and says so in a frame of its epoch.
            var epoch = host.Replace(TowerSource.New(2));
            reader.WaitFor(frame => frame.Phase == HostPhase.Failed && frame.TowerEpoch == epoch);
        }

        [Test]
        public void AQueryThatThrowsCallsItsFailure()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            var failures = new ConcurrentQueue<string>();
            host.Ask(new ThrowingQuery(), _ => Assert.Fail("answered"), failures.Enqueue);
            HostReader.Until(() => failures.Count == 1, "the failure");
            failures.TryPeek(out var message);
            StringAssert.Contains("query broke", message);
            // The tower keeps running after a query fails.
            Assert.IsNotNull(AskAndWait(host, new HashQuery()));
        }

        [Test]
        public void ReplaceAfterAFailedLoadRunsAtTheSpeedThatWasSet()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 3);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            host.Replace(TowerSource.FromJson("{bad"));
            reader.WaitFor(frame => frame.Phase == HostPhase.Failed);
            Assert.AreEqual(3, host.Speed);
            host.Replace(TowerSource.New(2));
            var running = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.TowerEpoch == 2);
            Assert.AreEqual(3, running.Speed);
            Assert.AreEqual(GameClock.Multipliers[3], host.Clock.Anchor.Multiplier);
        }

        [Test]
        public void RequestsAfterShutdownAreAnsweredAndDisposeIsSafe()
        {
            var log = new TestLog();
            var host = NewHost(new FakeTicks(), log, 0);
            host.Start(TowerSource.New(1));
            host.Shutdown(TimeSpan.FromSeconds(5));
            Assert.IsFalse(host.IsThreadAlive);
            host.Shutdown(TimeSpan.FromSeconds(5));

            var results = new ConcurrentQueue<CommandResult>();
            var failures = new ConcurrentQueue<string>();
            host.Submit(Floor(2, 10, 40), results.Enqueue);
            host.Ask(new HashQuery(), _ => Assert.Fail("answered"), failures.Enqueue);
            host.DrainResults();
            Assert.AreEqual(1, results.Count);
            results.TryPeek(out var result);
            Assert.AreEqual(HostErrors.HostStopped, result.Error);
            CollectionAssert.AreEqual(new[] { HostErrors.HostStopped }, failures.ToArray());

            host.Dispose();
            host.Dispose();
            Assert.Throws<ObjectDisposedException>(() => host.Submit(Floor(2, 10, 40), _ => { }));
            host.TryTakeFrame(out _);
            host.DrainResults();
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void DevUnitCheckerIsTheHotelOverlay()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            var first = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.LayoutVersion > 0);
            Assert.AreEqual(OverlayKind.Normal, first.Overlay);

            host.Dev(DevRequest.UnitChecker(true));
            var hotel = reader.WaitFor(frame => frame.Overlay == OverlayKind.Hotel);
            Assert.AreEqual(first.LayoutVersion + 1, hotel.LayoutVersion, "one new layout version");

            host.Dev(DevRequest.UnitChecker(false));
            var normal = reader.WaitFor(frame => frame.Overlay == OverlayKind.Normal);
            Assert.AreEqual(hotel.LayoutVersion + 1, normal.LayoutVersion);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void SetOverlayBuildsOneLayoutPerChangeAndDrivesTheHeatMap()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log, 0);
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            var first = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.LayoutVersion > 0);

            host.SetOverlay(OverlayKind.Evaluation);
            var evaluation = reader.WaitFor(frame => frame.Overlay == OverlayKind.Evaluation);
            Assert.AreEqual(first.LayoutVersion + 1, evaluation.LayoutVersion);
            Assert.AreEqual(HeatOverlay.Off, evaluation.HeatKind);

            // The same kind again changes nothing: the next change is one version on.
            host.SetOverlay(OverlayKind.Evaluation);
            host.SetOverlay(OverlayKind.Noise);
            var noise = reader.WaitFor(frame => frame.Overlay == OverlayKind.Noise);
            Assert.AreEqual(evaluation.LayoutVersion + 1, noise.LayoutVersion, "selecting the selected overlay built nothing");
            Assert.AreEqual(HeatOverlay.Noise, reader.WaitFor(frame => frame.HeatKind == HeatOverlay.Noise).HeatKind);

            host.SetOverlay(OverlayKind.Dirt);
            reader.WaitFor(frame => frame.Overlay == OverlayKind.Dirt && frame.HeatKind == HeatOverlay.Dirt);
            host.SetOverlay(OverlayKind.Price);
            var price = reader.WaitFor(frame => frame.Overlay == OverlayKind.Price && frame.HeatKind == HeatOverlay.Off);
            Assert.AreEqual(noise.LayoutVersion + 2, price.LayoutVersion);
            Assert.Throws<ArgumentOutOfRangeException>(() => host.SetOverlay((OverlayKind)9));
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void DisposeStopsTheThreadWithinTwoSeconds()
        {
            var log = new TestLog();
            var host = new SimHost(new SimHostOptions { Log = log, InitialSpeed = 3 });
            using (var reader = new HostReader(host))
            {
                host.Start(TowerSource.New(1));
                reader.WaitFor(frame => frame.Phase == HostPhase.Running);
                var clock = Stopwatch.StartNew();
                host.Dispose();
                Assert.Less(clock.Elapsed.TotalSeconds, 2.0);
            }
            Assert.IsFalse(host.IsThreadAlive);
            host.Dispose();
            CollectionAssert.IsEmpty(log.Errors);
        }
    }
}

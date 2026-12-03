using System;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>A millisecond clock the test moves by hand.</summary>
    public sealed class FakeMillisClock : IMillisClock
    {
        public double NowMs { get; set; }
    }

    /// <summary>
    /// The cases of apps/web/src/worker/saveScheduler.test.ts. The TS scheduler runs on timers and
    /// calls save itself; this one is polled. The driver stands in for both: it moves the clock one
    /// millisecond at a time, calls Tick after each move, counts the saves Tick starts and answers
    /// them with the next queued outcome (Saved when the queue is empty), unless the test holds them.
    /// flush() of the TS class is SaveCoordinator.SaveNowAndWait here, so the flush cases check the
    /// same order through SaveNow, Tick and Finished.
    /// </summary>
    public sealed class SaveSchedulerTests
    {
        sealed class Driver
        {
            public readonly FakeMillisClock Clock = new FakeMillisClock();
            public readonly SaveScheduler S;
            public readonly Queue<UploadOutcome> Outcomes = new Queue<UploadOutcome>();
            public int Saves;
            public int StaleCalls;
            public int UnauthenticatedCalls;
            /// <summary>When true, a started save stays in flight until Release.</summary>
            public bool Hold;
            public bool Holding;
            readonly List<bool> failingChanges = new List<bool>();
            bool lastFailing;

            public Driver(params UploadOutcome[] outcomes)
            {
                foreach (var outcome in outcomes) Outcomes.Enqueue(outcome);
                S = new SaveScheduler(Clock);
                S.Stale += () => StaleCalls++;
                S.Unauthenticated += () => UnauthenticatedCalls++;
            }

            /// <summary>Failing changes seen after each Tick, as onFailingChange would report them.</summary>
            public IReadOnlyList<bool> FailingChanges => failingChanges;

            public void Pump()
            {
                while (S.Tick())
                {
                    Saves++;
                    if (Hold)
                    {
                        Holding = true;
                        Watch();
                        return;
                    }
                    S.Finished(Outcomes.Count > 0 ? Outcomes.Dequeue() : UploadOutcome.Saved);
                    Watch();
                }
                Watch();
            }

            public void Release(UploadOutcome outcome)
            {
                Assert.IsTrue(Holding, "a save is held");
                Holding = false;
                S.Finished(outcome);
                Watch();
            }

            public void Advance(double ms)
            {
                Pump();
                for (var i = 0; i < ms; i++)
                {
                    Clock.NowMs += 1;
                    Pump();
                }
            }

            void Watch()
            {
                if (S.Failing == lastFailing) return;
                lastFailing = S.Failing;
                failingChanges.Add(lastFailing);
            }
        }

        [Test]
        public void AutosavesEvery30S()
        {
            var d = new Driver();
            d.S.Start();
            d.Advance(29_999);
            Assert.AreEqual(0, d.Saves);
            d.Advance(1);
            Assert.AreEqual(1, d.Saves);
            d.Advance(30_000);
            Assert.AreEqual(2, d.Saves);
        }

        [Test]
        public void ChangedSavesOnce5SAfterTheLastChange()
        {
            var d = new Driver();
            d.S.Start();
            d.S.Changed();
            d.Advance(1000);
            d.S.Changed();
            d.Advance(1000);
            d.S.Changed();
            d.Advance(4999);
            Assert.AreEqual(0, d.Saves);
            d.Advance(1);
            Assert.AreEqual(1, d.Saves);
            d.Advance(4000);
            Assert.AreEqual(1, d.Saves);
        }

        [Test]
        public void SaveNowDuringASaveRunsOneMoreSaveAfterIt()
        {
            var d = new Driver { Hold = true };
            d.S.Start();
            d.S.SaveNow();
            d.Pump();
            Assert.AreEqual(1, d.Saves);
            d.S.SaveNow();
            d.S.SaveNow();
            d.Pump();
            Assert.AreEqual(1, d.Saves);
            d.Hold = false;
            d.Release(UploadOutcome.Saved);
            d.Advance(0);
            Assert.AreEqual(2, d.Saves);
        }

        [Test]
        public void RetriesAt5_15_30ThenEvery60S()
        {
            var d = new Driver(UploadOutcome.Failed, UploadOutcome.Failed, UploadOutcome.Failed, UploadOutcome.Failed, UploadOutcome.Failed);
            d.S.Start();
            d.S.SaveNow();
            d.Advance(0);
            Assert.AreEqual(1, d.Saves);
            foreach (var (delay, count) in new[] { (5_000, 2), (15_000, 3), (30_000, 4), (60_000, 5), (60_000, 6) })
            {
                d.Advance(delay - 1);
                Assert.AreEqual(count - 1, d.Saves, "before " + delay);
                d.Advance(1);
                Assert.AreEqual(count, d.Saves, "at " + delay);
            }
        }

        [Test]
        public void RetriesAt5_15_30_60ThenEvery60()
        {
            var outcomes = new UploadOutcome[8];
            for (var i = 0; i < outcomes.Length; i++) outcomes[i] = UploadOutcome.Failed;
            var d = new Driver(outcomes);
            d.S.Start();
            d.S.SaveNow();
            d.Advance(0);
            var starts = new List<double> { d.Clock.NowMs };
            while (starts.Count < 7)
            {
                var before = d.Saves;
                while (d.Saves == before) d.Advance(1);
                starts.Add(d.Clock.NowMs);
            }
            var gaps = new List<double>();
            for (var i = 1; i < starts.Count; i++) gaps.Add(starts[i] - starts[i - 1]);
            CollectionAssert.AreEqual(new double[] { 5000, 15000, 30000, 60000, 60000, 60000 }, gaps);
            CollectionAssert.AreEqual(new double[] { 5000, 15000, 30000, 60000 }, SaveScheduler.RetryDelaysMs);
        }

        [Test]
        public void ReportsFailingAfterTwoMinutesWithoutASaveAndClearsItOnSuccess()
        {
            var outcomes = new UploadOutcome[10];
            for (var i = 0; i < outcomes.Length; i++) outcomes[i] = UploadOutcome.Failed;
            var d = new Driver(outcomes);
            d.S.Start();
            d.S.SaveNow();
            d.Advance(119_999);
            Assert.AreEqual(0, d.FailingChanges.Count);
            d.Advance(1);
            CollectionAssert.AreEqual(new[] { true }, d.FailingChanges);
            d.Advance(60_000);
            Assert.AreEqual(1, d.FailingChanges.Count);
            d.Outcomes.Clear();
            d.Advance(60_000);
            CollectionAssert.AreEqual(new[] { true, false }, d.FailingChanges);
            Assert.Greater(d.Saves, 0);
        }

        [Test]
        public void FailingAfter120Seconds()
        {
            var d = new Driver();
            d.S.Start();
            d.Advance(29_999);
            // The autosave at 30 s and every retry after it fail; the last success is the start.
            for (var i = 0; i < 20; i++) d.Outcomes.Enqueue(UploadOutcome.Failed);
            d.Advance(1);
            Assert.AreEqual(1, d.Saves);
            d.Advance(120_000 - 30_000 - 1);
            Assert.IsFalse(d.S.Failing, "119.999 s after the last success");
            d.Advance(1);
            Assert.IsTrue(d.S.Failing, "120 s after the last success");
            Assert.AreEqual(SaveScheduler.SaveFailingAfterMs, d.Clock.NowMs);
        }

        [Test]
        public void PendingSaveRunsAfterTheOneInFlight()
        {
            var d = new Driver { Hold = true };
            d.S.Start();
            d.Advance(30_000);
            Assert.AreEqual(1, d.Saves, "the autosave is in flight");
            d.S.Changed();
            d.S.SaveNow();
            d.Advance(10_000);
            Assert.AreEqual(1, d.Saves, "one save in flight at a time");
            d.Release(UploadOutcome.Saved);
            d.Pump();
            Assert.AreEqual(2, d.Saves, "the pending save starts at the first tick after the one in flight");
            d.Hold = false;
            d.Release(UploadOutcome.Saved);
            d.Advance(29_999);
            Assert.AreEqual(2, d.Saves, "the change was saved by the pending save");
            d.Advance(1);
            Assert.AreEqual(3, d.Saves, "the next autosave is 30 s after the last success");
        }

        [Test]
        public void StaleStopsEveryTimerAndNeverSavesAgain()
        {
            var d = new Driver(UploadOutcome.Stale);
            d.S.Start();
            d.S.Changed();
            d.S.SaveNow();
            d.Advance(0);
            Assert.AreEqual(1, d.StaleCalls);
            Assert.IsTrue(d.S.Dead);
            d.S.Changed();
            d.S.SaveNow();
            d.Advance(300_000);
            Assert.AreEqual(1, d.Saves);
            Assert.AreEqual(1, d.StaleCalls);
            Assert.IsFalse(d.S.HasDueTimes);
        }

        [Test]
        public void StopDuringASaveLeavesNoTimerAndNoLaterCallbacks()
        {
            var d = new Driver { Hold = true };
            d.S.Start();
            d.S.SaveNow();
            d.Pump();
            d.S.Stop();
            d.Release(UploadOutcome.Stale);
            d.Hold = false;
            d.Advance(300_000);
            Assert.AreEqual(1, d.Saves);
            Assert.AreEqual(0, d.StaleCalls);
            Assert.AreEqual(0, d.FailingChanges.Count);
            Assert.IsFalse(d.S.HasDueTimes);
        }

        [Test]
        public void ChangedDuringASaveSaves5SAfterTheChange()
        {
            var d = new Driver { Hold = true };
            d.S.Start();
            d.S.SaveNow();
            d.Advance(1000);
            d.S.Changed();
            d.Advance(2000);
            d.Hold = false;
            d.Release(UploadOutcome.Saved);
            d.Advance(2999);
            Assert.AreEqual(1, d.Saves);
            d.Advance(1);
            Assert.AreEqual(2, d.Saves);
        }

        [Test]
        public void UnauthenticatedStopsEveryTimerAndCallsOnUnauthenticatedOnce()
        {
            var d = new Driver(UploadOutcome.Unauthenticated);
            d.S.Start();
            d.S.SaveNow();
            d.Advance(0);
            Assert.AreEqual(1, d.UnauthenticatedCalls);
            d.S.Changed();
            d.S.SaveNow();
            d.Advance(300_000);
            Assert.AreEqual(1, d.Saves);
            Assert.AreEqual(0, d.StaleCalls);
            Assert.IsTrue(d.S.Dead);
            Assert.IsFalse(d.S.HasDueTimes);
        }

        [Test]
        public void FlushSavesNowAndResolvesWithTheOutcomeOnceTheUploadFinished()
        {
            var d = new Driver { Hold = true };
            d.S.Start();
            d.S.SaveNow();
            d.Pump();
            Assert.AreEqual(1, d.Saves);
            Assert.IsTrue(d.S.InFlight, "not finished before the upload answers");
            d.Hold = false;
            d.Release(UploadOutcome.Saved);
            Assert.IsFalse(d.S.InFlight);
            Assert.IsFalse(d.S.Failing);
        }

        [Test]
        public void FlushDuringASaveWaitsForOneMoreSaveAfterIt()
        {
            var d = new Driver { Hold = true };
            d.S.Start();
            d.S.SaveNow();
            d.Pump();
            d.S.SaveNow();
            d.Release(UploadOutcome.Failed);
            d.Pump();
            Assert.AreEqual(2, d.Saves, "the second save starts right after the first, not at the retry delay");
            Assert.IsTrue(d.S.InFlight);
            d.Release(UploadOutcome.Saved);
            Assert.IsFalse(d.S.InFlight);
        }

        [Test]
        public void FlushAfterStopResolvesFailedWithoutSaving()
        {
            var d = new Driver();
            d.S.Start();
            d.S.Stop();
            d.S.SaveNow();
            d.Advance(0);
            Assert.AreEqual(0, d.Saves);
            Assert.IsTrue(d.S.Dead);
        }

        [Test]
        public void SurvivesThrowingCallbacks()
        {
            var clock = new FakeMillisClock();
            var s = new SaveScheduler(clock);
            s.Unauthenticated += () => throw new InvalidOperationException("boom");
            s.Start();
            s.SaveNow();
            Assert.IsTrue(s.Tick());
            Assert.DoesNotThrow(() => s.Finished(UploadOutcome.Unauthenticated));
            Assert.IsTrue(s.Dead);

            var d = new Driver();
            d.S.Stale += () => throw new InvalidOperationException("boom");
            for (var i = 0; i < 100; i++) d.Outcomes.Enqueue(UploadOutcome.Failed);
            d.S.Start();
            d.S.SaveNow();
            d.Advance(130_000);
            Assert.IsTrue(d.S.Failing);
            Assert.Greater(d.Saves, 4);
        }

        [Test]
        public void RejectedWaitsForTheNextAutosaveInsteadOfRetrying()
        {
            var d = new Driver(UploadOutcome.Rejected);
            d.S.Start();
            d.S.SaveNow();
            d.Advance(0);
            Assert.AreEqual(1, d.Saves);
            d.Advance(29_999);
            Assert.AreEqual(1, d.Saves, "no retry at 5 s");
            d.Advance(1);
            Assert.AreEqual(2, d.Saves, "the next autosave");
        }

        [Test]
        public void TickMillisClockReadsTheTickSource()
        {
            var ticks = new FakeTicks();
            var clock = new TickMillisClock(ticks);
            var start = clock.NowMs;
            ticks.Advance(1.5);
            Assert.AreEqual(1500, clock.NowMs - start, 1e-6);
        }
    }
}

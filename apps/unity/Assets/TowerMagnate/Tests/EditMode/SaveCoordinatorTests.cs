using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class SaveCoordinatorTests
    {
        const string PlayToken = "play-1";
        const string ServerSavedAt = "2026-12-03T10:00:00.000Z";

        /// <summary>
        /// The server's save routes, answered by a function per request so a test can hold or fail
        /// one. Safe for the save worker: the record is locked.
        /// </summary>
        sealed class FakeSaveServer : HttpMessageHandler
        {
            public sealed class Put
            {
                public byte[] Body = Array.Empty<byte>();
                public string? PlayToken;
                public string? SchemaVersion;
            }

            readonly object gate = new object();
            readonly List<Put> puts = new List<Put>();
            int gets;
            int active;
            int maxActive;

            /// <summary>Answers each PUT. The default answers 204.</summary>
            public Func<Put, CancellationToken, Task<HttpResponseMessage>> OnPut =
                (put, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));

            public Put[] Puts
            {
                get { lock (gate) return puts.ToArray(); }
            }

            public int Gets
            {
                get { lock (gate) return gets; }
            }

            /// <summary>The most PUTs that were in the handler at once.</summary>
            public int MaxConcurrentPuts
            {
                get { lock (gate) return maxActive; }
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                if (request.Method == HttpMethod.Put)
                {
                    var put = new Put
                    {
                        Body = await request.Content!.ReadAsByteArrayAsync().ConfigureAwait(false),
                        PlayToken = request.Headers.TryGetValues(TowerApi.PlayTokenHeader, out var token) ? token.Single() : null,
                        SchemaVersion = request.Headers.TryGetValues(TowerApi.SchemaVersionHeader, out var schema) ? schema.Single() : null,
                    };
                    lock (gate)
                    {
                        puts.Add(put);
                        active++;
                        maxActive = Math.Max(maxActive, active);
                    }
                    try
                    {
                        return await OnPut(put, ct).ConfigureAwait(false);
                    }
                    finally
                    {
                        lock (gate) active--;
                    }
                }
                lock (gate) gets++;
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1 }) };
                response.Headers.TryAddWithoutValidation(TowerApi.SavedAtHeader, ServerSavedAt);
                response.Headers.TryAddWithoutValidation(TowerApi.SchemaVersionHeader, "1");
                return response;
            }
        }

        sealed class Rig : IDisposable
        {
            public readonly FakeMillisClock Clock = new FakeMillisClock();
            public readonly FakeSaveServer Server = new FakeSaveServer();
            public readonly TestLog Log = new TestLog();
            public readonly SaveScheduler Scheduler;
            public readonly LocalSaveStore Local;
            public readonly SaveCoordinator Saves;
            public readonly TowerState State = EngineApi.NewTower(1);
            public double? RealMoney;
            readonly string root;

            public Rig(bool serializeOnWorker)
            {
                root = Path.Combine(Path.GetTempPath(), "tm-save-coordinator-" + Guid.NewGuid().ToString("N"));
                Scheduler = new SaveScheduler(Clock);
                Local = new LocalSaveStore(Path.Combine(root, "towers", "7"));
                var api = new TowerApi(new HttpClient(Server), new Uri("http://localhost:4101")) { Token = "session" };
                Saves = new SaveCoordinator(Scheduler, api, Local, serializeOnWorker, Log) { PlayToken = PlayToken };
            }

            public void Tick() => Saves.Tick(State, RealMoney);

            public void At(double ms)
            {
                Clock.NowMs = ms;
                Tick();
            }

            /// <summary>Ticks as the simulation thread would until the condition holds.</summary>
            public void TickUntil(Func<bool> condition, string what)
            {
                var watch = Stopwatch.StartNew();
                while (!condition())
                {
                    if (watch.Elapsed > TimeSpan.FromSeconds(10)) Assert.Fail("Timed out waiting for " + what);
                    Tick();
                    Thread.Sleep(1);
                }
            }

            /// <summary>Ticks for a while to show that nothing starts.</summary>
            public void TickFor(int milliseconds)
            {
                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < milliseconds)
                {
                    Tick();
                    Thread.Sleep(1);
                }
            }

            public void Dispose()
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static void StepTower(TowerState state, int steps)
        {
            var result = EngineApi.Step(state, Array.Empty<QueuedCommand>(), steps);
            Assert.IsNotNull(result);
        }

        [Test]
        public void AutosaveUploadsAfter30Seconds([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            StepTower(rig.State, 12);
            rig.At(0);
            rig.At(29_999);
            rig.TickFor(50);
            Assert.AreEqual(0, rig.Server.Puts.Length);
            Assert.AreEqual(SaveStatus.Idle, rig.Saves.Status);

            rig.At(30_000);
            rig.TickUntil(() => rig.Saves.Status == SaveStatus.Saved, "the autosave");

            var put = rig.Server.Puts.Single();
            Assert.AreEqual(PlayToken, put.PlayToken);
            Assert.AreEqual("1", put.SchemaVersion);
            var saved = EngineApi.FromGzip(put.Body);
            Assert.AreEqual(12, saved.Step);
            Assert.AreEqual(EngineApi.HashState(rig.State), EngineApi.HashState(saved));
            CollectionAssert.IsEmpty(rig.Log.Errors);
        }

        [Test]
        public void CommandSavesAfter5Seconds([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.At(1000);
            rig.Saves.Changed();
            rig.At(5999);
            rig.TickFor(50);
            Assert.AreEqual(0, rig.Server.Puts.Length);

            rig.At(6000);
            rig.TickUntil(() => rig.Server.Puts.Length == 1 && rig.Saves.Status == SaveStatus.Saved, "the change save");
            rig.TickFor(50);
            Assert.AreEqual(1, rig.Server.Puts.Length);
        }

        [Test]
        public void OneUploadInFlightAndTheNewestStateNext([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            var release = new TaskCompletionSource<HttpResponseMessage>();
            var first = true;
            rig.Server.OnPut = (put, ct) =>
            {
                if (!first) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
                first = false;
                return release.Task;
            };
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => rig.Server.Puts.Length == 1, "the first upload");
            Assert.AreEqual(SaveStatus.Saving, rig.Saves.Status);

            StepTower(rig.State, 20);
            rig.Saves.Changed();
            rig.At(36_000);
            rig.TickFor(100);
            Assert.AreEqual(1, rig.Server.Puts.Length, "one upload in flight");

            release.SetResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            rig.TickUntil(() => rig.Server.Puts.Length == 2 && rig.Saves.Status == SaveStatus.Saved, "the second upload");

            var puts = rig.Server.Puts;
            Assert.AreEqual(0, EngineApi.FromGzip(puts[0].Body).Step);
            Assert.AreEqual(20, EngineApi.FromGzip(puts[1].Body).Step, "the newest state");
        }

        [Test]
        public void InfiniteMoneySavesRealMoney([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.State.Money = 999_999_999;
            rig.RealMoney = 12_345;
            var liveHash = EngineApi.HashState(rig.State);
            rig.At(0);
            rig.Saves.Changed();
            rig.At(5000);
            rig.TickUntil(() => rig.Saves.Status == SaveStatus.Saved, "the save");

            Assert.AreEqual(12_345, EngineApi.FromGzip(rig.Server.Puts.Single().Body).Money);
            Assert.AreEqual(999_999_999, rig.State.Money, "the live state keeps its money");
            Assert.AreEqual(liveHash, EngineApi.HashState(rig.State), "saving does not change the live state");
            Assert.IsTrue(rig.Local.TryRead(out var local, out _));
            Assert.AreEqual(12_345, EngineApi.FromGzip(local).Money);
        }

        [Test]
        public void StaleStopsSavingAndRaisesStale([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            var stale = 0;
            rig.Scheduler.Stale += () => stale++;
            rig.Server.OnPut = (put, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = new StringContent("{\"error\":\"x\",\"code\":\"stale\"}", Encoding.UTF8, "application/json"),
            });
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => stale == 1, "Stale");

            Assert.AreEqual(SaveStatus.Stopped, rig.Saves.Status);
            rig.Saves.Changed();
            rig.At(400_000);
            rig.TickFor(50);
            Assert.AreEqual(1, rig.Server.Puts.Length);
            Assert.AreEqual(1, stale);
            Assert.AreEqual(0, rig.Server.Gets);
        }

        [Test]
        public void UnauthorizedStopsSavingAndRaisesUnauthenticated([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            var lost = 0;
            rig.Scheduler.Unauthenticated += () => lost++;
            rig.Server.OnPut = (put, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => lost == 1, "Unauthenticated");

            Assert.AreEqual(SaveStatus.LoggedOut, rig.Saves.Status);
            rig.Saves.Changed();
            rig.At(400_000);
            rig.TickFor(50);
            Assert.AreEqual(1, rig.Server.Puts.Length);
            Assert.AreEqual(1, lost);
        }

        [Test]
        public void RejectedIsLoggedAndKeptLocally([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.Server.OnPut = (put, ct) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)413));
            StepTower(rig.State, 3);
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => rig.Log.Errors.Length > 0, "the rejection in the log");

            StringAssert.Contains("rejected", rig.Log.Errors.Single());
            Assert.AreEqual(SaveStatus.Failing, rig.Saves.Status, "a rejected save shows at once");
            Assert.IsTrue(rig.Local.TryRead(out var local, out var meta));
            CollectionAssert.AreEqual(rig.Server.Puts.Single().Body, local);
            Assert.IsFalse(meta.Uploaded);
            Assert.AreEqual(3, meta.Step);
            Assert.AreEqual(0, rig.Server.Gets);

            // Not retried at 5 s; the next autosave tries again.
            rig.At(36_000);
            rig.TickFor(50);
            Assert.AreEqual(1, rig.Server.Puts.Length);
        }

        [Test]
        public void EverySaveWritesTheLocalCopyFirst([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            var checks = new ConcurrentQueue<string>();
            rig.Server.OnPut = (put, ct) =>
            {
                if (!rig.Local.TryRead(out var local, out var meta)) checks.Enqueue("no local copy");
                else if (!local.SequenceEqual(put.Body)) checks.Enqueue("local copy differs");
                else if (meta.Uploaded) checks.Enqueue("marked uploaded before the upload");
                else checks.Enqueue("ok");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            };
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => checks.Count == 1 && !rig.Saves.InFlight, "the first upload to fail");
            StepTower(rig.State, 7);
            rig.At(35_000);
            rig.TickUntil(() => checks.Count == 2, "the retry");

            CollectionAssert.AreEqual(new[] { "ok", "ok" }, checks);
            Assert.IsTrue(rig.Local.TryRead(out var last, out var lastMeta));
            Assert.AreEqual(7, EngineApi.FromGzip(last).Step);
            Assert.AreEqual(7, lastMeta.Step);
        }

        [Test]
        public void SavedUpdatesMetaWithServerSavedAt([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            StepTower(rig.State, 5);
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => rig.Saves.Status == SaveStatus.Saved, "the save");

            Assert.AreEqual(1, rig.Server.Gets);
            Assert.IsTrue(rig.Local.TryRead(out var local, out var meta));
            CollectionAssert.AreEqual(rig.Server.Puts.Single().Body, local);
            Assert.IsTrue(meta.Uploaded);
            Assert.AreEqual(DateTimeOffset.Parse(ServerSavedAt, System.Globalization.CultureInfo.InvariantCulture), meta.BasedOnServerSavedAt);
            Assert.AreEqual(5, meta.Step);
            Assert.AreEqual(local.Length, meta.Bytes);
            Assert.AreEqual(meta.BasedOnServerSavedAt, rig.Saves.ServerSavedAt);
        }

        [Test]
        public void QuitSaveGivesUpAfterFiveSeconds([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.Server.OnPut = async (put, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            };
            rig.At(0);
            StepTower(rig.State, 4);

            var watch = Stopwatch.StartNew();
            rig.Saves.SaveNowAndWait(rig.State, TimeSpan.FromSeconds(5));
            watch.Stop();

            Assert.That(watch.Elapsed.TotalSeconds, Is.InRange(4.5, 6.0), "gave up at the limit");
            Assert.AreEqual(1, rig.Server.Puts.Length);
            Assert.IsTrue(rig.Local.TryRead(out var local, out var meta), "the local copy was written before the upload");
            Assert.AreEqual(4, EngineApi.FromGzip(local).Step);
            Assert.IsFalse(meta.Uploaded);
            Assert.IsTrue(rig.Log.Lines.Any(line => line.Contains("quit save")), string.Join("\n", rig.Log.Lines));
        }

        [Test]
        public void QuitSaveUploadsTheNewestStateAndReturns([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.At(0);
            StepTower(rig.State, 9);

            var watch = Stopwatch.StartNew();
            rig.Saves.SaveNowAndWait(rig.State, TimeSpan.FromSeconds(5));

            Assert.Less(watch.Elapsed.TotalSeconds, 4);
            Assert.AreEqual(9, EngineApi.FromGzip(rig.Server.Puts.Single().Body).Step);
            Assert.IsTrue(rig.Local.TryRead(out _, out var meta));
            Assert.IsTrue(meta.Uploaded);
        }

        [Test]
        public void QuitWhileAnUploadHangsWritesTheNewestStateLocally([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.Server.OnPut = async (put, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            };
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => rig.Server.Puts.Length == 1, "the hanging autosave");
            StepTower(rig.State, 6);

            var watch = Stopwatch.StartNew();
            rig.Saves.SaveNowAndWait(rig.State, TimeSpan.FromSeconds(5));
            watch.Stop();

            Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(6.0), "returned within the limit");
            Assert.IsTrue(rig.Local.TryRead(out var local, out var meta));
            Assert.AreEqual(6, EngineApi.FromGzip(local).Step, "the local copy holds the newest state");
            Assert.AreEqual(6, meta.Step);
            Assert.IsFalse(meta.Uploaded);
            Assert.AreEqual(1, rig.Server.MaxConcurrentPuts, "no two uploads at once");
            Assert.AreEqual(2, rig.Server.Puts.Length, "the autosave, then the quit upload");
            Assert.AreEqual(6, EngineApi.FromGzip(rig.Server.Puts[1].Body).Step);
        }

        [Test]
        public void QuitWhileAQuickUploadIsInFlightUploadsTheNewestState([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.Server.OnPut = async (put, ct) =>
            {
                await Task.Delay(200, ct).ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            };
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => rig.Server.Puts.Length == 1, "the autosave");
            StepTower(rig.State, 8);

            var watch = Stopwatch.StartNew();
            rig.Saves.SaveNowAndWait(rig.State, TimeSpan.FromSeconds(5));

            Assert.Less(watch.Elapsed.TotalSeconds, 4);
            var puts = rig.Server.Puts;
            Assert.AreEqual(8, EngineApi.FromGzip(puts[puts.Length - 1].Body).Step, "the newest state was uploaded");
            Assert.AreEqual(1, rig.Server.MaxConcurrentPuts);
            Assert.IsTrue(rig.Local.TryRead(out var local, out var meta));
            Assert.AreEqual(8, EngineApi.FromGzip(local).Step);
            Assert.IsTrue(meta.Uploaded);
            Assert.AreEqual(SaveStatus.Saved, rig.Saves.Status);
        }

        [Test]
        public void LocalWriteThatThrowsStillUploadsAndLeavesTheMetaAlone([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            StepTower(rig.State, 2);
            rig.At(0);
            rig.Saves.Changed();
            rig.At(5000);
            rig.TickUntil(() => rig.Saves.Status == SaveStatus.Saved, "the first save");

            rig.Local.AfterTempFilesWritten = () => throw new IOException("disk full");
            StepTower(rig.State, 3);
            rig.Saves.Changed();
            rig.At(10_000);
            rig.TickUntil(() => rig.Server.Puts.Length == 2 && rig.Saves.Status == SaveStatus.Saved, "the second upload");

            Assert.AreEqual(5, EngineApi.FromGzip(rig.Server.Puts[1].Body).Step, "uploaded despite the local failure");
            StringAssert.Contains("Could not write the local save copy", rig.Log.Errors.Single());
            Assert.IsTrue(rig.Local.TryRead(out var local, out var meta));
            Assert.AreEqual(2, EngineApi.FromGzip(local).Step, "the previous copy stays");
            Assert.AreEqual(2, meta.Step, "its meta was not overwritten by the second save's");
        }

        [Test]
        public void NoPlayTokenWritesOnlyTheLocalCopy([Values(true, false)] bool serializeOnWorker)
        {
            using var rig = new Rig(serializeOnWorker);
            rig.Saves.PlayToken = null;
            Assert.IsTrue(rig.Saves.LocalOnly);
            rig.At(0);
            rig.At(30_000);
            rig.TickUntil(() => rig.Local.TryRead(out _, out _) && !rig.Saves.InFlight, "the local copy");

            Assert.AreEqual(0, rig.Server.Puts.Length);
            Assert.IsTrue(rig.Local.TryRead(out _, out var meta));
            Assert.IsFalse(meta.Uploaded);
        }
    }
}

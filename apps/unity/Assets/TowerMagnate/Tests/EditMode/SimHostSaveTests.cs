using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The host and the save coordinator together: command saves, the frame status, the quit save, Freeze and a session swap.</summary>
    public sealed class SimHostSaveTests
    {
        /// <summary>
        /// Answers every PUT with 204 and x-saved-at (or with Answer), and records the play token and
        /// the bearer of each. Thread-safe.
        /// </summary>
        sealed class SaveServer : HttpMessageHandler
        {
            readonly object gate = new object();
            readonly List<string?> tokens = new List<string?>();
            readonly List<string?> bearers = new List<string?>();

            /// <summary>Answers a PUT by its play token; null answers 204 at once.</summary>
            public Func<string?, Task<HttpResponseMessage>>? Answer;

            public string?[] Tokens
            {
                get { lock (gate) return tokens.ToArray(); }
            }

            public string?[] Bearers
            {
                get { lock (gate) return bearers.ToArray(); }
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                if (request.Method != HttpMethod.Put) throw new InvalidOperationException("only PUT is expected, got " + request.Method);
                var token = request.Headers.TryGetValues(TowerApi.PlayTokenHeader, out var values) ? values.Single() : null;
                lock (gate)
                {
                    tokens.Add(token);
                    bearers.Add(request.Headers.Authorization?.Parameter);
                }
                if (Answer != null) return Answer(token);
                return Task.FromResult(Saved());
            }

            public static HttpResponseMessage Saved()
            {
                var response = new HttpResponseMessage(HttpStatusCode.NoContent);
                response.Headers.TryAddWithoutValidation(TowerApi.SavedAtHeader, "2026-12-03T10:00:00.000Z");
                return response;
            }
        }

        sealed class Rig : IDisposable
        {
            public readonly string Root = Path.Combine(Path.GetTempPath(), "tm-host-saves-" + Guid.NewGuid().ToString("N"));
            public readonly SaveServer Server = new SaveServer();
            public readonly FakeMillisClock Clock = new FakeMillisClock();
            public readonly TestLog Log = new TestLog();
            public readonly TowerApi Api;

            public Rig()
            {
                Api = new TowerApi(new HttpClient(Server), new Uri("http://localhost:4101")) { Token = "session" };
            }

            public SaveCoordinator Saves(string token) =>
                new SaveCoordinator(new SaveScheduler(Clock), Api, new LocalSaveStore(Path.Combine(Root, token)), true, Log) { PlayToken = token };

            /// <summary>A session of its own: its own API (bearer), user folder and play token.</summary>
            public SaveCoordinator Session(string bearer, string folder, string? token) =>
                new SaveCoordinator(new SaveScheduler(Clock), Api.WithToken(bearer), new LocalSaveStore(Path.Combine(Root, folder)), true, Log) { PlayToken = token };

            public SimHost Host(SaveCoordinator? saves, int initialSpeed = 0) =>
                new SimHost(new SimHostOptions { Ticks = new FakeTicks(), Log = Log, InitialSpeed = initialSpeed, Saves = saves });

            public void Dispose()
            {
                if (Directory.Exists(Root)) Directory.Delete(Root, true);
            }
        }

        static TowerSource TowerWithLobby()
        {
            var state = EngineApi.NewTower(1);
            var lobby = new QueuedCommand { Id = "lobby", Command = new BuildLobbyCommand { Level = 1, X0 = 10, X1 = 40, Height = 1 } };
            Assert.IsTrue(EngineApi.Step(state, new[] { lobby }, 0).Results[0].Ok);
            return TowerSource.FromJson(EngineApi.SerializeState(state));
        }

        [Test]
        public void ShutdownRunsTheQuitSaveOnce()
        {
            using var rig = new Rig();
            using var host = rig.Host(rig.Saves("play-1"));
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            host.Shutdown(TimeSpan.FromSeconds(5));
            var second = Stopwatch.StartNew();
            host.Shutdown(TimeSpan.FromSeconds(5));
            second.Stop();

            HostReader.Until(() => !host.IsThreadAlive, "the simulation thread to end");
            CollectionAssert.AreEqual(new[] { "play-1" }, rig.Server.Tokens, "one quit upload");
            Assert.Less(second.Elapsed.TotalMilliseconds, 100, "the second Shutdown returns at once");
            CollectionAssert.IsEmpty(rig.Log.Errors);
        }

        [Test]
        public void FrozenHostIgnoresSetSpeed()
        {
            using var rig = new Rig();
            using var host = rig.Host(null, initialSpeed: 1);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            Assert.IsFalse(host.Frozen);

            host.SetSpeed(0);
            host.Freeze();
            host.SetSpeed(5);
            reader.WaitFor(frame => frame.Speed == 0);
            // Requests run in order: once a later answer is in, the SetSpeed(5) has been seen.
            var answered = new ConcurrentQueue<string>();
            host.Ask(new HashQuery(), answered.Enqueue);
            HostReader.Until(() => !answered.IsEmpty, "the hash");

            Assert.IsTrue(host.Frozen);
            Assert.AreEqual(0, host.Speed);
            Assert.AreEqual(0, reader.WaitFor(_ => true).Speed);
        }

        [Test]
        public void AcceptedCommandSavesAfterFiveSecondsAndTheFrameShowsSaved()
        {
            using var rig = new Rig();
            using var host = rig.Host(rig.Saves("play-1"));
            using var reader = new HostReader(host);
            host.Start(TowerWithLobby());
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            Assert.AreEqual(SaveStatus.Idle, reader.WaitFor(_ => true).Save);

            var results = new ConcurrentQueue<CommandResult>();
            host.Submit(new BuildFloorCommand { Level = 2, X0 = 10, X1 = 40 }, results.Enqueue);
            HostReader.Until(() => !results.IsEmpty, "the command result");
            Assert.IsTrue(results.Single().Ok, results.Single().Error);
            rig.Clock.NowMs = 4999;
            Thread.Sleep(100);
            Assert.AreEqual(0, rig.Server.Tokens.Length, "not before 5 s");

            rig.Clock.NowMs = 5000;
            reader.WaitFor(frame => frame.Save == SaveStatus.Saved);
            CollectionAssert.AreEqual(new[] { "play-1" }, rig.Server.Tokens);
        }

        [Test]
        public void ReplaceWithNewSavesUsesTheNewSession()
        {
            using var rig = new Rig();
            var first = rig.Saves("play-1");
            using var host = rig.Host(first);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            var epoch = host.Replace(TowerSource.New(2), rig.Saves("play-2"));
            Assert.AreEqual(1, epoch);
            reader.WaitFor(frame => frame.TowerEpoch == 1 && frame.Phase == HostPhase.Running);
            var ended = new ConcurrentQueue<SaveStatus>();
            host.SaveNow(ended.Enqueue);
            HostReader.Until(() => !ended.IsEmpty, "the save");

            Assert.AreEqual(SaveStatus.Saved, ended.Single());
            CollectionAssert.AreEqual(new[] { "play-2" }, rig.Server.Tokens);
            Assert.AreEqual(SaveStatus.Stopped, first.Status, "the old session stopped");
        }

        [Test]
        public void LoginAsAnotherUserWhileAnUploadIsInFlightKeepsTheSessionsApart()
        {
            using var rig = new Rig();
            var releaseA = new TaskCompletionSource<HttpResponseMessage>();
            rig.Server.Answer = token => token == "play-a" ? releaseA.Task : Task.FromResult(SaveServer.Saved());
            var a = rig.Session("bearer-a", "user-a", "play-a");
            var staleA = 0;
            a.Stale += () => Interlocked.Increment(ref staleA);
            using var host = rig.Host(a);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            host.SaveNow();
            HostReader.Until(() => rig.Server.Tokens.Length == 1, "A's upload in flight");

            var b = rig.Session("bearer-b", "user-b", "play-b");
            var epoch = host.Replace(TowerSource.New(2), b);
            reader.WaitFor(frame => frame.TowerEpoch == epoch && frame.Phase == HostPhase.Running);
            // A's upload ends after B went live, refused as stale.
            releaseA.SetResult(new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = new StringContent("{\"error\":\"x\",\"code\":\"staleToken\"}", System.Text.Encoding.UTF8, "application/json"),
            });
            var ended = new ConcurrentQueue<SaveStatus>();
            host.SaveNow(ended.Enqueue);
            HostReader.Until(() => !ended.IsEmpty, "B's save");
            Thread.Sleep(100);

            Assert.AreEqual(SaveStatus.Saved, ended.Single());
            CollectionAssert.AreEqual(new[] { "play-a", "play-b" }, rig.Server.Tokens);
            CollectionAssert.AreEqual(new[] { "bearer-a", "bearer-b" }, rig.Server.Bearers);
            Assert.AreEqual(0, staleA, "A's late outcome raises nothing");
            Assert.AreEqual(SaveStatus.Saved, reader.WaitFor(frame => frame.Save == SaveStatus.Saved).Save, "the frame shows B's status");
            Assert.AreEqual(EngineApi.HashState(EngineApi.NewTower(1)), EngineApi.HashState(EngineApi.FromGzip(File.ReadAllBytes(Path.Combine(rig.Root, "user-a", "latest.tmsave")))), "A's folder has A's tower");
            Assert.AreEqual(EngineApi.HashState(EngineApi.NewTower(2)), EngineApi.HashState(EngineApi.FromGzip(File.ReadAllBytes(Path.Combine(rig.Root, "user-b", "latest.tmsave")))), "B's folder has B's tower");
        }

        [Test]
        public void PlayTwiceOnlyTheNewestSessionChangesTheFrame()
        {
            using var rig = new Rig();
            var releaseFirst = new TaskCompletionSource<HttpResponseMessage>();
            rig.Server.Answer = token => token == "play-1" ? releaseFirst.Task : Task.FromResult(SaveServer.Saved());
            var first = rig.Session("bearer", "user", "play-1");
            using var host = rig.Host(first);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            host.SaveNow();
            HostReader.Until(() => rig.Server.Tokens.Length == 1, "the first session's upload in flight");

            var second = rig.Session("bearer", "user", "play-2");
            var third = rig.Session("bearer", "user", "play-3");
            host.Replace(TowerSource.New(1), second);
            var epoch = host.Replace(TowerSource.New(1), third);
            reader.WaitFor(frame => frame.TowerEpoch == epoch && frame.Phase == HostPhase.Running);
            releaseFirst.SetResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            Thread.Sleep(200);

            var seen = reader.WaitFor(_ => true);
            Assert.AreEqual(SaveStatus.Idle, seen.Save, "the newest session's status, not LoggedOut from the first");
            Assert.AreEqual(SaveStatus.Stopped, first.Status);
            Assert.AreEqual(SaveStatus.Stopped, second.Status);
            var ended = new ConcurrentQueue<SaveStatus>();
            host.SaveNow(ended.Enqueue);
            HostReader.Until(() => !ended.IsEmpty, "the newest save");
            Assert.AreEqual(SaveStatus.Saved, ended.Single());
            CollectionAssert.AreEqual(new[] { "play-1", "play-3" }, rig.Server.Tokens);
        }

        [Test]
        public void FreezeAlsoStopsTheClock()
        {
            using var rig = new Rig();
            using var host = rig.Host(null, initialSpeed: 3);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            host.Freeze();
            host.SetSpeed(4);
            var answered = new ConcurrentQueue<string>();
            host.Ask(new HashQuery(), answered.Enqueue);
            HostReader.Until(() => !answered.IsEmpty, "the hash");

            Assert.IsTrue(host.Frozen);
            Assert.AreEqual(0, host.Speed);
            Assert.AreEqual(0, reader.WaitFor(frame => frame.Speed == 0).Speed);
        }

        [Test]
        public void ServerWonReplaceSavesWithTheWonToken()
        {
            using var rig = new Rig();
            var saves = rig.Session("bearer", "user", null);
            saves.Reconnect = (meta, ct) => Task.FromResult<ReconnectOutcome>(new ReconnectOutcome.ServerWins(
                TowerSource.New(5), "play-won", Path.Combine(rig.Root, "user", "conflict-1.tmsave"), DateTimeOffset.Parse("2026-12-03T11:00:00Z", System.Globalization.CultureInfo.InvariantCulture)));
            saves.GoOffline(new LocalSaveMeta { Step = 0 });
            using var host = rig.Host(saves);
            saves.ServerWon += (source, path) => host.Replace(source);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            Assert.AreEqual(SaveStatus.Offline, reader.WaitFor(_ => true).Save);

            rig.Clock.NowMs = 5000;
            reader.WaitFor(frame => frame.TowerEpoch == 1 && frame.Phase == HostPhase.Running);
            var ended = new ConcurrentQueue<SaveStatus>();
            host.SaveNow(ended.Enqueue);
            HostReader.Until(() => !ended.IsEmpty, "the save");

            Assert.AreEqual(SaveStatus.Saved, ended.Single());
            CollectionAssert.AreEqual(new[] { "play-won" }, rig.Server.Tokens);
            Assert.AreEqual(SaveStatus.Saved, reader.WaitFor(frame => frame.Save == SaveStatus.Saved).Save);
        }

        [Test]
        public void SaveNowOnALocalOnlyTowerAnswersLocalOnly()
        {
            using var rig = new Rig();
            using var host = rig.Host(rig.Saves("play-1"));
            using var reader = new HostReader(host);
            var source = TowerSource.New(1);
            source.LocalOnly = true;
            host.Start(source);
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            var ended = new ConcurrentQueue<SaveStatus>();
            host.SaveNow(ended.Enqueue);
            HostReader.Until(() => !ended.IsEmpty, "the answer");

            Assert.AreEqual(SaveStatus.LocalOnly, ended.Single());
            Assert.AreEqual(0, rig.Server.Tokens.Length);
        }

        static HttpResponseMessage StaleToken() => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("{\"error\":\"x\",\"code\":\"staleToken\"}", System.Text.Encoding.UTF8, "application/json"),
        };

        [Test]
        public void N2StaleHandlerCannotFreezeTheTowerOfANewerReplace()
        {
            using var rig = new Rig();
            rig.Server.Answer = token => Task.FromResult(token == "play-a" ? StaleToken() : SaveServer.Saved());
            var a = rig.Session("bearer", "user", "play-a");
            var b = rig.Session("bearer", "user", "play-b");
            using var host = rig.Host(a, initialSpeed: 1);
            a.Stale += () =>
            {
                // The window of N2: a start goes live after the handler decided to act and before it acts.
                host.Replace(TowerSource.New(2), b);
                host.FreezeFor(a);
            };
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            host.SaveNow();
            reader.WaitFor(frame => frame.TowerEpoch == 1 && frame.Phase == HostPhase.Running);
            // Requests run in order: once a later answer is in, anything the handler queued has run.
            var answered = new ConcurrentQueue<string>();
            host.Ask(new HashQuery(), answered.Enqueue);
            HostReader.Until(() => !answered.IsEmpty, "the hash");

            Assert.IsFalse(host.Frozen, "the new tower is not frozen by the old session's Stale");
            Assert.AreEqual(1, host.Speed, "the new tower keeps its speed");
        }

        /// <summary>
        /// Review M3: a new tower whose reset worked but whose start then failed leaves the old tower
        /// running with its ended session. Its quit save must not write the old tower back as the
        /// local copy: never uploaded, it is based on no server save, as the reset server is, so the
        /// next start would load it as the new tower.
        /// </summary>
        [Test]
        public void M3RetiredSessionDoesNotWriteTheOldTowerBackOnQuit()
        {
            using var rig = new Rig();
            var saves = rig.Session("session-7", "7", "play-1");
            var local = new LocalSaveStore(Path.Combine(rig.Root, "7"));
            using var host = rig.Host(saves);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            // As AccountFlow.NewTowerAsync: stop saving, reset (on the server), retire and wait, delete the local copy.
            host.StopSaving();
            var retired = host.RetireSavesAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
            HostReader.Until(() => retired.IsCompleted, "the retire");
            local.Delete();
            // The start failed (no Replace): the old tower plays on until the game quits.
            host.Shutdown(TimeSpan.FromSeconds(5));
            HostReader.Until(() => !host.IsThreadAlive, "the simulation thread to end");

            Assert.IsFalse(local.HasSave, "the quit save wrote the old tower back over the deleted local copy");
        }

        /// <summary>
        /// A retire asked for before any tower was launched ends at once and is not queued for the
        /// next tower's coordinator, which saves as usual.
        /// </summary>
        [Test]
        public void RetireBeforeStartEndsAtOnceAndLeavesTheNextSessionSaving()
        {
            using var rig = new Rig();
            var saves = rig.Saves("play-1");
            using var host = rig.Host(null);
            using var reader = new HostReader(host);

            var retire = host.RetireSavesAsync(TimeSpan.FromSeconds(3), CancellationToken.None);
            Assert.IsTrue(SpinWait.SpinUntil(() => retire.IsCompleted, TimeSpan.FromSeconds(1)), "no tower: nothing to wait for");

            host.Start(TowerSource.New(1), saves);
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            var ended = new ConcurrentQueue<SaveStatus>();
            host.SaveNow(ended.Enqueue);
            HostReader.Until(() => !ended.IsEmpty, "the save");
            Assert.AreEqual(SaveStatus.Saved, ended.Single(), "the new session was not retired");
        }

        [Test]
        public void N3CannotPlayAfterPlaySendsTheSameUsersSessionOffline()
        {
            using var rig = new Rig();
            // After the new play the server refuses the old play token.
            rig.Server.Answer = token => Task.FromResult(token == "play-1" ? StaleToken() : SaveServer.Saved());
            var savedAt = DateTimeOffset.Parse("2026-12-03T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
            var saves = rig.Session("session-7", "7", "play-1");
            saves.ServerSavedAt = savedAt;
            var reconnects = new ConcurrentQueue<LocalSaveMeta>();
            saves.Reconnect = (meta, ct) =>
            {
                reconnects.Enqueue(meta.Copy());
                return Task.FromResult<ReconnectOutcome>(new ReconnectOutcome.UploadLocal("play-3"));
            };
            using var host = rig.Host(saves);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);

            // A new start of the same user: play gives a new token, then the download is refused.
            var handler = new FakeHttpHandler();
            handler.Json(HttpStatusCode.OK, "{\"token\":\"play-2\",\"seed\":1,\"save\":{\"schemaVersion\":1,\"savedAt\":\"2026-12-03T10:00:00.000Z\",\"bytes\":10}}")
                .Json(HttpStatusCode.BadRequest, "{\"error\":\"x\",\"code\":\"unsupportedSchema\"}");
            var sessions = new SessionStore(rig.Root, _ => null);
            Assert.IsTrue(sessions.Save(new Session("session-7", 7, "ann")));
            var flow = new StartFlow(new TowerApi(new HttpClient(handler), new Uri("http://localhost:4101")), sessions,
                user => new LocalSaveStore(Path.Combine(rig.Root, user.ToString(System.Globalization.CultureInfo.InvariantCulture))), rig.Clock, rig.Log);
            host.PauseSaves(() => { });
            var start = flow.StartAsync(CancellationToken.None);
            Assert.IsTrue(start.Wait(TimeSpan.FromSeconds(5)), "the start ended");
            var outcome = start.Result;
            Assert.IsInstanceOf<StartOutcome.CannotPlay>(outcome);

            // As TowerBootstrap.PlayAsync decides for a start that gave no tower.
            if (outcome.TokenIssued && outcome.UserId == 7) host.SendSavesOffline();
            else host.ResumeSaves();
            var ended = new ConcurrentQueue<SaveStatus>();
            host.SaveNow(ended.Enqueue);
            HostReader.Until(() => !ended.IsEmpty, "the old session's next save");

            Assert.AreEqual(SaveStatus.Offline, ended.Single(), "the old session's next save is local only, not refused as stale");
            rig.Clock.NowMs = 5000;
            reader.WaitFor(frame => frame.Save == SaveStatus.Saved);
            CollectionAssert.AreEqual(new[] { "play-3" }, rig.Server.Tokens, "the session uploads again with the token of its reconnect");
            Assert.AreEqual(savedAt, reconnects.First().BasedOnServerSavedAt, "the reconnect compares the save the session follows");
        }

        [Test]
        public void N4UploadInFlightKeepsPauseSavesWaiting()
        {
            using var rig = new Rig();
            var release = new TaskCompletionSource<HttpResponseMessage>();
            rig.Server.Answer = token => release.Task;
            var saves = rig.Session("bearer", "user", "play-1");
            using var host = rig.Host(saves);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            host.SaveNow();
            HostReader.Until(() => rig.Server.Tokens.Length == 1, "the upload in flight");

            // What a start of the same user reads once the pause answered.
            var local = new LocalSaveStore(Path.Combine(rig.Root, "user"));
            var idle = new ConcurrentQueue<bool>();
            host.PauseSaves(() => idle.Enqueue(local.TryRead(out _, out var meta) && meta.Uploaded));
            Thread.Sleep(200);
            Assert.IsTrue(idle.IsEmpty, "the pause waits while the upload is in flight");

            release.SetResult(SaveServer.Saved());
            HostReader.Until(() => !idle.IsEmpty, "the pause answered");
            Assert.IsTrue(idle.Single(), "the local copy is marked uploaded before the start reads the folder");
        }

        [Test]
        public void N6PauseWaitsForTheCancelledReconnect()
        {
            using var rig = new Rig();
            var saves = rig.Session("bearer", "user", null);
            var started = new ManualResetEventSlim(false);
            var cancelled = new ManualResetEventSlim(false);
            var finish = new ManualResetEventSlim(false);
            var ended = 0;
            saves.Reconnect = async (meta, ct) =>
            {
                started.Set();
                try
                {
                    await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    cancelled.Set();
                }
                // Cancelled, it still has work in the folder before it ends (a rename after a download).
                finish.Wait(TimeSpan.FromSeconds(10));
                Interlocked.Exchange(ref ended, 1);
                return new ReconnectOutcome.Failed(ApiStatus.Unreachable);
            };
            saves.GoOffline(new LocalSaveMeta { Step = 0 });
            using var host = rig.Host(saves);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            rig.Clock.NowMs = 5000;
            Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(5)), "the reconnect started");

            var pause = host.PauseSavesAsync(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(5), CancellationToken.None);
            Assert.IsTrue(cancelled.Wait(TimeSpan.FromSeconds(5)), "the reconnect was cancelled once the wait passed");
            Thread.Sleep(100);
            Assert.IsFalse(pause.IsCompleted, "the pause waits for the cancelled reconnect to end");

            finish.Set();
            Assert.IsTrue(pause.Wait(TimeSpan.FromSeconds(5)), "the pause ended");
            Assert.IsTrue(pause.Result, "the session was idle when the pause ended");
            Assert.AreEqual(1, Volatile.Read(ref ended));
        }
    }
}

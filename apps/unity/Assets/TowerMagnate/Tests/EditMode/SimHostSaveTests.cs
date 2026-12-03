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
    }
}

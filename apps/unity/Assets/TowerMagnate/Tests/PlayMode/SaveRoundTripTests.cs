using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// A tower saved to the running server and started again through StartFlow comes back with the
    /// same hash. Needs the stack (pnpm stack up -d); ignored when the server does not answer.
    /// </summary>
    public sealed class SaveRoundTripTests
    {
        const string Password = "round-trip-1";
        static readonly TimeSpan ReachLimit = TimeSpan.FromSeconds(2);

        string root = "";
        HttpClient? http;
        SimHost? first;
        SimHost? second;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "tm-round-trip-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            http = new HttpClient();
        }

        [TearDown]
        public void TearDown()
        {
            first?.Dispose();
            second?.Dispose();
            first = second = null;
            http?.Dispose();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [UnityTest, Category("Server"), Timeout(180000)]
        public IEnumerator SavedTowerStartsAgainWithTheSameHash()
        {
            var server = ServerAddress.Resolve(Environment.GetEnvironmentVariable, Application.streamingAssetsPath, true)!;
            var api = new TowerApi(http!, server) { Timeout = ReachLimit };
            var probe = api.MeAsync(CancellationToken.None);
            yield return Until(() => probe.IsCompleted, ReachLimit.TotalSeconds + 1, "the server probe");
            if (probe.Result.Status == ApiStatus.Unreachable) Assert.Ignore("No server answers at " + server + "; start it with pnpm stack up -d");
            api.Timeout = TowerApi.DefaultTimeout;

            var ticks = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            var username = "unity_rt_" + ticks.Substring(ticks.Length - 11);
            var register = api.RegisterAsync(username, Password, CancellationToken.None);
            yield return Until(() => register.IsCompleted, 15, "register");
            Assert.AreEqual(ApiStatus.Ok, register.Result.Status, "register " + username);
            Debug.Log("SaveRoundTripTests: registered " + username);

            var log = new UnityLog();
            var sessions = new SessionStore(root, _ => null);
            Assert.IsTrue(sessions.Save(register.Result.Value!));
            var flow = new StartFlow(api, sessions, LocalFor, new FakeMillis(), log);

            // First run: a new tower, a lobby and a floor, speed 0, a save.
            var start = flow.StartAsync(CancellationToken.None);
            yield return Until(() => start.IsCompleted, 15, "the first start");
            var online = start.Result as StartOutcome.Online;
            Assert.IsNotNull(online, "online start, got " + start.Result.GetType().Name);
            Assert.IsNull(online!.ServerSavedAt, "a new tower");
            first = new SimHost(new SimHostOptions { Log = log, InitialSpeed = 1 });
            first.Start(online.Source, Saves(online));
            yield return UntilFrame(first, frame => frame.Phase == HostPhase.Running, "the first tower");

            CommandResultHolder? lobby = null;
            first.Submit(new TowerMagnate.Engine.Shared.BuildLobbyCommand { Level = 1, X0 = 10, X1 = 40, Height = 1 },
                r => lobby = new CommandResultHolder(r.Ok, r.Error, r.Step));
            yield return Until(() => { first.DrainResults(); return lobby != null; }, 10, "the lobby result");
            Assert.IsTrue(lobby!.Ok, "the lobby: " + lobby.Error);
            var floor = (ConsoleAction.Cmd)ConsoleParser.Parse("floor 2 10 40");
            CommandResultHolder? result = null;
            first.SubmitJson(floor.Json, r => result = new CommandResultHolder(r.Ok, r.Error, r.Step));
            yield return Until(() => { first.DrainResults(); return result != null; }, 10, "the floor result");
            Assert.IsTrue(result!.Ok, "floor 2 10 40: " + result.Error);
            var commandStep = result.Step;
            Debug.Log("SaveRoundTripTests: lobby at step " + lobby.Step + ", floor 2 10 40 at step " + commandStep);
            // Some steps at speed 1 after the commands, so the save holds them and more.
            yield return UntilFrame(first, frame => frame.Step >= commandStep + 12, "12 steps past the floor");
            first.SetSpeed(0);
            yield return UntilFrame(first, frame => frame.Speed == 0, "speed 0");

            SaveStatus? saved = null;
            first.SaveNow(status => saved = status);
            yield return Until(() => { first.DrainResults(); return saved != null; }, 20, "the save");
            Assert.AreEqual(SaveStatus.Saved, saved);

            string? before = null;
            first.Ask(new HashQuery(), hash => before = hash);
            yield return Until(() => { first.DrainResults(); return before != null; }, 10, "the first hash");
            first.Shutdown(SimHost.QuitSaveLimit);
            first.Dispose();
            first = null;

            // Second run: StartFlow again, at speed 0, from the server save.
            var restart = flow.StartAsync(CancellationToken.None);
            yield return Until(() => restart.IsCompleted, 15, "the second start");
            var again = restart.Result as StartOutcome.Online;
            Assert.IsNotNull(again, "online start, got " + restart.Result.GetType().Name);
            Assert.IsNotNull(again!.ServerSavedAt, "started from the server save");
            Assert.IsFalse(again.FromLocalCopy, "the local copy was uploaded");
            second = new SimHost(new SimHostOptions { Log = log, InitialSpeed = 0 });
            second.Start(again.Source, Saves(again));
            yield return UntilFrame(second, frame => frame.Phase == HostPhase.Running, "the second tower");

            string? after = null;
            second.Ask(new HashQuery(), hash => after = hash);
            yield return Until(() => { second.DrainResults(); return after != null; }, 10, "the second hash");
            double? step = null;
            second.Ask(new StepQuery(), answer => step = answer);
            yield return Until(() => { second.DrainResults(); return step != null; }, 10, "the step");
            Debug.Log("SaveRoundTripTests: step " + step + ", hash " + before + " then " + after);
            Assert.Greater(step!.Value, commandStep, "the save is past the accepted floor");
            Assert.AreEqual(before, after);
        }

        sealed class CommandResultHolder
        {
            public readonly bool Ok;
            public readonly string? Error;
            public readonly double Step;

            public CommandResultHolder(bool ok, string? error, double step)
            {
                Ok = ok;
                Error = error;
                Step = step;
            }
        }

        sealed class StepQuery : SimQuery<double>
        {
            internal override double Run(TowerMagnate.Engine.Shared.TowerState state) => state.Step;
        }

        sealed class FakeMillis : IMillisClock
        {
            public double NowMs => 0;
        }

        LocalSaveStore LocalFor(long userId) => new LocalSaveStore(Path.Combine(root, "towers", userId.ToString(CultureInfo.InvariantCulture)));

        static SaveCoordinator Saves(StartOutcome.Online online) =>
            new SaveCoordinator(new SaveScheduler(new FakeMillis()), online.Session!.Api, online.Session.Local, true, new UnityLog())
            {
                PlayToken = online.PlayToken,
                ServerSavedAt = online.ServerSavedAt,
            };

        static IEnumerator UntilFrame(SimHost host, Func<RenderFrame, bool> condition, string what)
        {
            var met = false;
            yield return Until(() =>
            {
                if (host.TryTakeFrame(out var frame) && condition(frame)) met = true;
                host.DrainResults();
                return met;
            }, 30, what);
        }

        static IEnumerator Until(Func<bool> condition, double seconds, string what)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out after " + seconds.ToString("0.#", CultureInfo.InvariantCulture) + " s waiting for " + what);
                yield return null;
            }
        }
    }
}

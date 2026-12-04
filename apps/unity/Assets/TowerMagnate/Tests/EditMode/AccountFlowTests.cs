using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class AccountFlowTests
    {
        static readonly Uri Server = new Uri("http://localhost:4101");

        /// <summary>The host as AccountFlow sees it: records each call in order.</summary>
        sealed class FakeHost : IAccountHost
        {
            readonly object gate = new object();
            readonly List<string> calls = new List<string>();
            readonly Func<long, LocalSaveStore> localFor;

            public FakeHost(TowerApi? api, SessionStore sessions, Func<long, LocalSaveStore> localFor)
            {
                Api = api;
                Sessions = sessions;
                this.localFor = localFor;
            }

            public TowerApi? Api { get; set; }
            public SessionStore Sessions { get; }
            public long UserId { get; set; }
            public bool TowerRunning { get; set; } = true;
            public int Speed { get; set; } = 1;

            /// <summary>The epoch PlayAsync answers; -1 is a start that launched no tower.</summary>
            public int PlayEpoch = 1;

            /// <summary>What SaveNow does with its callback; by default the save ends at once.</summary>
            public Action<Action<SaveStatus>> OnSaveNow = done => done(SaveStatus.Saved);

            /// <summary>When set, PlayAsync waits for it.</summary>
            public Task? PlayGate;

            /// <summary>Whether the local copy of UserId was on disk when PlayAsync ran.</summary>
            public bool? LocalCopyAtPlay;

            public string[] Calls
            {
                get { lock (gate) return calls.ToArray(); }
            }

            void Note(string call)
            {
                lock (gate) calls.Add(call);
            }

            public async Task<(StartOutcome Outcome, int Epoch)> PlayAsync()
            {
                Note("play");
                LocalCopyAtPlay = localFor(UserId).HasSave;
                if (PlayGate != null) await PlayGate.ConfigureAwait(false);
                if (PlayEpoch < 0) return (new StartOutcome.CannotPlay(CannotPlayReason.PlayRefused, ApiStatus.ServerError), -1);
                return (new StartOutcome.Online(TowerSource.New(1), "play-1", null), PlayEpoch);
            }

            public void EndSession() => Note("endSession");
            public void SetSpeed(int speed)
            {
                Speed = speed;
                Note("speed " + speed.ToString(CultureInfo.InvariantCulture));
            }

            /// <summary>When true, the retire wait throws as it does when the game quits.</summary>
            public bool RetireCancelled;

            public Task RetireSavesAsync()
            {
                Note("retireSaves");
                if (RetireCancelled) return Task.FromCanceled(new CancellationToken(true));
                return Task.CompletedTask;
            }

            public void SaveNow(Action<SaveStatus> done)
            {
                Note("saveNow");
                OnSaveNow(done);
            }

            public void StopSaving() => Note("stopSaving");
            public LocalSaveStore LocalFor(long userId) => localFor(userId);
        }

        sealed class Rig : IDisposable
        {
            public readonly string Root = Path.Combine(Path.GetTempPath(), "tm-account-flow-" + Guid.NewGuid().ToString("N"));
            public readonly FakeHttpHandler Handler = new FakeHttpHandler();
            public readonly TestLog Log = new TestLog();
            public readonly SessionStore Sessions;
            public readonly TowerApi Api;
            public readonly FakeHost Host;
            public readonly AccountFlow Flow;

            public Rig(bool withServer = true)
            {
                Directory.CreateDirectory(Root);
                Sessions = new SessionStore(Root, _ => null);
                Api = new TowerApi(new HttpClient(Handler), Server);
                Host = new FakeHost(withServer ? Api : null, Sessions, LocalFor);
                Flow = new AccountFlow(Host, token => Api.WithToken(token), Log);
            }

            public LocalSaveStore LocalFor(long userId) => new LocalSaveStore(Path.Combine(Root, "towers", userId.ToString(CultureInfo.InvariantCulture)));

            public void LoggedIn(long userId = 7)
            {
                Assert.IsTrue(Sessions.Save(new Session("session-1", userId, "ann", false)));
                Host.UserId = userId;
            }

            public void WriteLocalCopy(long userId) =>
                LocalFor(userId).Write(new byte[] { 1, 2, 3 }, new LocalSaveMeta { Step = 12, Uploaded = false });

            public void Dispose()
            {
                if (Directory.Exists(Root)) Directory.Delete(Root, true);
            }
        }

        SynchronizationContext? previousContext;

        [SetUp]
        public void SetUp()
        {
            // The flow's awaits come back on the caller's context; the editor's would wait for an editor update.
            previousContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
        }

        [TearDown]
        public void TearDown() => SynchronizationContext.SetSynchronizationContext(previousContext);

        static T Run<T>(Task<T> task)
        {
            Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(5)), "the call did not finish");
            return task.Result;
        }

        static void Run(Task task) => Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(5)), "the call did not finish");

        static string SignedIn(long id, string name, bool? developer = null) =>
            "{\"user\":{\"id\":" + id.ToString(CultureInfo.InvariantCulture) + ",\"username\":\"" + name + "\""
            + (developer == null ? "" : ",\"developer\":" + (developer.Value ? "true" : "false")) + "},\"token\":\"tok-" + name + "\"}";

        [Test]
        public void LoginSavesTheSessionWithTheDeveloperFlagAndPlays()
        {
            using var rig = new Rig();
            rig.Handler.Json(HttpStatusCode.OK, SignedIn(42, "ana", developer: true));

            var result = Run(rig.Flow.LoginAsync("ana", "secreto123"));

            Assert.IsTrue(result.Ok, result.ErrorKey);
            Assert.IsNull(result.ErrorKey);
            var stored = rig.Sessions.Load()!;
            Assert.AreEqual("tok-ana", stored.Token);
            Assert.AreEqual(42L, stored.UserId);
            Assert.AreEqual("ana", stored.Username);
            Assert.IsTrue(stored.Developer);
            Assert.AreEqual("/api/auth/login", rig.Handler.Last.Uri!.AbsolutePath);
            Assert.AreEqual("token", rig.Handler.Last.Headers[TowerApi.SessionModeHeader]);
            CollectionAssert.AreEqual(new[] { "play" }, rig.Host.Calls);
            Assert.IsInstanceOf<StartOutcome.Online>(result.Outcome);
            Assert.AreEqual(1, result.Epoch);
            Assert.IsFalse(rig.Flow.Running);
        }

        [Test]
        public void RegisterSavesAndPlays()
        {
            using var rig = new Rig();
            rig.Handler.Json(HttpStatusCode.Created, SignedIn(5, "bo"));

            var result = Run(rig.Flow.RegisterAsync("bo", "secreto123"));

            Assert.IsTrue(result.Ok, result.ErrorKey);
            var stored = rig.Sessions.Load()!;
            Assert.AreEqual("tok-bo", stored.Token);
            Assert.AreEqual(5L, stored.UserId);
            Assert.IsFalse(stored.Developer, "no developer field reads false");
            Assert.AreEqual("/api/auth/register", rig.Handler.Last.Uri!.AbsolutePath);
            CollectionAssert.AreEqual(new[] { "play" }, rig.Host.Calls);
        }

        [Test]
        public void WrongCredentialsMapToTheirKey()
        {
            using var rig = new Rig();
            rig.Handler.Json(HttpStatusCode.Unauthorized, "{\"error\":\"x\"}");

            var result = Run(rig.Flow.LoginAsync("ana", "nope"));

            Assert.IsFalse(result.Ok);
            Assert.AreEqual(StringKeys.AuthWrongCredentials, result.ErrorKey);
            Assert.IsNull(result.Field, "a server message without a field");
            Assert.IsNull(rig.Sessions.Load());
            CollectionAssert.IsEmpty(rig.Host.Calls, "no play");
        }

        [Test]
        public void UsernameTakenMapsToItsKey()
        {
            using var rig = new Rig();
            rig.Handler.Json(HttpStatusCode.Conflict, "{\"error\":\"x\"}");

            var result = Run(rig.Flow.RegisterAsync("ana", "secreto123"));

            Assert.IsFalse(result.Ok);
            Assert.AreEqual(StringKeys.AuthUsernameTaken, result.ErrorKey);
            Assert.AreEqual(AuthValidation.UserField, result.Field);
            CollectionAssert.IsEmpty(rig.Host.Calls);
        }

        [Test]
        public void RateLimitedMapsToItsKey()
        {
            using var rig = new Rig();
            rig.Handler.Json((HttpStatusCode)429, "{\"error\":\"x\"}").Json((HttpStatusCode)429, "{\"error\":\"x\"}");

            Assert.AreEqual(StringKeys.AuthRateLimited, Run(rig.Flow.LoginAsync("ana", "secreto123")).ErrorKey);
            Assert.AreEqual(StringKeys.AuthRateLimited, Run(rig.Flow.RegisterAsync("ana", "secreto123")).ErrorKey);
        }

        [Test]
        public void NetworkErrorMapsToItsKey()
        {
            using var rig = new Rig();
            rig.Handler.Fail(new HttpRequestException("connection refused")).Status(HttpStatusCode.InternalServerError);

            var unreachable = Run(rig.Flow.LoginAsync("ana", "secreto123"));
            var serverError = Run(rig.Flow.RegisterAsync("ana", "secreto123"));

            Assert.AreEqual(StringKeys.AuthNetworkError, unreachable.ErrorKey);
            Assert.IsNull(unreachable.Field);
            Assert.AreEqual(StringKeys.AuthNetworkError, serverError.ErrorKey);
            CollectionAssert.IsEmpty(rig.Host.Calls);
        }

        [Test]
        public void NoServerGivesNoServerKey()
        {
            using var rig = new Rig(withServer: false);

            var login = Run(rig.Flow.LoginAsync("ana", "secreto123"));
            var register = Run(rig.Flow.RegisterAsync("ana", "secreto123"));

            Assert.AreEqual(StringKeys.AuthNoServer, login.ErrorKey);
            Assert.AreEqual(StringKeys.AuthNoServer, register.ErrorKey);
            Assert.IsFalse(login.Ok);
            Assert.AreEqual(0, rig.Handler.Requests.Count);
            CollectionAssert.IsEmpty(rig.Host.Calls);
        }

        [Test]
        public void SecondSubmitWhileRunningIsIgnored()
        {
            using var rig = new Rig();
            var release = new TaskCompletionSource<bool>();
            rig.Host.PlayGate = release.Task;
            rig.Handler.Json(HttpStatusCode.OK, SignedIn(42, "ana"));

            var first = rig.Flow.LoginAsync("ana", "secreto123");
            Assert.IsTrue(SpinWait.SpinUntil(() => rig.Host.Calls.Length == 1, TimeSpan.FromSeconds(5)), "the first login reached play");
            Assert.IsTrue(rig.Flow.Running);

            var again = rig.Flow.LoginAsync("ana", "secreto123");
            var register = rig.Flow.RegisterAsync("bo", "secreto123");
            var play = rig.Flow.PlayAsync();
            var newTower = rig.Flow.NewTowerAsync();
            var logout = rig.Flow.LogoutAsync();
            Assert.IsTrue(again.IsCompleted && register.IsCompleted && play.IsCompleted && newTower.IsCompleted && logout.IsCompleted,
                "each returns at once");
            foreach (var ignored in new[] { again.Result, register.Result, play.Result })
            {
                Assert.IsFalse(ignored.Ok);
                Assert.IsNull(ignored.ErrorKey);
                Assert.IsNull(ignored.Field);
            }
            Assert.IsFalse(newTower.Result);
            Assert.IsTrue(logout.Result.Ignored);
            Assert.AreEqual(1, rig.Handler.Requests.Count, "only the first login reached the server");

            release.SetResult(true);
            Assert.IsTrue(Run(first).Ok);
            Assert.IsFalse(rig.Flow.Running);
            CollectionAssert.AreEqual(new[] { "play" }, rig.Host.Calls);
        }

        [Test]
        public void LogoutWithTheServerDownStillClearsTheSession()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Handler.Fail(new HttpRequestException("connection refused"));

            var result = Run(rig.Flow.LogoutAsync());

            Assert.IsFalse(result.Ignored);
            Assert.IsTrue(result.Cleared);
            Assert.AreEqual(ApiStatus.Unreachable, result.ServerStatus);
            Assert.IsNull(rig.Sessions.Load());
            CollectionAssert.AreEqual(new[] { "speed 0", "saveNow", "endSession" }, rig.Host.Calls);
            Assert.AreEqual("/api/auth/logout", rig.Handler.Last.Uri!.AbsolutePath);
            Assert.AreEqual("Bearer session-1", rig.Handler.Last.Headers["Authorization"]);
            Assert.IsFalse(rig.Flow.Running);
        }

        [Test]
        public void LogoutWithoutAServerClearsTheSession()
        {
            using var rig = new Rig(withServer: false);
            rig.LoggedIn();

            var result = Run(rig.Flow.LogoutAsync());

            Assert.IsNull(result.ServerStatus, "no server call");
            Assert.IsTrue(result.Cleared);
            Assert.IsNull(rig.Sessions.Load());
            Assert.AreEqual(0, rig.Handler.Requests.Count);
            CollectionAssert.AreEqual(new[] { "speed 0", "saveNow", "endSession" }, rig.Host.Calls);
        }

        [Test]
        public void LogoutWaitsForTheSaveUpToFiveSeconds()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Handler.Status(HttpStatusCode.NoContent).Status(HttpStatusCode.NoContent);
            // The save never ends: the logout goes on when the wait does.
            rig.Host.OnSaveNow = _ => { };
            var waited = new List<TimeSpan>();
            var limit = new TaskCompletionSource<bool>();
            rig.Flow.Delay = span =>
            {
                lock (waited) waited.Add(span);
                return limit.Task;
            };

            var logout = rig.Flow.LogoutAsync();
            Thread.Sleep(100);
            Assert.IsFalse(logout.IsCompleted, "waits for the save");
            Assert.AreEqual(0, rig.Handler.Requests.Count, "the server logout comes after the save");
            Assert.IsNotNull(rig.Sessions.Load(), "the session is kept until then");
            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(5) }, waited);

            limit.SetResult(true);
            Assert.IsTrue(Run(logout).Cleared);
            Assert.AreEqual(ApiStatus.Ok, Run(logout).ServerStatus);
            CollectionAssert.AreEqual(new[] { "speed 0", "saveNow", "endSession" }, rig.Host.Calls);

            // A save that ends in time does not wait for the limit.
            rig.LoggedIn();
            Action<SaveStatus>? pending = null;
            rig.Host.OnSaveNow = done => pending = done;
            rig.Flow.Delay = _ => new TaskCompletionSource<bool>().Task;
            var second = rig.Flow.LogoutAsync();
            Assert.IsTrue(SpinWait.SpinUntil(() => pending != null, TimeSpan.FromSeconds(5)));
            Assert.IsFalse(second.IsCompleted);
            pending!(SaveStatus.Saved);
            Assert.IsTrue(Run(second).Cleared);
            Assert.IsNull(rig.Sessions.Load());
        }

        [Test]
        public void NewTowerDeletesTheLocalCopyBeforePlaying()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.WriteLocalCopy(7);
            Assert.IsTrue(rig.LocalFor(7).HasSave);
            rig.Handler.Json(HttpStatusCode.OK, "{\"seed\":9}");
            var notices = new List<ClientNotice>();
            rig.Flow.Notice += notices.Add;

            Assert.IsTrue(Run(rig.Flow.NewTowerAsync()));

            // Retired before the delete: the ended session's quit save cannot write the old tower back.
            CollectionAssert.AreEqual(new[] { "stopSaving", "retireSaves", "play" }, rig.Host.Calls);
            Assert.AreEqual(false, rig.Host.LocalCopyAtPlay, "the local copy was gone when the start ran");
            var reset = rig.Handler.Last;
            Assert.AreEqual(HttpMethod.Post, reset.Method);
            Assert.AreEqual("/api/v2/tower/reset", reset.Uri!.AbsolutePath);
            Assert.AreEqual("Bearer session-1", reset.Headers["Authorization"]);
            Assert.AreEqual("{\"confirm\":true}", System.Text.Encoding.UTF8.GetString(reset.Body));
            CollectionAssert.IsEmpty(notices);
            Assert.IsFalse(rig.Flow.Running);
        }

        [Test]
        public void NewTowerFailureResumesTheOldSession()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.WriteLocalCopy(7);
            rig.Handler.Status(HttpStatusCode.InternalServerError);
            var notices = new List<ClientNotice>();
            rig.Flow.Notice += notices.Add;

            Assert.IsFalse(Run(rig.Flow.NewTowerAsync()));

            // The old tower comes back through a new start, as the web starts a new play session.
            CollectionAssert.AreEqual(new[] { "stopSaving", "play" }, rig.Host.Calls);
            Assert.AreEqual(true, rig.Host.LocalCopyAtPlay, "the local copy is kept");
            Assert.AreEqual(ClientNoticeKind.NewTowerFailed, notices.Single().Kind);
            Assert.IsFalse(rig.Flow.Running);
        }

        [Test]
        public void LogoutWithNoTowerRunningEndsAtOnceAndLeavesTheSpeed()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Host.TowerRunning = false;
            rig.Handler.Status(HttpStatusCode.NoContent);
            // No tower: the host would never answer the save.
            rig.Host.OnSaveNow = _ => { };
            var waited = new List<TimeSpan>();
            rig.Flow.Delay = span =>
            {
                lock (waited) waited.Add(span);
                return new TaskCompletionSource<bool>().Task;
            };

            var result = Run(rig.Flow.LogoutAsync());

            Assert.IsTrue(result.Cleared);
            Assert.AreEqual(ApiStatus.Ok, result.ServerStatus);
            CollectionAssert.AreEqual(new[] { "endSession" }, rig.Host.Calls, "no speed and no save without a tower");
            CollectionAssert.IsEmpty(waited);
            Assert.AreEqual(1, rig.Host.Speed);
        }

        [Test]
        public void SignInAfterALogoutPlaysAtTheSpeedPickedBefore()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Host.Speed = 3;
            rig.Handler.Status(HttpStatusCode.NoContent).Json(HttpStatusCode.OK, SignedIn(42, "ana"));

            Run(rig.Flow.LogoutAsync());
            Assert.AreEqual(0, rig.Host.Speed, "the logout pauses");
            Assert.IsTrue(Run(rig.Flow.LoginAsync("ana", "secreto123")).Ok);

            CollectionAssert.AreEqual(new[] { "speed 0", "saveNow", "endSession", "play", "speed 3" }, rig.Host.Calls);
            Assert.AreEqual(3, rig.Host.Speed);
        }

        [Test]
        public void PausedLogoutResumesAtTheLastSpeedSeenOrOne()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Host.Speed = 0;
            rig.Handler.Status(HttpStatusCode.NoContent).Json(HttpStatusCode.OK, SignedIn(42, "ana"));

            Run(rig.Flow.LogoutAsync());
            Run(rig.Flow.LoginAsync("ana", "secreto123"));

            Assert.AreEqual(1, rig.Host.Speed, "paused before the logout: the default speed, as the web's first visit");
        }

        [Test]
        public void SignInWhoseStartLaunchedNoTowerLeavesTheSpeed()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Host.Speed = 2;
            rig.Host.PlayEpoch = -1;
            rig.Handler.Status(HttpStatusCode.NoContent).Json(HttpStatusCode.OK, SignedIn(42, "ana")).Json(HttpStatusCode.OK, SignedIn(42, "ana"));

            Run(rig.Flow.LogoutAsync());
            Run(rig.Flow.LoginAsync("ana", "secreto123"));
            Assert.AreEqual(0, rig.Host.Speed, "no tower started");

            // The next sign-in that launches a tower still resumes.
            rig.Host.PlayEpoch = 2;
            Run(rig.Flow.LoginAsync("ana", "secreto123"));
            Assert.AreEqual(2, rig.Host.Speed);
        }

        [Test]
        public void PlayAfterAFailedSignInResumesTheSpeedOnceOnly()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Host.Speed = 3;
            rig.Host.PlayEpoch = -1;
            rig.Handler.Status(HttpStatusCode.NoContent).Json(HttpStatusCode.OK, SignedIn(42, "ana")).Json(HttpStatusCode.OK, SignedIn(42, "ana"));

            Run(rig.Flow.LogoutAsync());
            Run(rig.Flow.LoginAsync("ana", "secreto123"));
            Assert.AreEqual(0, rig.Host.Speed, "the start failed: no tower");

            // Reintentar on the blocker.
            rig.Host.PlayEpoch = 1;
            Assert.IsTrue(Run(rig.Flow.PlayAsync()).Ok);
            Assert.AreEqual(3, rig.Host.Speed, "the retried start resumes the speed from before the logout");

            // The player picks another speed; a later sign-in does not override it.
            rig.Host.SetSpeed(2);
            var before = rig.Host.Calls.Length;
            Run(rig.Flow.LoginAsync("ana", "secreto123"));
            CollectionAssert.AreEqual(new[] { "play" }, rig.Host.Calls.Skip(before).ToArray());
            Assert.AreEqual(2, rig.Host.Speed);
        }

        [Test]
        public void NewTowerDeletesTheLocalCopyEvenWhenTheGameQuitsDuringTheRetire()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.WriteLocalCopy(7);
            rig.Host.RetireCancelled = true;
            rig.Handler.Json(HttpStatusCode.OK, "{\"seed\":9}");

            var task = rig.Flow.NewTowerAsync();
            Assert.IsTrue(SpinWait.SpinUntil(() => task.IsCompleted, TimeSpan.FromSeconds(5)), "the call finished");

            Assert.IsFalse(task.IsFaulted || task.IsCanceled, "no cancellation escapes: " + task.Exception);
            Assert.IsFalse(rig.LocalFor(7).HasSave, "the local copy was deleted anyway");
            Assert.IsFalse(rig.Flow.Running);
        }

        [Test]
        public void SignInWithoutALogoutLeavesTheSpeed()
        {
            using var rig = new Rig();
            rig.Host.Speed = 4;
            rig.Handler.Json(HttpStatusCode.OK, SignedIn(42, "ana"));

            Run(rig.Flow.LoginAsync("ana", "secreto123"));

            CollectionAssert.AreEqual(new[] { "play" }, rig.Host.Calls);
        }

        [Test]
        public void PlayRunsTheStart()
        {
            using var rig = new Rig();

            var result = Run(rig.Flow.PlayAsync());

            Assert.IsTrue(result.Ok);
            Assert.IsInstanceOf<StartOutcome.Online>(result.Outcome);
            Assert.AreEqual(1, result.Epoch);
            CollectionAssert.AreEqual(new[] { "play" }, rig.Host.Calls);
        }
    }
}

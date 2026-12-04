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
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class StartFlowTests
    {
        const string SavedAt = "2026-12-03T10:00:00.000Z";
        const string NewerSavedAt = "2026-12-03T11:30:00.000Z";
        static readonly Uri Server = new Uri("http://localhost:4101");
        static readonly CancellationToken None = CancellationToken.None;

        sealed class Rig : IDisposable
        {
            public readonly string Root = Path.Combine(Path.GetTempPath(), "tm-start-flow-" + Guid.NewGuid().ToString("N"));
            public readonly FakeHttpHandler Handler = new FakeHttpHandler();
            public readonly TestLog Log = new TestLog();
            public readonly Dictionary<string, string?> Env = new Dictionary<string, string?>();
            public readonly SessionStore Sessions;
            public readonly TowerApi Api;
            public readonly FakeMillisClock Clock = new FakeMillisClock();

            public Rig()
            {
                Directory.CreateDirectory(Root);
                Sessions = new SessionStore(Root, name => Env.TryGetValue(name, out var value) ? value : null);
                Api = new TowerApi(new HttpClient(Handler), Server);
            }

            public LocalSaveStore LocalFor(long userId) => new LocalSaveStore(Path.Combine(Root, "towers", userId.ToString(CultureInfo.InvariantCulture)));

            public StartFlow Flow(bool withServer = true) => new StartFlow(withServer ? Api : null, Sessions, LocalFor, Clock, Log);

            public void LoggedIn(long userId = 7) => Assert.IsTrue(Sessions.Save(new Session("session-1", userId, "ann")));

            public void Dispose()
            {
                if (Directory.Exists(Root)) Directory.Delete(Root, true);
            }
        }

        static T Run<T>(Task<T> task)
        {
            Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(5)), "the call did not finish");
            return task.Result;
        }

        static string Play(string token, uint seed, string? savedAt) =>
            "{\"token\":\"" + token + "\",\"seed\":" + seed + ",\"save\":"
            + (savedAt == null ? "null" : "{\"schemaVersion\":1,\"savedAt\":\"" + savedAt + "\",\"bytes\":10}") + "}";

        static DateTimeOffset Time(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);

        static string HashOf(TowerSource source) => EngineApi.HashState(source.Load());

        static byte[] SaveAtStep(uint seed, int steps)
        {
            var state = EngineApi.NewTower(seed);
            if (steps > 0) EngineApi.Step(state, Array.Empty<TowerMagnate.Engine.Shared.QueuedCommand>(), steps);
            return EngineApi.ToGzip(state);
        }

        [Test]
        public void FirstPlayWithoutSaveStartsANewTowerFromTheSeed()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            rig.Handler.Json(HttpStatusCode.OK, Play("play-1", 42, null));

            var outcome = Run(rig.Flow().StartAsync(None));

            var online = (StartOutcome.Online)outcome;
            Assert.AreEqual("play-1", online.PlayToken);
            Assert.IsNull(online.ServerSavedAt);
            Assert.IsFalse(online.Source.LocalOnly);
            Assert.AreEqual(EngineApi.HashState(EngineApi.NewTower(42)), HashOf(online.Source));
            Assert.AreEqual("/api/v2/tower/play", rig.Handler.Requests.Single().Uri!.AbsolutePath);
            Assert.AreEqual("Bearer session-1", rig.Handler.Last.Headers["Authorization"]);
        }

        [Test]
        public void PlayWithSaveLoadsIt()
        {
            using var rig = new Rig();
            rig.LoggedIn();
            var save = SaveAtStep(5, 30);
            rig.Handler.Json(HttpStatusCode.OK, Play("play-2", 5, SavedAt))
                .Bytes(HttpStatusCode.OK, save, (TowerApi.SchemaVersionHeader, "1"), (TowerApi.SavedAtHeader, SavedAt));

            var outcome = Run(rig.Flow().StartAsync(None));

            var online = (StartOutcome.Online)outcome;
            Assert.AreEqual("play-2", online.PlayToken);
            Assert.AreEqual(Time(SavedAt), online.ServerSavedAt);
            Assert.IsFalse(online.FromLocalCopy);
            Assert.AreEqual(EngineApi.HashState(EngineApi.FromGzip(save)), HashOf(online.Source));
            Assert.AreEqual(2, rig.Handler.Requests.Count);
        }

        [Test]
        public void NoSessionNeedsLogin()
        {
            using var rig = new Rig();

            var outcome = Run(rig.Flow().StartAsync(None));

            Assert.IsInstanceOf<StartOutcome.NeedsLogin>(outcome);
            Assert.AreEqual(0, rig.Handler.Requests.Count);
        }

        [Test]
        public void UnreachableWithLocalCopyPlaysOffline()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            var save = SaveAtStep(3, 12);
            rig.LocalFor(7).Write(save, new LocalSaveMeta { Step = 12, SavedLocalAt = Time(NewerSavedAt), BasedOnServerSavedAt = Time(SavedAt), Uploaded = false });
            rig.Handler.Fail(new HttpRequestException("connection refused"));

            var outcome = Run(rig.Flow().StartAsync(None));

            var offline = (StartOutcome.Offline)outcome;
            Assert.AreEqual(Time(SavedAt), offline.Meta.BasedOnServerSavedAt);
            Assert.AreEqual(12, offline.Meta.Step);
            Assert.IsFalse(offline.FromLocal.LocalOnly);
            Assert.AreEqual(EngineApi.HashState(EngineApi.FromGzip(save)), HashOf(offline.FromLocal));
        }

        [Test]
        public void UnreachableWithoutLocalCopyCannotPlay()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.Handler.Fail(new HttpRequestException("connection refused"));

            var outcome = Run(rig.Flow().StartAsync(None));

            var cannot = (StartOutcome.CannotPlay)outcome;
            Assert.AreEqual(CannotPlayReason.NoServerNoLocalCopy, cannot.Reason);
            Assert.AreEqual(ApiStatus.Unreachable, cannot.Status);
        }

        [Test]
        public void ReconnectWithMatchingSavedAtUploadsLocal()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.LocalFor(7).Write(SaveAtStep(3, 12), new LocalSaveMeta { Step = 12, BasedOnServerSavedAt = Time(SavedAt) });
            rig.Handler.Fail(new HttpRequestException("connection refused"));
            var flow = rig.Flow();
            var offline = (StartOutcome.Offline)Run(flow.StartAsync(None));
            rig.Handler.Json(HttpStatusCode.OK, Play("play-3", 3, SavedAt));

            var outcome = Run(flow.ReconnectAsync(offline.Meta, None));

            Assert.AreEqual("play-3", ((ReconnectOutcome.UploadLocal)outcome).PlayToken);
            Assert.AreEqual(2, rig.Handler.Requests.Count, "play only: no download");
            Assert.IsTrue(rig.LocalFor(7).TryRead(out _, out _), "the local copy stays");
        }

        [Test]
        public void NewerServerSaveWinsAndLocalCopyBecomesConflictFile()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            var local = SaveAtStep(3, 12);
            rig.LocalFor(7).Write(local, new LocalSaveMeta { Step = 12, BasedOnServerSavedAt = Time(SavedAt) });
            rig.Handler.Fail(new HttpRequestException("connection refused"));
            var flow = rig.Flow();
            var offline = (StartOutcome.Offline)Run(flow.StartAsync(None));
            var server = SaveAtStep(3, 40);
            rig.Handler.Json(HttpStatusCode.OK, Play("play-4", 3, NewerSavedAt))
                .Bytes(HttpStatusCode.OK, server, (TowerApi.SchemaVersionHeader, "1"), (TowerApi.SavedAtHeader, NewerSavedAt));

            var outcome = Run(flow.ReconnectAsync(offline.Meta, None));

            var wins = (ReconnectOutcome.ServerWins)outcome;
            Assert.AreEqual("play-4", wins.PlayToken);
            Assert.AreEqual(Time(NewerSavedAt), wins.ServerSavedAt);
            Assert.AreEqual(EngineApi.HashState(EngineApi.FromGzip(server)), HashOf(wins.FromServer));
            Assert.IsFalse(wins.FromServer.LocalOnly);
            StringAssert.StartsWith("conflict-", Path.GetFileName(wins.ConflictPath));
            Assert.IsTrue(File.Exists(wins.ConflictPath));
            CollectionAssert.AreEqual(local, File.ReadAllBytes(wins.ConflictPath), "the conflict file is the local copy");
            Assert.IsFalse(rig.LocalFor(7).TryRead(out _, out _), "latest.tmsave was renamed");
        }

        [Test]
        public void ReconnectWithNoServerSaveAndNoBaseUploadsLocal()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.LocalFor(7).Write(SaveAtStep(3, 12), new LocalSaveMeta { Step = 12, BasedOnServerSavedAt = null });
            rig.Handler.Fail(new HttpRequestException("connection refused"));
            var flow = rig.Flow();
            var offline = (StartOutcome.Offline)Run(flow.StartAsync(None));
            rig.Handler.Json(HttpStatusCode.OK, Play("play-5", 3, null));

            var outcome = Run(flow.ReconnectAsync(offline.Meta, None));

            Assert.AreEqual("play-5", ((ReconnectOutcome.UploadLocal)outcome).PlayToken);
        }

        [Test]
        public void ReconnectStillUnreachableFails()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.LocalFor(7).Write(SaveAtStep(3, 12), new LocalSaveMeta { Step = 12, BasedOnServerSavedAt = Time(SavedAt) });
            rig.Handler.Fail(new HttpRequestException("connection refused")).Fail(new HttpRequestException("connection refused"));
            var flow = rig.Flow();
            var offline = (StartOutcome.Offline)Run(flow.StartAsync(None));

            var outcome = Run(flow.ReconnectAsync(offline.Meta, None));

            Assert.AreEqual(ApiStatus.Unreachable, ((ReconnectOutcome.Failed)outcome).Status);
            Assert.IsTrue(rig.LocalFor(7).TryRead(out _, out _), "the local copy stays");
        }

        [Test]
        public void NoServerConfiguredNeedsLogin()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.LocalFor(7).Write(SaveAtStep(3, 12), new LocalSaveMeta { Step = 12 });

            var outcome = Run(rig.Flow(withServer: false).StartAsync(None));

            Assert.IsInstanceOf<StartOutcome.NeedsLogin>(outcome);
            Assert.AreEqual(0, rig.Handler.Requests.Count);
        }

        [Test]
        public void EnvTokenIsResolvedWithMe()
        {
            using var rig = new Rig();
            rig.Env[SessionStore.TokenVariable] = "env-token";
            rig.Handler.Json(HttpStatusCode.OK, "{\"user\":{\"id\":9,\"username\":\"bea\"}}")
                .Json(HttpStatusCode.OK, Play("play-6", 8, null));

            var outcome = Run(rig.Flow().StartAsync(None));

            Assert.AreEqual("play-6", ((StartOutcome.Online)outcome).PlayToken);
            Assert.AreEqual("/api/auth/me", rig.Handler.Requests[0].Uri!.AbsolutePath);
            Assert.AreEqual("Bearer env-token", rig.Handler.Requests[0].Headers["Authorization"]);
            var saved = new SessionStore(rig.Root, _ => null).Load();
            Assert.IsNotNull(saved, "the resolved session was saved");
            Assert.AreEqual("env-token", saved!.Token);
            Assert.AreEqual(9, saved.UserId);
            Assert.AreEqual("bea", saved.Username);
        }

        [Test]
        public void EnvTokenRefusedByMeNeedsLogin()
        {
            using var rig = new Rig();
            rig.Env[SessionStore.TokenVariable] = "env-token";
            rig.Handler.Status(HttpStatusCode.Unauthorized);

            Assert.IsInstanceOf<StartOutcome.NeedsLogin>(Run(rig.Flow().StartAsync(None)));
        }

        [Test]
        public void EnvTokenWithUnreachableServerCannotPlay()
        {
            using var rig = new Rig();
            rig.Env[SessionStore.TokenVariable] = "env-token";
            rig.Handler.Fail(new HttpRequestException("connection refused"));

            var cannot = (StartOutcome.CannotPlay)Run(rig.Flow().StartAsync(None));
            Assert.AreEqual(CannotPlayReason.NoUserForLocalCopy, cannot.Reason);
            Assert.AreEqual(ApiStatus.Unreachable, cannot.Status);
        }

        [Test]
        public void PlayRefusedForAnotherReasonCannotPlay()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.Handler.Json(HttpStatusCode.NotFound, "{\"error\":\"x\",\"code\":\"noTower\"}");

            var cannot = (StartOutcome.CannotPlay)Run(rig.Flow().StartAsync(None));
            Assert.AreEqual(CannotPlayReason.PlayRefused, cannot.Reason);
            Assert.AreEqual(ApiStatus.NoTower, cannot.Status);
            Assert.IsFalse(cannot.TokenIssued);
        }

        [Test]
        public void PlayRefusedNeedsLogin()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.Handler.Status(HttpStatusCode.Unauthorized);

            Assert.IsInstanceOf<StartOutcome.NeedsLogin>(Run(rig.Flow().StartAsync(None)));
        }

        [Test]
        public void UnuploadedLocalCopyOnTheServersLatestSaveIsPlayedOnline()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            var local = SaveAtStep(3, 50);
            rig.LocalFor(7).Write(local, new LocalSaveMeta { Step = 50, BasedOnServerSavedAt = Time(SavedAt), Uploaded = false });
            rig.Handler.Json(HttpStatusCode.OK, Play("play-7", 3, SavedAt));

            var online = (StartOutcome.Online)Run(rig.Flow().StartAsync(None));

            Assert.IsTrue(online.FromLocalCopy);
            Assert.AreEqual("play-7", online.PlayToken);
            Assert.AreEqual(Time(SavedAt), online.ServerSavedAt);
            Assert.AreEqual(EngineApi.HashState(EngineApi.FromGzip(local)), HashOf(online.Source));
            Assert.AreEqual(1, rig.Handler.Requests.Count, "no download");
        }

        [Test]
        public void SessionsKeepTheirOwnTokenUserAndLocalCopy()
        {
            using var rig = new Rig();
            Assert.IsTrue(rig.Sessions.Save(new Session("token-a", 7, "ann")));
            var localA = SaveAtStep(3, 12);
            rig.LocalFor(7).Write(localA, new LocalSaveMeta { Step = 12, BasedOnServerSavedAt = Time(SavedAt) });
            rig.Handler.Fail(new HttpRequestException("connection refused"));
            var flow = rig.Flow();
            var a = (StartOutcome.Offline)Run(flow.StartAsync(None));

            // User B logs in and starts while A's session still runs.
            Assert.IsTrue(rig.Sessions.Save(new Session("token-b", 8, "bob")));
            rig.Handler.Json(HttpStatusCode.OK, Play("play-b", 4, null));
            var b = (StartOutcome.Online)Run(flow.StartAsync(None));

            // A's reconnect after that: the server has a newer save of A's tower.
            var requestsBefore = rig.Handler.Requests.Count;
            rig.Handler.Json(HttpStatusCode.OK, Play("play-a2", 3, NewerSavedAt))
                .Bytes(HttpStatusCode.OK, SaveAtStep(3, 40), (TowerApi.SchemaVersionHeader, "1"), (TowerApi.SavedAtHeader, NewerSavedAt));
            var outcome = Run(a.Session!.ReconnectAsync(a.Meta, None));

            var wins = (ReconnectOutcome.ServerWins)outcome;
            foreach (var request in rig.Handler.Requests.Skip(requestsBefore)) Assert.AreEqual("Bearer token-a", request.Headers["Authorization"]);
            StringAssert.StartsWith(Path.GetFullPath(rig.LocalFor(7).Directory), Path.GetFullPath(wins.ConflictPath), "A's conflict file is in A's folder");
            Assert.IsFalse(Directory.Exists(rig.LocalFor(8).Directory) && Directory.GetFiles(rig.LocalFor(8).Directory).Length > 0, "nothing of A in B's folder");
            Assert.AreEqual("token-a", a.Session.Api.Token);
            Assert.AreEqual(7, a.Session.UserId);
            Assert.AreEqual("token-b", b.Session!.Api.Token);
            Assert.AreEqual(8, b.Session.UserId);
            Assert.IsNull(rig.Api.Token, "the shared API keeps no session token");
        }

        [Test]
        public void ServerWinsWithoutALocalCopyStillGivesAConflictPath()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.LocalFor(7).Write(SaveAtStep(3, 12), new LocalSaveMeta { Step = 12, BasedOnServerSavedAt = Time(SavedAt) });
            rig.Handler.Fail(new HttpRequestException("connection refused"));
            var flow = rig.Flow();
            var offline = (StartOutcome.Offline)Run(flow.StartAsync(None));
            rig.LocalFor(7).Delete();
            rig.Handler.Json(HttpStatusCode.OK, Play("play-9", 3, NewerSavedAt))
                .Bytes(HttpStatusCode.OK, SaveAtStep(3, 40), (TowerApi.SchemaVersionHeader, "1"), (TowerApi.SavedAtHeader, NewerSavedAt));

            var wins = (ReconnectOutcome.ServerWins)Run(flow.ReconnectAsync(offline.Meta, None));

            StringAssert.StartsWith("conflict-", Path.GetFileName(wins.ConflictPath));
            Assert.IsFalse(File.Exists(wins.ConflictPath), "the coordinator writes the live tower there");
        }

        [Test]
        public void UnuploadedLocalCopyThatLosesAtStartIsKeptAsConflict()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            var local = SaveAtStep(3, 50);
            rig.LocalFor(7).Write(local, new LocalSaveMeta { Step = 50, BasedOnServerSavedAt = Time(SavedAt), Uploaded = false });
            var server = SaveAtStep(3, 70);
            rig.Handler.Json(HttpStatusCode.OK, Play("play-10", 3, NewerSavedAt))
                .Bytes(HttpStatusCode.OK, server, (TowerApi.SchemaVersionHeader, "1"), (TowerApi.SavedAtHeader, NewerSavedAt));

            var online = (StartOutcome.Online)Run(rig.Flow().StartAsync(None));

            Assert.IsFalse(online.FromLocalCopy);
            Assert.AreEqual(EngineApi.HashState(EngineApi.FromGzip(server)), HashOf(online.Source));
            Assert.IsNotNull(online.ConflictPath, "the losing local copy was kept");
            CollectionAssert.AreEqual(local, File.ReadAllBytes(online.ConflictPath!));
            Assert.IsFalse(rig.LocalFor(7).TryRead(out _, out _), "latest.tmsave was renamed");
        }

        [Test]
        public void LocalCopyThatCannotBeKeptCannotPlay()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.LocalFor(7).Write(SaveAtStep(3, 50), new LocalSaveMeta { Step = 50, BasedOnServerSavedAt = Time(SavedAt), Uploaded = false });
            rig.Handler.Json(HttpStatusCode.OK, Play("play-13", 3, NewerSavedAt))
                .Bytes(HttpStatusCode.OK, SaveAtStep(3, 70), (TowerApi.SchemaVersionHeader, "1"), (TowerApi.SavedAtHeader, NewerSavedAt));

            StartOutcome outcome;
            // An open handle without delete sharing makes the rename to the conflict file fail.
            using (new FileStream(Path.Combine(rig.LocalFor(7).Directory, "latest.tmsave"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                outcome = Run(rig.Flow().StartAsync(None));
            }

            Assert.IsInstanceOf<StartOutcome.CannotPlay>(outcome);
            var cannot = (StartOutcome.CannotPlay)outcome;

            Assert.AreEqual(CannotPlayReason.ConflictNotKept, cannot.Reason);
            Assert.IsNull(cannot.Status);
            Assert.IsTrue(cannot.TokenIssued);
        }

        [Test]
        public void EnvTokenKeepsTheDeveloperFlagFromMe()
        {
            using var rig = new Rig();
            rig.Env[SessionStore.TokenVariable] = "env-token";
            rig.Handler.Json(HttpStatusCode.OK, "{\"user\":{\"id\":9,\"username\":\"bea\",\"developer\":true}}")
                .Json(HttpStatusCode.OK, Play("play-14", 8, null));

            Run(rig.Flow().StartAsync(None));

            Assert.IsTrue(new SessionStore(rig.Root, _ => null).Load()!.Developer);
        }

        [Test]
        public void EnvTokenDeveloperReachesTheStartedSession()
        {
            using var rig = new Rig();
            rig.Env[SessionStore.TokenVariable] = "env-token";
            rig.Handler.Json(HttpStatusCode.OK, "{\"user\":{\"id\":9,\"username\":\"bea\",\"developer\":true}}")
                .Json(HttpStatusCode.OK, Play("play-14", 8, null));

            var outcome = Run(rig.Flow().StartAsync(None));

            var online = (StartOutcome.Online)outcome;
            Assert.IsTrue(online.Session!.Developer, "the session the start hands out knows the developer flag from me");
            // The store still reads the env token without the flag; the UI must not read it from there.
            Assert.IsFalse(rig.Sessions.Load()!.Developer);
        }

        [Test]
        public void StoredDeveloperReachesTheStartedSession()
        {
            using var rig = new Rig();
            rig.Sessions.Save(new Session("stored", 7, "dev", true));
            rig.Handler.Json(HttpStatusCode.OK, Play("play-15", 8, null));

            var outcome = Run(rig.Flow().StartAsync(None));

            Assert.IsTrue(((StartOutcome.Online)outcome).Session!.Developer);
        }

        [Test]
        public void UploadedLocalCopyIsNotPreferredOverTheServerSave()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.LocalFor(7).Write(SaveAtStep(3, 50), new LocalSaveMeta { Step = 50, BasedOnServerSavedAt = Time(SavedAt), Uploaded = true });
            var server = SaveAtStep(3, 20);
            rig.Handler.Json(HttpStatusCode.OK, Play("play-8", 3, SavedAt))
                .Bytes(HttpStatusCode.OK, server, (TowerApi.SchemaVersionHeader, "1"), (TowerApi.SavedAtHeader, SavedAt));

            var online = (StartOutcome.Online)Run(rig.Flow().StartAsync(None));

            Assert.IsFalse(online.FromLocalCopy);
            Assert.AreEqual(EngineApi.HashState(EngineApi.FromGzip(server)), HashOf(online.Source));
        }

        [Test]
        public void OutcomesAfterAPlaySayATokenWasIssued()
        {
            using var rig = new Rig();
            rig.LoggedIn(7);
            rig.Handler.Status(HttpStatusCode.Unauthorized);
            var refused = Run(rig.Flow().StartAsync(None));
            Assert.IsFalse(refused.TokenIssued, "no token when play was refused");
            Assert.AreEqual(0, refused.UserId);

            rig.Handler.Json(HttpStatusCode.OK, Play("play-11", 3, SavedAt))
                .Json(HttpStatusCode.BadRequest, "{\"error\":\"x\",\"code\":\"unsupportedSchema\"}");
            var cannot = Run(rig.Flow().StartAsync(None));
            Assert.IsInstanceOf<StartOutcome.CannotPlay>(cannot);
            Assert.AreEqual(CannotPlayReason.DownloadFailed, ((StartOutcome.CannotPlay)cannot).Reason);
            Assert.AreEqual(ApiStatus.Unsupported, ((StartOutcome.CannotPlay)cannot).Status);
            Assert.IsTrue(cannot.TokenIssued, "the download failed after play issued a token");
            Assert.AreEqual(7, cannot.UserId);

            rig.Handler.Json(HttpStatusCode.OK, Play("play-12", 3, null));
            var online = Run(rig.Flow().StartAsync(None));
            Assert.IsInstanceOf<StartOutcome.Online>(online);
            Assert.IsTrue(online.TokenIssued);
            Assert.AreEqual(7, online.UserId);
        }
    }
}

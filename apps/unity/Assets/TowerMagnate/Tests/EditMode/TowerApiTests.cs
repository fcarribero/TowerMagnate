using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class TowerApiTests
    {
        static readonly Uri Server = new Uri("http://localhost:4101");
        static readonly CancellationToken None = CancellationToken.None;

        static TowerApi Make(FakeHttpHandler handler) => new TowerApi(new HttpClient(handler), Server);

        static T Run<T>(Task<T> task)
        {
            Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(20)), "the call did not finish");
            return task.Result;
        }

        static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

        static string ErrorBody(string code) => "{\"error\":\"x\",\"code\":\"" + code + "\"}";

        [Test]
        public void LoginSendsTokenModeAndReadsTheToken()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.OK, "{\"user\":{\"id\":42,\"username\":\"ana\"},\"token\":\"tok123\"}");
            var result = Run(Make(handler).LoginAsync("ana", "secret", None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.AreEqual("tok123", result.Value!.Token);
            Assert.AreEqual(42L, result.Value.UserId);
            Assert.AreEqual("ana", result.Value.Username);
            var request = handler.Last;
            Assert.AreEqual(HttpMethod.Post, request.Method);
            Assert.AreEqual("/api/auth/login", request.Uri!.AbsolutePath);
            Assert.AreEqual("token", request.Headers["x-session-mode"]);
            StringAssert.Contains("application/json", request.Headers["Content-Type"]);
            var body = Newtonsoft.Json.Linq.JObject.Parse(Text(request.Body));
            Assert.AreEqual("ana", (string?)body["username"]);
            Assert.AreEqual("secret", (string?)body["password"]);
        }

        [Test]
        public void RegisterPostsToRegisterInTokenMode()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.Created, "{\"user\":{\"id\":5,\"username\":\"bo\"},\"token\":\"t\"}");
            var result = Run(Make(handler).RegisterAsync("bo", "pw", None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.AreEqual("t", result.Value!.Token);
            Assert.AreEqual("/api/auth/register", handler.Last.Uri!.AbsolutePath);
            Assert.AreEqual("token", handler.Last.Headers["x-session-mode"]);
        }

        [Test]
        public void MeKeepsTheCurrentTokenAndReadsTheUser()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.OK, "{\"user\":{\"id\":9,\"username\":\"cy\"}}");
            var api = Make(handler);
            api.Token = "mine";
            var result = Run(api.MeAsync(None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.AreEqual("mine", result.Value!.Token);
            Assert.AreEqual(9L, result.Value.UserId);
            Assert.AreEqual("cy", result.Value.Username);
            Assert.AreEqual(HttpMethod.Get, handler.Last.Method);
            Assert.AreEqual("/api/auth/me", handler.Last.Uri!.AbsolutePath);
        }

        [Test]
        public void LogoutPostsAndAccepts204()
        {
            var handler = new FakeHttpHandler().Status(HttpStatusCode.NoContent);
            var api = Make(handler);
            api.Token = "mine";
            var result = Run(api.LogoutAsync(None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.AreEqual(HttpMethod.Post, handler.Last.Method);
            Assert.AreEqual("/api/auth/logout", handler.Last.Uri!.AbsolutePath);
        }

        [Test]
        public void BearerHeaderOnEveryCallAndNoOrigin()
        {
            var handler = new FakeHttpHandler()
                .Json(HttpStatusCode.OK, "{\"user\":{\"id\":1,\"username\":\"a\"}}")
                .Json(HttpStatusCode.OK, "{\"token\":\"p\",\"seed\":1,\"save\":null}")
                .Bytes(HttpStatusCode.OK, new byte[] { 1 }, ("x-save-schema-version", "1"), ("x-saved-at", "2026-12-03T10:00:00.000Z"))
                .Status(HttpStatusCode.NoContent)
                .Json(HttpStatusCode.OK, "{\"seed\":7}")
                .Status(HttpStatusCode.NoContent);
            var api = Make(handler);
            api.Token = "abc";

            Run(api.MeAsync(None));
            Run(api.PlayAsync(None));
            Run(api.GetSaveAsync(None));
            Run(api.PutSaveAsync(new byte[] { 1 }, "p", None));
            Run(api.ResetAsync(None));
            Run(api.LogoutAsync(None));

            Assert.AreEqual(6, handler.Requests.Count);
            foreach (var request in handler.Requests)
            {
                Assert.AreEqual("Bearer abc", request.Headers["Authorization"], request.Uri!.AbsolutePath);
                Assert.IsFalse(request.Headers.ContainsKey("Origin"), request.Uri.AbsolutePath);
            }
        }

        [Test]
        public void NoAuthorizationHeaderWithoutAToken()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.OK, "{\"token\":\"t\",\"user\":{\"id\":1,\"username\":\"a\"}}");
            Run(Make(handler).LoginAsync("a", "b", None));
            Assert.IsFalse(handler.Last.Headers.ContainsKey("Authorization"));
        }

        [Test]
        public void PlayParsesTokenSeedAndNullSave()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.OK, "{\"token\":\"play-token\",\"seed\":4294967295,\"save\":null}");
            var result = Run(Make(handler).PlayAsync(None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.AreEqual("play-token", result.Value!.Token);
            Assert.AreEqual(4294967295u, result.Value.Seed);
            Assert.IsNull(result.Value.Save);
            Assert.AreEqual(HttpMethod.Post, handler.Last.Method);
            Assert.AreEqual("/api/v2/tower/play", handler.Last.Uri!.AbsolutePath);
        }

        [Test]
        public void PlayParsesSaveDetails()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.OK,
                "{\"token\":\"t\",\"seed\":123456789,\"save\":{\"schemaVersion\":1,\"savedAt\":\"2026-12-03T10:00:00.000Z\",\"bytes\":81234}}");
            var result = Run(Make(handler).PlayAsync(None));

            var save = result.Value!.Save;
            Assert.IsNotNull(save);
            Assert.AreEqual(1, save!.SchemaVersion);
            Assert.AreEqual(81234L, save.Bytes);
            Assert.AreEqual(new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero), save.SavedAt);
            Assert.AreEqual(TimeSpan.Zero, save.SavedAt.Offset);
        }

        [Test]
        public void GetSaveReadsBytesAndHeaders()
        {
            var gzip = new byte[] { 0x1f, 0x8b, 8, 0, 9, 9, 9 };
            var handler = new FakeHttpHandler().Bytes(HttpStatusCode.OK, gzip,
                ("x-save-schema-version", "1"), ("x-saved-at", "2026-12-03T10:00:00.123Z"));
            var result = Run(Make(handler).GetSaveAsync(None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            CollectionAssert.AreEqual(gzip, result.Value!.Gzip);
            Assert.AreEqual(1, result.Value.SchemaVersion);
            Assert.AreEqual(new DateTimeOffset(2026, 12, 3, 10, 0, 0, 123, TimeSpan.Zero), result.Value.SavedAt);
            Assert.AreEqual(HttpMethod.Get, handler.Last.Method);
            Assert.AreEqual("/api/v2/tower/save", handler.Last.Uri!.AbsolutePath);
        }

        [Test]
        public void LatestSavedAtReadsTheHeaderWithoutTheBody()
        {
            var content = new UnreadableContent();
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            response.Headers.TryAddWithoutValidation("x-saved-at", "2026-12-03T10:00:00.000Z");
            var handler = new FakeHttpHandler().Enqueue(response);
            var result = Run(Make(handler).LatestSavedAtAsync(None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.AreEqual(new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero), result.Value);
            Assert.IsTrue(content.Disposed, "the body is disposed unread");
            Assert.AreEqual(HttpMethod.Get, handler.Last.Method);
        }

        [Test]
        public void LatestSavedAtOfNoSaveIsNull()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.NotFound, ErrorBody("noSave"));
            var result = Run(Make(handler).LatestSavedAtAsync(None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.IsNull(result.Value);
            Assert.AreEqual("noSave", result.Code);
            Assert.AreEqual(404, result.HttpStatus);
        }

        [Test]
        public void PutSaveSendsTokenSchemaAndOctetStream()
        {
            var gzip = new byte[] { 0x1f, 0x8b, 1, 2, 3 };
            var handler = new FakeHttpHandler().Status(HttpStatusCode.NoContent);
            var api = Make(handler);
            api.Token = "abc";
            var outcome = Run(api.PutSaveAsync(gzip, "play-1", None));

            Assert.AreEqual(UploadOutcome.Saved, outcome);
            var request = handler.Last;
            Assert.AreEqual(HttpMethod.Put, request.Method);
            Assert.AreEqual("/api/v2/tower/save", request.Uri!.AbsolutePath);
            Assert.AreEqual("application/octet-stream", request.Headers["Content-Type"]);
            Assert.AreEqual("play-1", request.Headers["x-play-token"]);
            Assert.AreEqual("1", request.Headers["x-save-schema-version"]);
            CollectionAssert.AreEqual(gzip, request.Body);
        }

        static UploadOutcome Put(HttpStatusCode status, string? code)
        {
            var handler = new FakeHttpHandler();
            if (code == null) handler.Status(status); else handler.Json(status, ErrorBody(code));
            return Run(Make(handler).PutSaveAsync(new byte[] { 1 }, "t", None));
        }

        [Test]
        public void Put401IsUnauthenticated() => Assert.AreEqual(UploadOutcome.Unauthenticated, Put(HttpStatusCode.Unauthorized, "notLoggedIn"));

        [Test]
        public void Put409IsStale() => Assert.AreEqual(UploadOutcome.Stale, Put(HttpStatusCode.Conflict, "staleToken"));

        [Test]
        public void Put413IsRejected() => Assert.AreEqual(UploadOutcome.Rejected, Put((HttpStatusCode)413, "saveTooLarge"));

        [Test]
        public void Put400InvalidSaveIsRejected() => Assert.AreEqual(UploadOutcome.Rejected, Put(HttpStatusCode.BadRequest, "invalidSave"));

        [Test]
        public void Put400UnsupportedSchemaIsRejected() => Assert.AreEqual(UploadOutcome.Rejected, Put(HttpStatusCode.BadRequest, "unsupportedSchema"));

        [Test]
        public void Put404NoTowerFails() => Assert.AreEqual(UploadOutcome.Failed, Put(HttpStatusCode.NotFound, "noTower"));

        [Test]
        public void Put500Fails() => Assert.AreEqual(UploadOutcome.Failed, Put(HttpStatusCode.InternalServerError, null));

        [Test]
        public void PutWithNoServerFails()
        {
            var handler = new FakeHttpHandler().Fail(new HttpRequestException("refused"));
            Assert.AreEqual(UploadOutcome.Failed, Run(Make(handler).PutSaveAsync(new byte[] { 1 }, "t", None)));
        }

        [Test]
        public void Get404NoSave()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.NotFound, ErrorBody("noSave"));
            var result = Run(Make(handler).GetSaveAsync(None));
            Assert.AreEqual(ApiStatus.NoSave, result.Status);
            Assert.AreEqual("noSave", result.Code);
            Assert.AreEqual(404, result.HttpStatus);
        }

        [Test]
        public void Get404NoTower()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.NotFound, ErrorBody("noTower"));
            var result = Run(Make(handler).GetSaveAsync(None));
            Assert.AreEqual(ApiStatus.NoTower, result.Status);
            Assert.AreEqual("noTower", result.Code);
        }

        [Test]
        public void Get401IsNotLoggedIn()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.Unauthorized, ErrorBody("notLoggedIn"));
            Assert.AreEqual(ApiStatus.NotLoggedIn, Run(Make(handler).PlayAsync(None)).Status);
        }

        [Test]
        public void Reset400ResetNotConfirmed()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.BadRequest, ErrorBody("resetNotConfirmed"));
            var result = Run(Make(handler).ResetAsync(None));
            Assert.AreEqual(ApiStatus.ResetNotConfirmed, result.Status);
            Assert.AreEqual("resetNotConfirmed", result.Code);
        }

        [Test]
        public void ResetSendsConfirmAndReadsTheSeed()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.OK, "{\"seed\":3000000000}");
            var result = Run(Make(handler).ResetAsync(None));

            Assert.AreEqual(ApiStatus.Ok, result.Status);
            Assert.AreEqual(3000000000u, result.Value);
            Assert.AreEqual(HttpMethod.Post, handler.Last.Method);
            Assert.AreEqual("/api/v2/tower/reset", handler.Last.Uri!.AbsolutePath);
            var body = Newtonsoft.Json.Linq.JObject.Parse(Text(handler.Last.Body));
            Assert.AreEqual(true, (bool?)body["confirm"]);
        }

        [Test]
        public void Login429IsRateLimited()
        {
            var handler = new FakeHttpHandler().Json((HttpStatusCode)429, "{\"error\":\"Hiciste demasiados intentos.\"}");
            var result = Run(Make(handler).LoginAsync("a", "b", None));
            Assert.AreEqual(ApiStatus.RateLimited, result.Status);
            Assert.AreEqual(429, result.HttpStatus);
            Assert.IsNull(result.Code);
        }

        [Test]
        public void LoginWithWrongPasswordIsNotLoggedIn()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.Unauthorized, "{\"error\":\"Usuario o contrasena incorrectos.\"}");
            Assert.AreEqual(ApiStatus.NotLoggedIn, Run(Make(handler).LoginAsync("a", "b", None)).Status);
        }

        [Test]
        public void Reset409IsStale()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.Conflict, ErrorBody("staleToken"));
            Assert.AreEqual(ApiStatus.Stale, Run(Make(handler).ResetAsync(None)).Status);
        }

        [Test]
        public void ServerErrorKeepsTheHttpStatus()
        {
            var handler = new FakeHttpHandler().Status(HttpStatusCode.BadGateway);
            var result = Run(Make(handler).PlayAsync(None));
            Assert.AreEqual(ApiStatus.ServerError, result.Status);
            Assert.AreEqual(502, result.HttpStatus);
        }

        [Test]
        public void GarbageSuccessBodyIsAServerError()
        {
            var handler = new FakeHttpHandler().Json(HttpStatusCode.OK, "<html>not json</html>");
            Assert.AreEqual(ApiStatus.ServerError, Run(Make(handler).PlayAsync(None)).Status);
        }

        [Test]
        public void ConnectionRefusedIsUnreachable()
        {
            var handler = new FakeHttpHandler().Fail(new HttpRequestException("connection refused", new System.Net.Sockets.SocketException(10061)));
            var result = Run(Make(handler).PlayAsync(None));
            Assert.AreEqual(ApiStatus.Unreachable, result.Status);
            Assert.AreEqual(0, result.HttpStatus);
        }

        [Test]
        public void DefaultTimeoutIsTenSeconds()
        {
            Assert.AreEqual(TimeSpan.FromSeconds(10), new TowerApi(new HttpClient(new FakeHttpHandler()), Server).Timeout);
            Assert.AreEqual(TimeSpan.FromSeconds(10), TowerApi.DefaultTimeout);
        }

        [Test]
        public void TimeoutIsUnreachable()
        {
            var handler = new FakeHttpHandler { Delay = TimeSpan.FromSeconds(11) }.Json(HttpStatusCode.OK, "{}");
            var api = Make(handler);
            api.Timeout = TimeSpan.FromMilliseconds(100);
            var result = Run(api.PlayAsync(None));
            Assert.AreEqual(ApiStatus.Unreachable, result.Status);
        }

        [Test]
        public void CancellationByTheCallerStillThrows()
        {
            var handler = new FakeHttpHandler { Delay = TimeSpan.FromSeconds(11) }.Json(HttpStatusCode.OK, "{}");
            using var cts = new CancellationTokenSource(50);
            var task = Make(handler).PlayAsync(cts.Token);
            var ex = Assert.Throws<AggregateException>(() => task.Wait(TimeSpan.FromSeconds(20)));
            Assert.IsTrue(ex!.InnerExceptions.All(e => e is OperationCanceledException));
        }
    }
}

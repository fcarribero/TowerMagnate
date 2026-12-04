using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Client for the account routes and the /api/v2/tower save routes of the server. Every call
    /// returns a result and never throws for a server or network problem; only a cancellation by the
    /// caller's own token propagates. Safe to call from the save worker.
    /// </summary>
    public sealed class TowerApi
    {
        public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

        public const string SessionModeHeader = "x-session-mode";
        public const string PlayTokenHeader = "x-play-token";
        public const string SchemaVersionHeader = "x-save-schema-version";
        public const string SavedAtHeader = "x-saved-at";
        /// <summary>The save schema version this client writes.</summary>
        public const int SchemaVersion = 1;

        readonly HttpClient http;
        readonly Uri server;

        public string? Token { get; set; }

        /// <summary>The limit for one request, from sending to the last byte of the answer.</summary>
        public TimeSpan Timeout { get; set; } = DefaultTimeout;

        public TowerApi(HttpClient http, Uri server)
        {
            this.http = http ?? throw new ArgumentNullException(nameof(http));
            this.server = server ?? throw new ArgumentNullException(nameof(server));
        }

        /// <summary>
        /// A client for one session: the same HttpClient and server, its own Token. Each start gets
        /// one, so a later start never changes the token an earlier session still uses.
        /// </summary>
        public TowerApi WithToken(string? token) => new TowerApi(http, server) { Token = token, Timeout = Timeout };

        public Task<ApiResult<Session>> LoginAsync(string user, string password, CancellationToken ct) =>
            SignInAsync("/api/auth/login", user, password, ApiStatus.Stale, ct);

        public Task<ApiResult<Session>> RegisterAsync(string user, string password, CancellationToken ct) =>
            SignInAsync("/api/auth/register", user, password, ApiStatus.UsernameTaken, ct);

        public Task<ApiResult<Session>> MeAsync(CancellationToken ct) =>
            SendAsync(HttpMethod.Get, "/api/auth/me", null, HttpCompletionOption.ResponseHeadersRead,
                async response =>
                {
                    var json = ParseJson(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    var userId = RequiredUser(json, out var name, out var developer);
                    return new Session(Token ?? "", userId, name, developer);
                }, ct);

        public async Task<ApiResult> LogoutAsync(CancellationToken ct)
        {
            var result = await SendAsync<bool>(HttpMethod.Post, "/api/auth/logout", null, HttpCompletionOption.ResponseHeadersRead,
                _ => Task.FromResult(true), ct).ConfigureAwait(false);
            return result;
        }

        public Task<ApiResult<PlayInfo>> PlayAsync(CancellationToken ct) =>
            SendAsync(HttpMethod.Post, "/api/v2/tower/play", null, HttpCompletionOption.ResponseHeadersRead,
                async response =>
                {
                    var json = ParseJson(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    var save = json["save"] as JObject;
                    return new PlayInfo(
                        Required<string>(json, "token"),
                        Required<uint>(json, "seed"),
                        save == null
                            ? null
                            : new SaveInfo(Required<int>(save, "schemaVersion"), ParseTime(Required<string>(save, "savedAt")), Required<long>(save, "bytes")));
                }, ct);

        public Task<ApiResult<SaveDownload>> GetSaveAsync(CancellationToken ct) =>
            SendAsync(HttpMethod.Get, "/api/v2/tower/save", null, HttpCompletionOption.ResponseHeadersRead,
                async response =>
                {
                    var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    var schema = int.Parse(Header(response, SchemaVersionHeader), CultureInfo.InvariantCulture);
                    return new SaveDownload(bytes, schema, ParseTime(Header(response, SavedAtHeader)));
                }, ct);

        /// <summary>The time of the latest save from the headers alone; the body is never read. No save gives Ok with a null value.</summary>
        public async Task<ApiResult<DateTimeOffset?>> LatestSavedAtAsync(CancellationToken ct)
        {
            var result = await SendAsync<DateTimeOffset?>(HttpMethod.Get, "/api/v2/tower/save", null, HttpCompletionOption.ResponseHeadersRead,
                response => Task.FromResult<DateTimeOffset?>(ParseTime(Header(response, SavedAtHeader))), ct).ConfigureAwait(false);
            if (result.Status == ApiStatus.NoSave)
            {
                return new ApiResult<DateTimeOffset?>(ApiStatus.Ok, result.Code, result.HttpStatus, null);
            }
            return result;
        }

        public async Task<UploadOutcome> PutSaveAsync(byte[] gzip, string playToken, CancellationToken ct) =>
            (await PutSaveWithTimeAsync(gzip, playToken, ct).ConfigureAwait(false)).Outcome;

        /// <summary>
        /// The upload, with the savedAt the server stored it under when the 204 carries x-saved-at.
        /// SavedAt is null for any other outcome, and when the header is missing or unreadable (an
        /// older server); the caller then reads it with LatestSavedAtAsync.
        /// </summary>
        public async Task<(UploadOutcome Outcome, DateTimeOffset? SavedAt)> PutSaveWithTimeAsync(byte[] gzip, string playToken, CancellationToken ct)
        {
            var result = await SendAsync<DateTimeOffset?>(HttpMethod.Put, "/api/v2/tower/save",
                () =>
                {
                    var content = new ByteArrayContent(gzip);
                    content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                    return content;
                },
                HttpCompletionOption.ResponseHeadersRead, response => Task.FromResult(OptionalTime(response, SavedAtHeader)), ct,
                request =>
                {
                    request.Headers.TryAddWithoutValidation(PlayTokenHeader, playToken);
                    request.Headers.TryAddWithoutValidation(SchemaVersionHeader, SchemaVersion.ToString(CultureInfo.InvariantCulture));
                }).ConfigureAwait(false);

            switch (result.Status)
            {
                case ApiStatus.Ok: return (UploadOutcome.Saved, result.Value);
                case ApiStatus.Stale: return (UploadOutcome.Stale, null);
                case ApiStatus.NotLoggedIn: return (UploadOutcome.Unauthenticated, null);
                case ApiStatus.Invalid:
                case ApiStatus.Unsupported:
                case ApiStatus.TooLarge: return (UploadOutcome.Rejected, null);
                default: return (UploadOutcome.Failed, null);
            }
        }

        public Task<ApiResult<uint>> ResetAsync(CancellationToken ct) =>
            SendAsync(HttpMethod.Post, "/api/v2/tower/reset", () => JsonBody(new JObject { ["confirm"] = true }),
                HttpCompletionOption.ResponseHeadersRead,
                async response => Required<uint>(ParseJson(await response.Content.ReadAsStringAsync().ConfigureAwait(false)), "seed"), ct);

        Task<ApiResult<Session>> SignInAsync(string path, string user, string password, ApiStatus conflict, CancellationToken ct) =>
            SendAsync(HttpMethod.Post, path, () => JsonBody(new JObject { ["username"] = user, ["password"] = password }),
                HttpCompletionOption.ResponseHeadersRead,
                async response =>
                {
                    var json = ParseJson(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    var userId = RequiredUser(json, out var name, out var developer);
                    return new Session(Required<string>(json, "token"), userId, name, developer);
                }, ct,
                request => request.Headers.TryAddWithoutValidation(SessionModeHeader, "token"),
                conflict);

        Task<ApiResult<T>> SendAsync<T>(
            HttpMethod method,
            string path,
            Func<HttpContent>? body,
            HttpCompletionOption completion,
            Func<HttpResponseMessage, Task<T>> read,
            CancellationToken ct,
            Action<HttpRequestMessage>? configure = null,
            ApiStatus conflict = ApiStatus.Stale) => SendCore(method, path, body, completion, read, ct, configure, conflict);

        async Task<ApiResult<T>> SendCore<T>(
            HttpMethod method,
            string path,
            Func<HttpContent>? body,
            HttpCompletionOption completion,
            Func<HttpResponseMessage, Task<T>> read,
            CancellationToken ct,
            Action<HttpRequestMessage>? configure,
            ApiStatus conflict)
        {
            var token = string.IsNullOrWhiteSpace(Token) ? null : Token!.Trim();
            if (token != null && token.Any(c => c < ' ' || c == '\u007f'))
            {
                return new ApiResult<T>(ApiStatus.NotLoggedIn, null, 0);
            }
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(Timeout);
                var status = 0;
                try
                {
                    using (var request = new HttpRequestMessage(method, new Uri(BaseUri(server), path.TrimStart('/'))))
                    {
                        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        configure?.Invoke(request);
                        if (body != null) request.Content = body();

                        using (var response = await http.SendAsync(request, completion, timeout.Token).ConfigureAwait(false))
                        {
                            status = (int)response.StatusCode;
                            if (status >= 200 && status < 300)
                            {
                                var value = await WithToken(read(response), timeout.Token).ConfigureAwait(false);
                                return new ApiResult<T>(ApiStatus.Ok, null, status, value);
                            }
                            var code = await WithToken(ReadCode(response), timeout.Token).ConfigureAwait(false);
                            return new ApiResult<T>(Map(status, code, conflict), code, status);
                        }
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    return new ApiResult<T>(ApiStatus.Unreachable, null, 0);
                }
                catch (Exception e) when (e is HttpRequestException || e is IOException)
                {
                    return new ApiResult<T>(ApiStatus.Unreachable, null, 0);
                }
                catch (Exception e) when (IsMalformed(e))
                {
                    return new ApiResult<T>(ApiStatus.ServerError, null, status);
                }
            }
        }

        static async Task<string?> ReadCode(HttpResponseMessage response)
        {
            if (response.Content == null) return null;
            try
            {
                var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return (string?)ParseJson(text)["code"];
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return null;
            }
        }

        /// <summary>
        /// Gives up waiting for a body read when the token is cancelled. HttpClient is asked for the
        /// headers only, so the timeout has to cover the body here.
        /// </summary>
        static async Task<T> WithToken<T>(Task<T> task, CancellationToken ct)
        {
            var cancelled = new TaskCompletionSource<bool>();
            using (ct.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(task, cancelled.Task).ConfigureAwait(false) != task)
                {
                    task.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    throw new OperationCanceledException(ct);
                }
                return await task.ConfigureAwait(false);
            }
        }

        static bool IsMalformed(Exception e) =>
            e is JsonException || e is InvalidCastException || e is FormatException || e is OverflowException || e is ArgumentException || e is InvalidDataException;

        /// <summary>The server address with a trailing slash, so relative paths keep any path prefix.</summary>
        static Uri BaseUri(Uri server) =>
            server.AbsolutePath.EndsWith("/") ? server : new UriBuilder(server) { Path = server.AbsolutePath + "/" }.Uri;

        static ApiStatus Map(int status, string? code, ApiStatus conflict)
        {
            if (status == 401) return ApiStatus.NotLoggedIn;
            if (status == 404)
            {
                if (code == "noTower") return ApiStatus.NoTower;
                if (code == "noSave") return ApiStatus.NoSave;
                return ApiStatus.Invalid;
            }
            if (status == 400)
            {
                if (code == "unsupportedSchema") return ApiStatus.Unsupported;
                if (code == "resetNotConfirmed") return ApiStatus.ResetNotConfirmed;
                return ApiStatus.Invalid;
            }
            if (status == 409) return conflict;
            if (status == 413) return ApiStatus.TooLarge;
            if (status == 429) return ApiStatus.RateLimited;
            if (status >= 500) return ApiStatus.ServerError;
            return ApiStatus.Invalid;
        }

        static HttpContent JsonBody(JObject body) =>
            new StringContent(body.ToString(Formatting.None), new UTF8Encoding(false), "application/json");

        /// <summary>Parses without turning date-like strings into dates.</summary>
        static JObject ParseJson(string text)
        {
            using (var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None })
            {
                return JObject.Load(reader);
            }
        }

        static T Required<T>(JObject json, string name)
        {
            var token = json[name];
            if (token == null || token.Type == JTokenType.Null) throw new InvalidDataException("missing " + name);
            return token.Value<T>()!;
        }

        /// <summary>The user of a login, register or me answer. A missing developer flag reads false.</summary>
        static long RequiredUser(JObject json, out string? username, out bool developer)
        {
            var user = json["user"] as JObject ?? throw new InvalidDataException("missing user");
            username = (string?)user["username"];
            developer = (bool?)user["developer"] ?? false;
            return Required<long>(user, "id");
        }

        static string Header(HttpResponseMessage response, string name)
        {
            if (response.Headers.TryGetValues(name, out var values))
            {
                var value = values.FirstOrDefault();
                if (value != null) return value;
            }
            throw new InvalidDataException("missing header " + name);
        }

        /// <summary>The header as a time, or null when it is missing or not a time.</summary>
        static DateTimeOffset? OptionalTime(HttpResponseMessage response, string name)
        {
            if (!response.Headers.TryGetValues(name, out var values)) return null;
            var value = values.FirstOrDefault();
            if (value == null) return null;
            return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) ? time : (DateTimeOffset?)null;
        }

        static DateTimeOffset ParseTime(string text) =>
            DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
    }
}

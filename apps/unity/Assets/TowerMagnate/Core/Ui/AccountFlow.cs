using System;
using System.Threading;
using System.Threading.Tasks;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>What AccountFlow needs of TowerBootstrap. Main thread only.</summary>
    public interface IAccountHost
    {
        /// <summary>Runs the start flow and plays what it gives; the epoch is -1 when it started no tower.</summary>
        Task<(StartOutcome Outcome, int Epoch)> PlayAsync();
        /// <summary>Ends the server session: nothing more uploads, the tower plays on.</summary>
        void EndSession();
        void SetSpeed(int speed);
        /// <summary>Saves the running tower now; done runs on the main thread when the save ended.</summary>
        void SaveNow(Action<SaveStatus> done);
        /// <summary>The running session uploads nothing more.</summary>
        void StopSaving();
        /// <summary>The account routes without a session token, or null when no server is configured.</summary>
        TowerApi? Api { get; }
        SessionStore Sessions { get; }
        LocalSaveStore LocalFor(long userId);
        /// <summary>The user of the running save session, or 0.</summary>
        long UserId { get; }
        /// <summary>True once a tower was launched: the host's thread runs and answers SaveNow.</summary>
        bool TowerRunning { get; }
        /// <summary>The speed index last set.</summary>
        int Speed { get; }
        /// <summary>
        /// The running session saves nothing more, not even the local copy on quit; completes once no
        /// save of it is still writing (or after a bounded wait).
        /// </summary>
        Task RetireSavesAsync();
    }

    /// <summary>
    /// How a login, register or play call ended. Ok with no key means signed in (or the start ran);
    /// a failure has an auth.* key, and Field (AuthValidation's field names) when it belongs to a
    /// field. A call ignored because another one ran has Ok false and no key.
    /// </summary>
    public sealed class AccountResult
    {
        public bool Ok { get; }
        public string? ErrorKey { get; }
        public string? Field { get; }
        /// <summary>The server's answer behind a failure, for the console; null when no request was made.</summary>
        public ApiStatus? Status { get; }
        /// <summary>The server's error code behind a failure, or null.</summary>
        public string? Code { get; }
        /// <summary>True when the server signed the user in but session.json could not be written.</summary>
        public bool SessionNotStored { get; }
        /// <summary>The start that followed, or null when none ran.</summary>
        public StartOutcome? Outcome { get; }
        /// <summary>The TowerEpoch of the tower the start launched, or -1.</summary>
        public int Epoch { get; }

        internal static readonly AccountResult Ignored = new AccountResult(false, null, null);

        internal AccountResult(bool ok, string? errorKey, string? field, ApiStatus? status = null, string? code = null,
            bool sessionNotStored = false, StartOutcome? outcome = null, int epoch = -1)
        {
            Ok = ok;
            ErrorKey = errorKey;
            Field = field;
            Status = status;
            Code = code;
            SessionNotStored = sessionNotStored;
            Outcome = outcome;
            Epoch = epoch;
        }
    }

    /// <summary>How a logout ended. It always ends logged out unless Ignored.</summary>
    public sealed class LogoutResult
    {
        /// <summary>Another account call was running; nothing was done.</summary>
        public bool Ignored { get; }
        /// <summary>False when session.json could not be deleted.</summary>
        public bool Cleared { get; }
        /// <summary>The server's answer to the logout, or null when none was asked (no server or no session).</summary>
        public ApiStatus? ServerStatus { get; }
        /// <summary>True when no server is configured.</summary>
        public bool NoServer { get; }

        internal static readonly LogoutResult IgnoredResult = new LogoutResult(true, false, null, false);

        internal LogoutResult(bool ignored, bool cleared, ApiStatus? serverStatus, bool noServer)
        {
            Ignored = ignored;
            Cleared = cleared;
            ServerStatus = serverStatus;
            NoServer = noServer;
        }
    }

    /// <summary>
    /// Login, register, logout, play and new tower, shared by the UI and the dev console so that
    /// one call runs at a time across both. Main thread: its awaits come back on the caller's
    /// context, and every host call is made from there. Never throws for a server problem.
    /// </summary>
    public sealed class AccountFlow
    {
        /// <summary>How long a logout waits for the last save, the quit-save limit.</summary>
        public static readonly TimeSpan SaveWait = TimeSpan.FromSeconds(5);

        readonly IAccountHost host;
        readonly Func<string, TowerApi> apiFor;
        readonly ILog log;
        int running;
        /// <summary>True from a logout that paused a running tower until a sign-in launches the next one.</summary>
        bool pausedByLogout;
        /// <summary>The speed to resume at after that: the speed before the logout, or the last one seen above 0, or 1.</summary>
        int resumeSpeed = 1;

        /// <summary>Test hook: the wait that bounds the logout's save.</summary>
        internal Func<TimeSpan, Task> Delay = span => Task.Delay(span);

        /// <param name="apiFor">The API of a session token (TowerApi.WithToken of the host's API).</param>
        public AccountFlow(IAccountHost host, Func<string, TowerApi> apiFor, ILog log)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.apiFor = apiFor ?? throw new ArgumentNullException(nameof(apiFor));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>Raised on the caller's context: NewTowerFailed when a new tower could not start.</summary>
        public event Action<ClientNotice>? Notice;

        /// <summary>True while a call runs; another call then returns at once and does nothing.</summary>
        public bool Running => Volatile.Read(ref running) != 0;

        public Task<AccountResult> LoginAsync(string user, string password) => SignInAsync(user, password, register: false);

        public Task<AccountResult> RegisterAsync(string user, string password) => SignInAsync(user, password, register: true);

        /// <summary>Runs the start again (the console's play, the blockers' Reintentar and Jugar acá).</summary>
        public async Task<AccountResult> PlayAsync()
        {
            if (!Enter()) return AccountResult.Ignored;
            try
            {
                var (outcome, epoch) = await host.PlayAsync();
                ResumeAfterLogout(epoch);
                return new AccountResult(true, null, null, outcome: outcome, epoch: epoch);
            }
            finally
            {
                Exit();
            }
        }

        /// <summary>
        /// Speed 0 and the last save (waited for at most SaveWait) when a tower runs, the server logout
        /// with the stored token, session.json deleted, then the host's EndSession. Ends logged out
        /// whether or not the server answered. The next sign-in that launches a tower resumes at the
        /// speed from before the logout (1 when it was paused and no other speed was seen).
        /// </summary>
        public async Task<LogoutResult> LogoutAsync()
        {
            if (!Enter()) return LogoutResult.IgnoredResult;
            try
            {
                // Without a tower there is nothing to pause or save, and the host would not answer SaveNow.
                if (host.TowerRunning)
                {
                    var speed = host.Speed;
                    if (speed > 0) resumeSpeed = speed;
                    host.SetSpeed(0);
                    pausedByLogout = true;
                    var saved = new TaskCompletionSource<SaveStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
                    host.SaveNow(status => saved.TrySetResult(status));
                    if (await Task.WhenAny(saved.Task, Delay(SaveWait)) != saved.Task)
                    {
                        log.Warning("Logout: the last save did not end within " + SaveWait.TotalSeconds + " s; logging out anyway");
                    }
                }

                var api = host.Api;
                var stored = host.Sessions.Load();
                ApiStatus? status = null;
                if (api != null && stored != null)
                {
                    status = (await apiFor(stored.Token).LogoutAsync(CancellationToken.None)).Status;
                }
                var cleared = host.Sessions.Clear();
                if (!cleared) log.Warning("Logout: session.json could not be deleted");
                host.EndSession();
                return new LogoutResult(false, cleared, status, api == null);
            }
            finally
            {
                Exit();
            }
        }

        /// <summary>
        /// The Menú's new tower: the running session stops saving, the server resets the tower,
        /// the session is retired, then the user's local copy is deleted (an unuploaded copy must not come back as the new
        /// tower) and the start runs. When the reset fails the start runs anyway, so the old tower
        /// comes back as the web's new play session does, a NewTowerFailed notice is raised and
        /// the result is false.
        /// </summary>
        public async Task<bool> NewTowerAsync()
        {
            if (!Enter()) return false;
            try
            {
                var api = host.Api;
                var stored = host.Sessions.Load();
                if (api == null || stored == null)
                {
                    log.Warning("New tower: " + (api == null ? "no server is configured" : "no session"));
                    Notice?.Invoke(new ClientNotice(ClientNoticeKind.NewTowerFailed));
                    return false;
                }
                // First, so the running session's next save cannot land after the reset.
                host.StopSaving();
                var reset = await apiFor(stored.Token).ResetAsync(CancellationToken.None);
                if (!reset.IsOk)
                {
                    log.Warning("New tower: the server did not reset the tower (" + reset.Status + "); the old tower comes back");
                    await host.PlayAsync();
                    Notice?.Invoke(new ClientNotice(ClientNoticeKind.NewTowerFailed));
                    return false;
                }
                // The ended session would still write the old tower as the local copy on quit; if the
                // start below fails, that copy (never uploaded, based on no server save, like the reset
                // server) would come back as the new tower. Retired, it writes nothing more.
                try
                {
                    await host.RetireSavesAsync();
                }
                catch (OperationCanceledException)
                {
                    // The game quits: the copy must still go, or an unuploaded old tower could come back as the new one.
                    log.Warning("New tower: the game quit while the old session was being retired; deleting the local copy anyway");
                }
                DeleteLocalCopy(host.UserId != 0 ? host.UserId : stored.UserId);
                await host.PlayAsync();
                return true;
            }
            finally
            {
                Exit();
            }
        }

        async Task<AccountResult> SignInAsync(string user, string password, bool register)
        {
            if (!Enter()) return AccountResult.Ignored;
            try
            {
                var api = host.Api;
                if (api == null) return new AccountResult(false, StringKeys.AuthNoServer, null);
                var result = register
                    ? await api.RegisterAsync(user, password, CancellationToken.None)
                    : await api.LoginAsync(user, password, CancellationToken.None);
                if (!result.IsOk) return Failure(result, user, password, register);
                if (!host.Sessions.Save(result.Value!))
                {
                    // Playing on would start the session that is still on disk, maybe another user's.
                    log.Error("Login: signed in, but session.json could not be written");
                    return new AccountResult(false, StringKeys.AuthNetworkError, null, sessionNotStored: true);
                }
                var (outcome, epoch) = await host.PlayAsync();
                ResumeAfterLogout(epoch);
                return new AccountResult(true, null, null, outcome: outcome, epoch: epoch);
            }
            finally
            {
                Exit();
            }
        }

        /// <summary>
        /// After a start that launched a tower (epoch >= 0): when a logout paused the tower before it,
        /// sets the speed from before the logout, once. The web resumes a tower at the speed picked
        /// last; the pause of the logout is not kept. A later sign-in leaves the player's speed alone.
        /// </summary>
        void ResumeAfterLogout(int epoch)
        {
            if (epoch < 0 || !pausedByLogout) return;
            pausedByLogout = false;
            var speed = resumeSpeed;
            resumeSpeed = 1;
            host.SetSpeed(speed);
        }

        /// <summary>The web's errorForFailure: each server answer to its auth.* key.</summary>
        static AccountResult Failure(ApiResult result, string user, string password, bool register)
        {
            string key;
            string? field = null;
            switch (result.Status)
            {
                case ApiStatus.NotLoggedIn:
                    key = StringKeys.AuthWrongCredentials;
                    break;
                case ApiStatus.UsernameTaken:
                    key = StringKeys.AuthUsernameTaken;
                    field = AuthValidation.UserField;
                    break;
                case ApiStatus.RateLimited:
                    key = StringKeys.AuthRateLimited;
                    break;
                case ApiStatus.Invalid:
                    // The web shows the server's own message for a 400; the client's checks give the same rule's key.
                    var errors = register ? AuthValidation.Register(user, password, password) : AuthValidation.Login(user, password);
                    key = StringKeys.AuthNetworkError;
                    foreach (var pair in errors)
                    {
                        field = pair.Key;
                        key = pair.Value;
                        break;
                    }
                    break;
                default:
                    key = StringKeys.AuthNetworkError;
                    break;
            }
            return new AccountResult(false, key, field, result.Status, result.Code);
        }

        void DeleteLocalCopy(long userId)
        {
            if (userId == 0) return;
            try
            {
                host.LocalFor(userId).Delete();
            }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException)
            {
                log.Error("New tower: could not delete the local copy: " + error.Message);
            }
        }

        bool Enter() => Interlocked.CompareExchange(ref running, 1, 0) == 0;

        void Exit() => Volatile.Write(ref running, 0);
    }
}

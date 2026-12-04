using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Decides what the client plays at start. Each start that finds a session makes a SaveSession
    /// with its own TowerApi (the shared one never gets a session token), user id and local copy,
    /// and hands it out with the outcome. Talks to the server and reads the local copy; never
    /// touches the live state and never throws for a server or disk problem. Safe to call from
    /// any thread, one call at a time.
    /// </summary>
    public sealed class StartFlow
    {
        readonly TowerApi? api;
        readonly SessionStore sessions;
        readonly Func<long, LocalSaveStore> localFor;
        readonly IMillisClock clock;
        readonly ILog log;
        SaveSession? last;

        /// <summary>Test hook: the wall clock for the conflict file name.</summary>
        internal Func<DateTimeOffset> WallClock = () => DateTimeOffset.UtcNow;

        /// <param name="api">Null when no server is configured (ServerAddress.Resolve gave null).</param>
        public StartFlow(TowerApi? api, SessionStore sessions, Func<long, LocalSaveStore> localFor, IMillisClock clock, ILog log)
        {
            this.api = api;
            this.sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
            this.localFor = localFor ?? throw new ArgumentNullException(nameof(localFor));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>The user of the last start that found a session, or 0.</summary>
        public long UserId => Volatile.Read(ref last)?.UserId ?? 0;

        /// <summary>The local copy of a user: persistentDataPath/towers/&lt;userId&gt;.</summary>
        public LocalSaveStore LocalFor(long user) => localFor(user);

        public async Task<StartOutcome> StartAsync(CancellationToken ct)
        {
            var started = clock.NowMs;
            if (api == null)
            {
                log.Info("Start: no server is configured; a login is needed");
                return new StartOutcome.NeedsLogin();
            }
            var session = sessions.Load();
            if (session == null)
            {
                log.Info("Start: no session; a login is needed");
                return new StartOutcome.NeedsLogin();
            }
            var sessionApi = api.WithToken(session.Token);

            if (session.UserId == 0)
            {
                var me = await sessionApi.MeAsync(ct).ConfigureAwait(false);
                if (me.Status == ApiStatus.NotLoggedIn) return NeedsLogin("the server refused the session token");
                if (!me.IsOk) return new StartOutcome.CannotPlay("The server cannot be reached to check the session (" + me.Status + "), and no user is known for a local copy.");
                session = new Session(session.Token, me.Value!.UserId, me.Value.Username);
                if (!sessions.Save(session)) log.Warning("Start: could not save the session; it lasts for this run only");
            }
            var saves = new SaveSession(sessionApi, session.UserId, session.Username, localFor(session.UserId), log) { WallClock = () => WallClock() };
            Volatile.Write(ref last, saves);

            var play = await sessionApi.PlayAsync(ct).ConfigureAwait(false);
            if (play.Status == ApiStatus.NotLoggedIn) return NeedsLogin("the server refused the session");
            if (CannotReach(play.Status)) return PlayLocalCopy(saves, play.Status);
            if (!play.IsOk) return new StartOutcome.CannotPlay("The server refused to start the tower (" + play.Status + ").");

            // From here the server holds a new play token for this user, whatever the start gives.
            var outcome = await PlayedAsync(saves, sessionApi, play.Value!, started, ct).ConfigureAwait(false);
            outcome.TokenIssued = true;
            outcome.UserId = saves.UserId;
            return outcome;
        }

        /// <summary>The rest of a start once play gave a token: the tower to play, or why there is none.</summary>
        async Task<StartOutcome> PlayedAsync(SaveSession saves, TowerApi sessionApi, PlayInfo info, double started, CancellationToken ct)
        {
            var serverSavedAt = info.Save?.SavedAt;
            var local = UnuploadedCopyOn(saves.Local, serverSavedAt);
            if (local != null)
            {
                log.Info("Start: the local copy was not uploaded and follows the server's latest save; playing it");
                return Done(new StartOutcome.Online(local, info.Token, serverSavedAt, fromLocalCopy: true, session: saves), started);
            }

            TowerSource source;
            DateTimeOffset? savedAt = null;
            if (info.Save == null)
            {
                source = TowerSource.New(info.Seed);
            }
            else
            {
                var download = await sessionApi.GetSaveAsync(ct).ConfigureAwait(false);
                if (download.Status == ApiStatus.NotLoggedIn) return NeedsLogin("the server refused the session");
                if (CannotReach(download.Status)) return PlayLocalCopy(saves, download.Status);
                if (download.Status == ApiStatus.NoSave)
                {
                    // Reset between the two calls: the tower starts again from its seed.
                    source = TowerSource.New(info.Seed);
                }
                else if (!download.IsOk)
                {
                    return new StartOutcome.CannotPlay("Could not download the tower (" + download.Status + ").");
                }
                else
                {
                    source = TowerSource.FromGzip(download.Value!.Gzip);
                    savedAt = download.Value.SavedAt;
                }
            }
            if (!KeepLosingCopy(saves.Local, out var conflict))
            {
                return new StartOutcome.CannotPlay("The local copy was never uploaded and the server has another save, but the local copy could not be kept as a conflict file.");
            }
            return Done(new StartOutcome.Online(source, info.Token, savedAt, false, saves, conflict), started);
        }

        /// <summary>
        /// Simulation thread's save worker: the reconnect of the last start's session. A coordinator
        /// gets its own session's ReconnectAsync; this one is for callers that hold only the flow.
        /// </summary>
        public Task<ReconnectOutcome> ReconnectAsync(LocalSaveMeta local, CancellationToken ct)
        {
            if (local == null) throw new ArgumentNullException(nameof(local));
            var saves = Volatile.Read(ref last);
            if (saves == null) return Task.FromResult<ReconnectOutcome>(new ReconnectOutcome.Failed(ApiStatus.Unreachable));
            return saves.ReconnectAsync(local, ct);
        }

        static bool CannotReach(ApiStatus status) =>
            status == ApiStatus.Unreachable || status == ApiStatus.ServerError || status == ApiStatus.RateLimited;

        StartOutcome NeedsLogin(string why)
        {
            log.Info("Start: " + why + "; a login is needed");
            return new StartOutcome.NeedsLogin();
        }

        StartOutcome PlayLocalCopy(SaveSession saves, ApiStatus why)
        {
            if (saves.Local.TryRead(out var gzip, out var meta))
            {
                log.Warning("Start: the server cannot be reached (" + why + "); playing the local copy offline");
                return new StartOutcome.Offline(TowerSource.FromGzip(gzip), meta, saves);
            }
            return new StartOutcome.CannotPlay("The server cannot be reached (" + why + ") and there is no local copy of this tower.");
        }

        /// <summary>The local copy as a source when it was never uploaded and follows the server's latest save.</summary>
        static TowerSource? UnuploadedCopyOn(LocalSaveStore local, DateTimeOffset? serverSavedAt)
        {
            if (!local.TryRead(out var gzip, out var meta)) return null;
            if (meta.Uploaded || meta.BasedOnServerSavedAt != serverSavedAt) return null;
            return TowerSource.FromGzip(gzip);
        }

        /// <summary>
        /// A local copy that was never uploaded and loses to the server's save is renamed to a
        /// conflict file before the new tower's first save writes over it. False if that failed.
        /// </summary>
        bool KeepLosingCopy(LocalSaveStore local, out string? conflict)
        {
            conflict = null;
            if (!local.TryRead(out _, out var meta) || meta.Uploaded) return true;
            try
            {
                conflict = local.KeepAsConflict(WallClock());
            }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException || error is InvalidOperationException)
            {
                log.Error("Start: could not keep the unuploaded local copy as a conflict file: " + error.Message);
                return false;
            }
            log.Warning("Start: the local copy was never uploaded and the server has another save; it was kept as " + conflict);
            return true;
        }

        StartOutcome Done(StartOutcome.Online outcome, double started)
        {
            log.Info("Start: online after " + (clock.NowMs - started).ToString("0", CultureInfo.InvariantCulture) + " ms, "
                + (outcome.ServerSavedAt == null ? "no server save" : "server save of " + Stamp(outcome.ServerSavedAt.Value)));
            return outcome;
        }

        static string Stamp(DateTimeOffset time) => time.ToString("o", CultureInfo.InvariantCulture);
    }
}

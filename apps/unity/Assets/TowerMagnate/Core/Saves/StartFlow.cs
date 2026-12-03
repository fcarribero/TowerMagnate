using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Decides what the client plays at start, and what an offline session does once the server
    /// answers again. Talks to the server and reads the local copy; never touches the live state
    /// and never throws for a server or disk problem. Safe to call from any thread, one call at a time.
    /// </summary>
    public sealed class StartFlow
    {
        readonly TowerApi? api;
        readonly SessionStore sessions;
        readonly Func<long, LocalSaveStore> localFor;
        readonly IMillisClock clock;
        readonly ILog log;
        long userId;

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
        public long UserId => Interlocked.Read(ref userId);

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
            api.Token = session.Token;

            if (session.UserId == 0)
            {
                var me = await api.MeAsync(ct).ConfigureAwait(false);
                if (me.Status == ApiStatus.NotLoggedIn) return NeedsLogin("the server refused the session token");
                if (!me.IsOk) return new StartOutcome.CannotPlay("The server cannot be reached to check the session (" + me.Status + "), and no user is known for a local copy.");
                session = new Session(session.Token, me.Value!.UserId, me.Value.Username);
                if (!sessions.Save(session)) log.Warning("Start: could not save the session; it lasts for this run only");
            }
            Interlocked.Exchange(ref userId, session.UserId);

            var play = await api.PlayAsync(ct).ConfigureAwait(false);
            if (play.Status == ApiStatus.NotLoggedIn) return NeedsLogin("the server refused the session");
            if (CannotReach(play.Status)) return PlayLocalCopy(session.UserId, play.Status);
            if (!play.IsOk) return new StartOutcome.CannotPlay("The server refused to start the tower (" + play.Status + ").");

            var info = play.Value!;
            var serverSavedAt = info.Save?.SavedAt;
            var local = UnuploadedCopyOn(session.UserId, serverSavedAt);
            if (local != null)
            {
                log.Info("Start: the local copy was not uploaded and follows the server's latest save; playing it");
                return Done(new StartOutcome.Online(local, info.Token, serverSavedAt, fromLocalCopy: true), started);
            }
            if (info.Save == null)
            {
                return Done(new StartOutcome.Online(TowerSource.New(info.Seed), info.Token, null), started);
            }

            var download = await api.GetSaveAsync(ct).ConfigureAwait(false);
            if (download.Status == ApiStatus.NoSave)
            {
                // Reset between the two calls: the tower starts again from its seed.
                return Done(new StartOutcome.Online(TowerSource.New(info.Seed), info.Token, null), started);
            }
            if (download.Status == ApiStatus.NotLoggedIn) return NeedsLogin("the server refused the session");
            if (CannotReach(download.Status)) return PlayLocalCopy(session.UserId, download.Status);
            if (!download.IsOk) return new StartOutcome.CannotPlay("Could not download the tower (" + download.Status + ").");
            var save = download.Value!;
            return Done(new StartOutcome.Online(TowerSource.FromGzip(save.Gzip), info.Token, save.SavedAt), started);
        }

        /// <summary>
        /// Simulation thread's save worker: called by SaveCoordinator while offline. Gets a new play
        /// token, then compares the server's latest savedAt with the one the local copy follows.
        /// </summary>
        public async Task<ReconnectOutcome> ReconnectAsync(LocalSaveMeta local, CancellationToken ct)
        {
            if (local == null) throw new ArgumentNullException(nameof(local));
            if (api == null) return new ReconnectOutcome.Failed(ApiStatus.Unreachable);

            var play = await api.PlayAsync(ct).ConfigureAwait(false);
            if (!play.IsOk) return new ReconnectOutcome.Failed(play.Status);
            var info = play.Value!;
            var serverSavedAt = info.Save?.SavedAt;
            if (serverSavedAt == local.BasedOnServerSavedAt)
            {
                log.Info("Reconnected: the server has the save the local copy follows; uploading the tower");
                return new ReconnectOutcome.UploadLocal(info.Token);
            }

            var download = await api.GetSaveAsync(ct).ConfigureAwait(false);
            if (!download.IsOk) return new ReconnectOutcome.Failed(download.Status);
            string conflict;
            try
            {
                conflict = localFor(UserId).KeepAsConflict(WallClock());
            }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException || error is InvalidOperationException)
            {
                // Without a kept copy the server save must not replace the tower: try again later.
                log.Error("Reconnected, but could not keep the local copy as a conflict file: " + error.Message);
                return new ReconnectOutcome.Failed(ApiStatus.ServerError);
            }
            log.Warning("Reconnected: the server has a newer save (" + Stamp(download.Value!.SavedAt) + "); the local copy was kept as " + conflict);
            return new ReconnectOutcome.ServerWins(TowerSource.FromGzip(download.Value.Gzip), info.Token, conflict, download.Value.SavedAt);
        }

        static bool CannotReach(ApiStatus status) =>
            status == ApiStatus.Unreachable || status == ApiStatus.ServerError || status == ApiStatus.RateLimited;

        StartOutcome NeedsLogin(string why)
        {
            log.Info("Start: " + why + "; a login is needed");
            return new StartOutcome.NeedsLogin();
        }

        StartOutcome PlayLocalCopy(long user, ApiStatus why)
        {
            if (localFor(user).TryRead(out var gzip, out var meta))
            {
                log.Warning("Start: the server cannot be reached (" + why + "); playing the local copy offline");
                return new StartOutcome.Offline(TowerSource.FromGzip(gzip), meta);
            }
            return new StartOutcome.CannotPlay("The server cannot be reached (" + why + ") and there is no local copy of this tower.");
        }

        /// <summary>The local copy as a source when it was never uploaded and follows the server's latest save.</summary>
        TowerSource? UnuploadedCopyOn(long user, DateTimeOffset? serverSavedAt)
        {
            if (!localFor(user).TryRead(out var gzip, out var meta)) return null;
            if (meta.Uploaded || meta.BasedOnServerSavedAt != serverSavedAt) return null;
            return TowerSource.FromGzip(gzip);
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

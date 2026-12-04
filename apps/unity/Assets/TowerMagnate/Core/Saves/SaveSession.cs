using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One start's save session: its own TowerApi (and so its own session token), user id and
    /// local copy. A later start makes a new SaveSession, so work still running for this one
    /// (an upload, a reconnect) can only reach this session's server token and folder.
    /// </summary>
    public sealed class SaveSession
    {
        readonly ILog log;

        /// <summary>Test hook: the wall clock for the conflict file name.</summary>
        internal Func<DateTimeOffset> WallClock = () => DateTimeOffset.UtcNow;

        public SaveSession(TowerApi api, long userId, string? username, LocalSaveStore local, ILog log, bool developer = false)
        {
            Developer = developer;
            Api = api ?? throw new ArgumentNullException(nameof(api));
            UserId = userId;
            Username = username;
            Local = local ?? throw new ArgumentNullException(nameof(local));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public TowerApi Api { get; }
        public long UserId { get; }
        public string? Username { get; }
        public LocalSaveStore Local { get; }

        /// <summary>The session's developer flag, as the start resolved it (from session.json, or the server's me answer for an env token).</summary>
        public bool Developer { get; }

        /// <summary>
        /// Simulation thread's save worker: called by SaveCoordinator while offline. Gets a new play
        /// token, then compares the server's latest savedAt with the one the local copy follows.
        /// When the server wins, the local copy (if any) is renamed to a conflict file and the
        /// coordinator writes the live tower over it before the tower is replaced.
        /// </summary>
        public async Task<ReconnectOutcome> ReconnectAsync(LocalSaveMeta local, CancellationToken ct)
        {
            if (local == null) throw new ArgumentNullException(nameof(local));

            var play = await Api.PlayAsync(ct).ConfigureAwait(false);
            if (!play.IsOk) return new ReconnectOutcome.Failed(play.Status);
            var info = play.Value!;
            var serverSavedAt = info.Save?.SavedAt;
            if (serverSavedAt == local.BasedOnServerSavedAt)
            {
                log.Info("Reconnected: the server has the save the local copy follows; uploading the tower");
                return new ReconnectOutcome.UploadLocal(info.Token);
            }

            var download = await Api.GetSaveAsync(ct).ConfigureAwait(false);
            if (!download.IsOk) return new ReconnectOutcome.Failed(download.Status);
            string conflict;
            try
            {
                conflict = Local.HasSave ? Local.KeepAsConflict(WallClock()) : Local.ConflictPath(WallClock());
            }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException || error is InvalidOperationException)
            {
                // Without a kept copy the server save must not replace the tower: try again later.
                log.Error("Reconnected, but could not keep the local copy as a conflict file: " + error.Message);
                return new ReconnectOutcome.Failed(ApiStatus.ServerError);
            }
            log.Warning("Reconnected: the server has a newer save (" + download.Value!.SavedAt.ToString("o", CultureInfo.InvariantCulture)
                + "); the tower is kept as " + conflict);
            return new ReconnectOutcome.ServerWins(TowerSource.FromGzip(download.Value.Gzip), info.Token, conflict, download.Value.SavedAt);
        }
    }
}

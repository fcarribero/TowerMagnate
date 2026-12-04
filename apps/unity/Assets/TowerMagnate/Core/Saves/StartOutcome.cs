using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>How StartFlow.StartAsync ended: what the client can play, if anything.</summary>
    public abstract class StartOutcome
    {
        StartOutcome() { }

        /// <summary>
        /// True when the start got a new play token from the server (play succeeded) before it ended.
        /// The server then refuses the uploads of an older session of the same user: its token is stale.
        /// </summary>
        public bool TokenIssued { get; internal set; }

        /// <summary>The user the play token was issued for, when TokenIssued; 0 otherwise.</summary>
        public long UserId { get; internal set; }

        /// <summary>The server answered: play this tower and save it with this play token.</summary>
        public sealed class Online : StartOutcome
        {
            public TowerSource Source { get; }
            public string PlayToken { get; }
            /// <summary>The savedAt of the server save the tower comes from, or null for a new tower.</summary>
            public DateTimeOffset? ServerSavedAt { get; }
            /// <summary>
            /// True when the tower is the local copy: it was never uploaded and it follows the server's
            /// latest save, so it is newer. The caller saves it at once.
            /// </summary>
            public bool FromLocalCopy { get; }
            /// <summary>The session this tower is saved in: its API, user and local copy. Null only in hand-made outcomes.</summary>
            public SaveSession? Session { get; }
            /// <summary>Where an unuploaded local copy that lost to the server save was kept, or null.</summary>
            public string? ConflictPath { get; }

            public Online(TowerSource source, string playToken, DateTimeOffset? serverSavedAt, bool fromLocalCopy = false,
                SaveSession? session = null, string? conflictPath = null)
            {
                Source = source ?? throw new ArgumentNullException(nameof(source));
                PlayToken = playToken ?? throw new ArgumentNullException(nameof(playToken));
                ServerSavedAt = serverSavedAt;
                FromLocalCopy = fromLocalCopy;
                Session = session;
                ConflictPath = conflictPath;
            }
        }

        /// <summary>The server could not be reached: play the local copy and reconnect later.</summary>
        public sealed class Offline : StartOutcome
        {
            public TowerSource FromLocal { get; }
            public LocalSaveMeta Meta { get; }
            /// <summary>The session this tower is saved in; its ReconnectAsync is the coordinator's Reconnect.</summary>
            public SaveSession? Session { get; }

            public Offline(TowerSource fromLocal, LocalSaveMeta meta, SaveSession? session = null)
            {
                FromLocal = fromLocal ?? throw new ArgumentNullException(nameof(fromLocal));
                Meta = meta ?? throw new ArgumentNullException(nameof(meta));
                Session = session;
            }
        }

        /// <summary>No session, no server configured, or the server refused the session.</summary>
        public sealed class NeedsLogin : StartOutcome
        {
            public NeedsLogin() { }
        }

        /// <summary>Nothing to play: Reason says why, Status is the API status behind it when there is one.</summary>
        public sealed class CannotPlay : StartOutcome
        {
            public CannotPlayReason Reason { get; }
            public ApiStatus? Status { get; }

            public CannotPlay(CannotPlayReason reason, ApiStatus? status)
            {
                Reason = reason;
                Status = status;
            }
        }
    }

    /// <summary>How a reconnect from an offline session ended.</summary>
    public abstract class ReconnectOutcome
    {
        ReconnectOutcome() { }

        /// <summary>The server's latest save is the one the local copy follows: upload the live tower with this token.</summary>
        public sealed class UploadLocal : ReconnectOutcome
        {
            public string PlayToken { get; }

            public UploadLocal(string playToken)
            {
                PlayToken = playToken ?? throw new ArgumentNullException(nameof(playToken));
            }
        }

        /// <summary>
        /// The server has a newer save. It replaces the tower once the coordinator has written the
        /// live tower to ConflictPath (the local copy, if any, was renamed there first).
        /// ServerSavedAt is the savedAt of the server save.
        /// </summary>
        public sealed class ServerWins : ReconnectOutcome
        {
            public TowerSource FromServer { get; }
            public string PlayToken { get; }
            public string ConflictPath { get; }
            public DateTimeOffset? ServerSavedAt { get; }

            public ServerWins(TowerSource fromServer, string playToken, string conflictPath, DateTimeOffset? serverSavedAt = null)
            {
                FromServer = fromServer ?? throw new ArgumentNullException(nameof(fromServer));
                PlayToken = playToken ?? throw new ArgumentNullException(nameof(playToken));
                ConflictPath = conflictPath ?? throw new ArgumentNullException(nameof(conflictPath));
                ServerSavedAt = serverSavedAt;
            }
        }

        /// <summary>The reconnect did not get through; Status says why. The coordinator tries again later.</summary>
        public sealed class Failed : ReconnectOutcome
        {
            public ApiStatus Status { get; }

            public Failed(ApiStatus status)
            {
                Status = status;
            }
        }
    }
}

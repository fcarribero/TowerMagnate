using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>How StartFlow.StartAsync ended: what the client can play, if anything.</summary>
    public abstract class StartOutcome
    {
        StartOutcome() { }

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

            public Online(TowerSource source, string playToken, DateTimeOffset? serverSavedAt, bool fromLocalCopy = false)
            {
                Source = source ?? throw new ArgumentNullException(nameof(source));
                PlayToken = playToken ?? throw new ArgumentNullException(nameof(playToken));
                ServerSavedAt = serverSavedAt;
                FromLocalCopy = fromLocalCopy;
            }
        }

        /// <summary>The server could not be reached: play the local copy and reconnect later.</summary>
        public sealed class Offline : StartOutcome
        {
            public TowerSource FromLocal { get; }
            public LocalSaveMeta Meta { get; }

            public Offline(TowerSource fromLocal, LocalSaveMeta meta)
            {
                FromLocal = fromLocal ?? throw new ArgumentNullException(nameof(fromLocal));
                Meta = meta ?? throw new ArgumentNullException(nameof(meta));
            }
        }

        /// <summary>No session, no server configured, or the server refused the session.</summary>
        public sealed class NeedsLogin : StartOutcome
        {
            public NeedsLogin() { }
        }

        /// <summary>Nothing to play: no server answer and no local copy.</summary>
        public sealed class CannotPlay : StartOutcome
        {
            public string Reason { get; }

            public CannotPlay(string reason)
            {
                Reason = reason ?? throw new ArgumentNullException(nameof(reason));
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
        /// The server has a newer save. It replaces the tower; the local copy was renamed to
        /// ConflictPath. ServerSavedAt is the savedAt of the server save.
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

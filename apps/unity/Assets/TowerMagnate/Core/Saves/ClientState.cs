namespace TowerMagnate.Client.Core
{
    /// <summary>Why a start gave nothing to play. The UI maps each to a string key, the console to an English sentence.</summary>
    public enum CannotPlayReason
    {
        /// <summary>The server could not be reached to check a token-only session, so no user is known for a local copy.</summary>
        NoUserForLocalCopy,
        /// <summary>The server refused to start the tower for a reason other than the session.</summary>
        PlayRefused,
        /// <summary>The server's save could not be downloaded.</summary>
        DownloadFailed,
        /// <summary>The server could not be reached and there is no local copy of the tower.</summary>
        NoServerNoLocalCopy,
        /// <summary>An unuploaded local copy lost to the server's save and could not be kept as a conflict file.</summary>
        ConflictNotKept,
        /// <summary>The start threw; the log has the error.</summary>
        StartFailed,
        /// <summary>The game is quitting.</summary>
        Quitting,
    }

    /// <summary>What the client shows as a whole: the start, the login, the game, or a blocker.</summary>
    public enum ClientPhase
    {
        /// <summary>The start flow runs.</summary>
        Connecting,
        /// <summary>No session, the server refused it, or the player logged out.</summary>
        NeedsLogin,
        /// <summary>A tower is being loaded.</summary>
        Loading,
        /// <summary>A tower runs and saves to the server, or runs local-only.</summary>
        Playing,
        /// <summary>A tower runs from the local copy while the server cannot be reached.</summary>
        Offline,
        /// <summary>The tower was opened on another computer; it is frozen.</summary>
        Stale,
        /// <summary>The server ended the session while the tower ran.</summary>
        SessionLost,
        /// <summary>The start gave nothing to play: Reason says why.</summary>
        CannotPlay,
        /// <summary>The tower failed to load or run; the log has the error.</summary>
        Failed,
    }

    /// <summary>The client's state, read on the main thread. Immutable: a change makes a new instance.</summary>
    public sealed class ClientState
    {
        static readonly ClientState[] Plain = MakePlain();

        public ClientPhase Phase { get; }

        /// <summary>Set only for CannotPlay.</summary>
        public CannotPlayReason? Reason { get; }

        /// <summary>The API status behind a CannotPlay, when a server answer (or its absence) caused it.</summary>
        public ApiStatus? Status { get; }

        ClientState(ClientPhase phase, CannotPlayReason? reason, ApiStatus? status)
        {
            Phase = phase;
            Reason = reason;
            Status = status;
        }

        /// <summary>The state of a phase without a reason. The same instance each time.</summary>
        public static ClientState Of(ClientPhase phase) => Plain[(int)phase];

        public static ClientState CannotPlay(CannotPlayReason reason, ApiStatus? status) =>
            new ClientState(ClientPhase.CannotPlay, reason, status);

        public bool SameAs(ClientState? other) =>
            other != null && other.Phase == Phase && other.Reason == Reason && other.Status == Status;

        public override string ToString() =>
            Reason == null ? Phase.ToString() : Phase + " (" + Reason + (Status == null ? "" : ", " + Status) + ")";

        static ClientState[] MakePlain()
        {
            var phases = (ClientPhase[])System.Enum.GetValues(typeof(ClientPhase));
            var states = new ClientState[phases.Length];
            foreach (var phase in phases) states[(int)phase] = new ClientState(phase, null, null);
            return states;
        }
    }

    public enum ClientNoticeKind
    {
        /// <summary>The start played the local copy because the server could not be reached.</summary>
        Offline,
        /// <summary>An unuploaded local copy lost to the server's save and was kept at Path.</summary>
        ConflictKept,
        /// <summary>The server had a newer save; the tower that ran was kept at Path.</summary>
        ServerWon,
        /// <summary>A new tower could not be started; the old one plays on.</summary>
        NewTowerFailed,
    }

    /// <summary>A one-time message for the player, raised on the main thread.</summary>
    public sealed class ClientNotice
    {
        public ClientNoticeKind Kind { get; }

        /// <summary>The file a tower was kept in, for ConflictKept and ServerWon.</summary>
        public string? Path { get; }

        public ClientNotice(ClientNoticeKind kind, string? path = null)
        {
            Kind = kind;
            Path = path;
        }
    }
}

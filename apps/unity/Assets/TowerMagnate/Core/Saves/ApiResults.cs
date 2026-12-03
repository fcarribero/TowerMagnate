using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>How a call to the server ended, from the client's side.</summary>
    public enum ApiStatus
    {
        Ok,
        NotLoggedIn,
        NoTower,
        NoSave,
        Invalid,
        Stale,
        Unsupported,
        TooLarge,
        ResetNotConfirmed,
        RateLimited,
        Unreachable,
        ServerError,
        UsernameTaken,
    }

    /// <summary>What a save upload came to. Rejected (400, 413) is not retried until the next scheduled save.</summary>
    public enum UploadOutcome
    {
        Saved,
        Failed,
        Stale,
        Unauthenticated,
        Rejected,
    }

    /// <summary>The outcome of a call with no value. Code is the server's code string, or null when it sent none.</summary>
    public class ApiResult
    {
        public readonly ApiStatus Status;
        public readonly string? Code;
        /// <summary>The HTTP status, or 0 when no answer came.</summary>
        public readonly int HttpStatus;

        public bool IsOk => Status == ApiStatus.Ok;

        public ApiResult(ApiStatus status, string? code, int httpStatus)
        {
            Status = status;
            Code = code;
            HttpStatus = httpStatus;
        }
    }

    /// <summary>The outcome of a call with a value. Value is meaningful only when Status is Ok.</summary>
    public sealed class ApiResult<T> : ApiResult
    {
        public readonly T? Value;

        public ApiResult(ApiStatus status, string? code, int httpStatus, T? value = default)
            : base(status, code, httpStatus)
        {
            Value = value;
        }
    }

    /// <summary>Answer of POST /api/v2/tower/play.</summary>
    public sealed class PlayInfo
    {
        public readonly string Token;
        public readonly uint Seed;
        public readonly SaveInfo? Save;

        public PlayInfo(string token, uint seed, SaveInfo? save)
        {
            Token = token;
            Seed = seed;
            Save = save;
        }
    }

    /// <summary>The latest save as the play answer describes it.</summary>
    public sealed class SaveInfo
    {
        public readonly int SchemaVersion;
        public readonly DateTimeOffset SavedAt;
        public readonly long Bytes;

        public SaveInfo(int schemaVersion, DateTimeOffset savedAt, long bytes)
        {
            SchemaVersion = schemaVersion;
            SavedAt = savedAt;
            Bytes = bytes;
        }
    }

    /// <summary>A downloaded save: the gzip bytes as stored and the headers that describe them.</summary>
    public sealed class SaveDownload
    {
        public readonly byte[] Gzip;
        public readonly int SchemaVersion;
        public readonly DateTimeOffset SavedAt;

        public SaveDownload(byte[] gzip, int schemaVersion, DateTimeOffset savedAt)
        {
            Gzip = gzip;
            SchemaVersion = schemaVersion;
            SavedAt = savedAt;
        }
    }
}

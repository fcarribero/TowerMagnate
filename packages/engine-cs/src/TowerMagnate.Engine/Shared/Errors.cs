using System;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>
    /// Port of errors.ts: every reason the engine can give for rejecting a command. The codes are part
    /// of the wire protocol, so they stay the TS strings.
    /// </summary>
    public static class ErrorCodes
    {
        public const string InvalidCommand = "INVALID_COMMAND";
        public const string NegativeBalance = "NEGATIVE_BALANCE";
        public const string InsufficientFunds = "INSUFFICIENT_FUNDS";
        public const string StarLocked = "STAR_LOCKED";
        public const string BombEventActive = "BOMB_EVENT_ACTIVE";
        public const string LimitReached = "LIMIT_REACHED";
        public const string CarLimit = "CAR_LIMIT";
        public const string LastCar = "LAST_CAR";
        public const string OutOfBounds = "OUT_OF_BOUNDS";
        public const string LevelReserved = "LEVEL_RESERVED";
        public const string LobbyLevelOnly = "LOBBY_LEVEL_ONLY";
        public const string LobbyFloorNotAllowed = "LOBBY_FLOOR_NOT_ALLOWED";
        public const string AboveGroundOnly = "ABOVE_GROUND_ONLY";
        public const string BasementOnly = "BASEMENT_ONLY";
        public const string CathedralLevelOnly = "CATHEDRAL_LEVEL_ONLY";
        public const string CathedralPosition = "CATHEDRAL_POSITION";
        public const string SubwayPosition = "SUBWAY_POSITION";
        public const string SpansGround = "SPANS_GROUND";
        public const string ExpressStopNotAllowed = "EXPRESS_STOP_NOT_ALLOWED";
        public const string CellOccupied = "CELL_OCCUPIED";
        public const string NothingToBuild = "NOTHING_TO_BUILD";
        public const string NoSupport = "NO_SUPPORT";
        public const string NoFloor = "NO_FLOOR";
        public const string TransportLanding = "TRANSPORT_LANDING";
        public const string LobbyHeightMismatch = "LOBBY_HEIGHT_MISMATCH";
        public const string LobbyNotContiguous = "LOBBY_NOT_CONTIGUOUS";
        public const string ShaftTooTall = "SHAFT_TOO_TALL";
        public const string ShaftTooClose = "SHAFT_TOO_CLOSE";
        public const string StairsTooClose = "STAIRS_TOO_CLOSE";
        public const string RecyclingNotAdjacent = "RECYCLING_NOT_ADJACENT";
        public const string MainLobbyProtected = "MAIN_LOBBY_PROTECTED";
        public const string MainLobbyCovered = "MAIN_LOBBY_COVERED";
        public const string MainLobbyInner = "MAIN_LOBBY_INNER";
        public const string SupportsStructure = "SUPPORTS_STRUCTURE";
        public const string ShaftInUse = "SHAFT_IN_USE";
        public const string NothingToDemolish = "NOTHING_TO_DEMOLISH";
        public const string UnknownEntity = "UNKNOWN_ENTITY";
        public const string PriceLocked = "PRICE_LOCKED";
        public const string NotPriced = "NOT_PRICED";
        public const string NotACinema = "NOT_A_CINEMA";
        public const string EventExpired = "EVENT_EXPIRED";
        public const string InvalidChoice = "INVALID_CHOICE";
        public const string FollowLimit = "FOLLOW_LIMIT";
        public const string InvalidSchedule = "INVALID_SCHEDULE";
        public const string InspectLimit = "INSPECT_LIMIT";
        public const string CondoOwned = "CONDO_OWNED";
        public const string PriceChanged = "PRICE_CHANGED";
        public const string RooftopOnly = "ROOFTOP_ONLY";

        /// <summary>ERROR_CODES, in protocol order.</summary>
        public static readonly string[] All =
        {
            InvalidCommand,
            NegativeBalance,
            InsufficientFunds,
            StarLocked,
            BombEventActive,
            LimitReached,
            CarLimit,
            LastCar,
            OutOfBounds,
            LevelReserved,
            LobbyLevelOnly,
            LobbyFloorNotAllowed,
            AboveGroundOnly,
            BasementOnly,
            CathedralLevelOnly,
            CathedralPosition,
            SubwayPosition,
            SpansGround,
            ExpressStopNotAllowed,
            CellOccupied,
            NothingToBuild,
            NoSupport,
            NoFloor,
            TransportLanding,
            LobbyHeightMismatch,
            LobbyNotContiguous,
            ShaftTooTall,
            ShaftTooClose,
            StairsTooClose,
            RecyclingNotAdjacent,
            MainLobbyProtected,
            MainLobbyCovered,
            MainLobbyInner,
            SupportsStructure,
            ShaftInUse,
            NothingToDemolish,
            UnknownEntity,
            PriceLocked,
            NotPriced,
            NotACinema,
            EventExpired,
            InvalidChoice,
            FollowLimit,
            InvalidSchedule,
            InspectLimit,
            CondoOwned,
            PriceChanged,
            RooftopOnly,
        };

        public static bool IsErrorCode(string? value) => value != null && Array.IndexOf(All, value) >= 0;
    }
}

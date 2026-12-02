using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>A cell range on one level, from column x0 to x1 inclusive (protocol `CellRange`).</summary>
    public class CellRange
    {
        public double Level { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
    }

    /// <summary>
    /// Something the engine reports, tagged by `type`. Events caused by a player command carry that
    /// command's id; where TS has the same type with and without `commandId`, the field is optional.
    /// </summary>
    [JsonConverter(typeof(EngineEventConverter))]
    public abstract class EngineEvent
    {
        protected EngineEvent(string type)
        {
            Type = type;
        }

        [JsonProperty("type", Order = -2)]
        public string Type { get; }

        [JsonProperty(Order = -1)]
        public double Step { get; set; }
    }

    /// <summary>
    /// An event type a command handler may report (TS `CommandEvent`): the step pipeline stamps it
    /// with the step and the command's id.
    /// </summary>
    public interface ICommandEvent
    {
        string? CommandId { get; set; }
    }

    public sealed class UnitRenamedEvent : EngineEvent, ICommandEvent
    {
        public UnitRenamedEvent() : base("unitRenamed") { }
        public string CommandId { get; set; } = "";
        string? ICommandEvent.CommandId { get => CommandId; set => CommandId = value ?? ""; }
        public string UnitId { get; set; } = "";
        public string? Name { get; set; }
    }

    public sealed class LeaseSignedEvent : EngineEvent
    {
        public LeaseSignedEvent() : base("leaseSigned") { }
        public string UnitId { get; set; } = "";
    }

    public sealed class LeaseRenewedEvent : EngineEvent
    {
        public LeaseRenewedEvent() : base("leaseRenewed") { }
        public string UnitId { get; set; } = "";
    }

    public sealed class LeaseEndedEvent : EngineEvent
    {
        public LeaseEndedEvent() : base("leaseEnded") { }
        public string UnitId { get; set; } = "";
    }

    public sealed class CondoSoldEvent : EngineEvent
    {
        public CondoSoldEvent() : base("condoSold") { }
        public string UnitId { get; set; } = "";
    }

    public sealed class CondoVacatedEvent : EngineEvent
    {
        public CondoVacatedEvent() : base("condoVacated") { }
        public string UnitId { get; set; } = "";
    }

    public sealed class RideFinishedEvent : EngineEvent
    {
        public RideFinishedEvent() : base("rideFinished") { }
        public string Person { get; set; } = "";
        public string ShaftId { get; set; } = "";
        public double CarIndex { get; set; }
        public double Level { get; set; }
        public double WaitSteps { get; set; }
        public double RideSteps { get; set; }
    }

    public sealed class TripFinishedEvent : EngineEvent
    {
        public TripFinishedEvent() : base("tripFinished") { }
        public string Person { get; set; } = "";
        public bool Arrived { get; set; }
    }

    public sealed class RouteSearchFailedEvent : EngineEvent
    {
        public RouteSearchFailedEvent() : base("routeSearchFailed") { }
        public string Person { get; set; } = "";
    }

    /// <summary>Money that moved because of one unit: positive is income, negative is spent or lost.</summary>
    public sealed class UnitMoneyEvent : EngineEvent, ICommandEvent
    {
        public UnitMoneyEvent() : base("unitMoney") { }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? CommandId { get; set; }
        public string UnitId { get; set; } = "";
        public double Amount { get; set; }
        /// <summary>A protocol `MoneyReason`, such as "rent".</summary>
        public string Reason { get; set; } = "";
    }

    public sealed class HotelCheckInEvent : EngineEvent
    {
        public HotelCheckInEvent() : base("hotelCheckIn") { }
        public string UnitId { get; set; } = "";
        public double Nights { get; set; }
    }

    public sealed class HotelCheckOutEvent : EngineEvent
    {
        public HotelCheckOutEvent() : base("hotelCheckOut") { }
        public string UnitId { get; set; } = "";
        public double Nights { get; set; }
        public double Paid { get; set; }
    }

    public sealed class RoomStateChangedEvent : EngineEvent
    {
        public RoomStateChangedEvent() : base("roomStateChanged") { }
        public string UnitId { get; set; } = "";
        public string State { get; set; } = "";
    }

    public sealed class StarsChangedEvent : EngineEvent
    {
        public StarsChangedEvent() : base("starsChanged") { }
        public double Stars { get; set; }
        public List<string> Unlocked { get; set; } = new List<string>();
    }

    public sealed class WeddingCompletedEvent : EngineEvent
    {
        public WeddingCompletedEvent() : base("weddingCompleted") { }
    }

    public sealed class DecisionOpenedEvent : EngineEvent
    {
        public DecisionOpenedEvent() : base("decisionOpened") { }
        public string EventId { get; set; } = "";
        /// <summary>"bomb" or "fire".</summary>
        public string Kind { get; set; } = "";
        public double DeadlineStep { get; set; }
        public List<string> Options { get; set; } = new List<string>();
    }

    public sealed class DecisionClosedEvent : EngineEvent, ICommandEvent
    {
        public DecisionClosedEvent() : base("decisionClosed") { }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? CommandId { get; set; }
        public string EventId { get; set; } = "";
        public string Choice { get; set; } = "";
    }

    public sealed class TreasureFoundEvent : EngineEvent, ICommandEvent
    {
        public TreasureFoundEvent() : base("treasureFound") { }
        public string CommandId { get; set; } = "";
        string? ICommandEvent.CommandId { get => CommandId; set => CommandId = value ?? ""; }
        public double Level { get; set; }
        public double Amount { get; set; }
    }

    /// <summary>A news line: its text key, the unit it is about and its placeholder values.</summary>
    public sealed class NewsEvent : EngineEvent, ICommandEvent
    {
        public NewsEvent() : base("news") { }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? CommandId { get; set; }
        public string Key { get; set; } = "";
        public string? UnitId { get; set; }
        public NoticeParams Params { get; set; } = new NoticeParams();
    }

    public sealed class DisasterEvent : EngineEvent
    {
        public DisasterEvent() : base("disaster") { }
        /// <summary>"bomb" or "fire".</summary>
        public string Kind { get; set; } = "";
        public List<CellRange> Cells { get; set; } = new List<CellRange>();
    }

    public sealed class EngineEventConverter : TaggedUnionConverter<EngineEvent>
    {
        public EngineEventConverter() : base("type", new Dictionary<string, Type>
        {
            ["unitRenamed"] = typeof(UnitRenamedEvent),
            ["leaseSigned"] = typeof(LeaseSignedEvent),
            ["leaseRenewed"] = typeof(LeaseRenewedEvent),
            ["leaseEnded"] = typeof(LeaseEndedEvent),
            ["condoSold"] = typeof(CondoSoldEvent),
            ["condoVacated"] = typeof(CondoVacatedEvent),
            ["rideFinished"] = typeof(RideFinishedEvent),
            ["tripFinished"] = typeof(TripFinishedEvent),
            ["routeSearchFailed"] = typeof(RouteSearchFailedEvent),
            ["unitMoney"] = typeof(UnitMoneyEvent),
            ["hotelCheckIn"] = typeof(HotelCheckInEvent),
            ["hotelCheckOut"] = typeof(HotelCheckOutEvent),
            ["roomStateChanged"] = typeof(RoomStateChangedEvent),
            ["starsChanged"] = typeof(StarsChangedEvent),
            ["weddingCompleted"] = typeof(WeddingCompletedEvent),
            ["decisionOpened"] = typeof(DecisionOpenedEvent),
            ["decisionClosed"] = typeof(DecisionClosedEvent),
            ["treasureFound"] = typeof(TreasureFoundEvent),
            ["news"] = typeof(NewsEvent),
            ["disaster"] = typeof(DisasterEvent),
        })
        { }
    }
}

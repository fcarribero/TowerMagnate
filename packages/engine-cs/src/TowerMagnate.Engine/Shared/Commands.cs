using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>What a `demolish` command removes, tagged by `kind`.</summary>
    [JsonConverter(typeof(DemolishTargetConverter))]
    public abstract class DemolishTarget
    {
        protected DemolishTarget(string kind)
        {
            Kind = kind;
        }

        [JsonProperty("kind", Order = -2)]
        public string Kind { get; }
    }

    public sealed class DemolishUnit : DemolishTarget
    {
        public DemolishUnit() : base("unit") { }
        public string Id { get; set; } = "";
    }

    public sealed class DemolishTransport : DemolishTarget
    {
        public DemolishTransport() : base("transport") { }
        public string Id { get; set; } = "";
    }

    public sealed class DemolishShaft : DemolishTarget
    {
        public DemolishShaft() : base("shaft") { }
        public string Id { get; set; } = "";
    }

    public sealed class DemolishFloor : DemolishTarget
    {
        public DemolishFloor() : base("floor") { }
        public double Level { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
    }

    public sealed class DemolishLobby : DemolishTarget
    {
        public DemolishLobby() : base("lobby") { }
        public double Level { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
    }

    public sealed class DemolishRuins : DemolishTarget
    {
        public DemolishRuins() : base("ruins") { }
        public double Level { get; set; }
        public double X { get; set; }
    }

    public sealed class DemolishTargetConverter : TaggedUnionConverter<DemolishTarget>
    {
        public DemolishTargetConverter() : base("kind", new Dictionary<string, Type>
        {
            ["unit"] = typeof(DemolishUnit),
            ["transport"] = typeof(DemolishTransport),
            ["shaft"] = typeof(DemolishShaft),
            ["floor"] = typeof(DemolishFloor),
            ["lobby"] = typeof(DemolishLobby),
            ["ruins"] = typeof(DemolishRuins),
        })
        { }
    }

    /// <summary>A player command, tagged by `type` (protocol/commands.ts).</summary>
    [JsonConverter(typeof(CommandConverter))]
    public abstract class Command
    {
        protected Command(string type)
        {
            Type = type;
        }

        [JsonProperty("type", Order = -2)]
        public string Type { get; }
    }

    public sealed class BuildFloorCommand : Command
    {
        public BuildFloorCommand() : base("buildFloor") { }
        public double Level { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
    }

    public sealed class BuildLobbyCommand : Command
    {
        public BuildLobbyCommand() : base("buildLobby") { }
        public double Level { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
        public double Height { get; set; }
    }

    public sealed class BuildUnitCommand : Command
    {
        public BuildUnitCommand() : base("buildUnit") { }
        public string UnitType { get; set; } = "";
        public double X { get; set; }
        public double Level { get; set; }
    }

    public sealed class BuildTransportCommand : Command
    {
        public BuildTransportCommand() : base("buildTransport") { }
        public string TransportType { get; set; } = "";
        public double X { get; set; }
        public double Level { get; set; }
    }

    public sealed class BuildShaftCommand : Command
    {
        public BuildShaftCommand() : base("buildShaft") { }
        public string ShaftType { get; set; } = "";
        public double X { get; set; }
        public double Bottom { get; set; }
        public double Top { get; set; }
    }

    public sealed class AddCarCommand : Command
    {
        public AddCarCommand() : base("addCar") { }
        public string ShaftId { get; set; } = "";
        public double HomeLevel { get; set; }
    }

    public sealed class ResizeShaftCommand : Command
    {
        public ResizeShaftCommand() : base("resizeShaft") { }
        public string ShaftId { get; set; } = "";
        public double Bottom { get; set; }
        public double Top { get; set; }
    }

    public sealed class DemolishCommand : Command
    {
        public DemolishCommand() : base("demolish") { }
        public DemolishTarget Target { get; set; } = new DemolishRuins();
    }

    public sealed class RemoveCarCommand : Command
    {
        public RemoveCarCommand() : base("removeCar") { }
        public string ShaftId { get; set; } = "";
        public double CarIndex { get; set; }
    }

    public sealed class SetPriceCommand : Command
    {
        public SetPriceCommand() : base("setPrice") { }
        public string UnitId { get; set; } = "";
        public double Price { get; set; }
    }

    public sealed class SetListedCommand : Command
    {
        public SetListedCommand() : base("setListed") { }
        public string UnitId { get; set; } = "";
        public bool Listed { get; set; }
    }

    public sealed class BuyBackCondoCommand : Command
    {
        public BuyBackCondoCommand() : base("buyBackCondo") { }
        public string UnitId { get; set; } = "";
        public double Price { get; set; }
    }

    public sealed class BuyUpgradeCommand : Command
    {
        public BuyUpgradeCommand() : base("buyUpgrade") { }
        /// <summary>A unit id or a lobby id such as `l1x40`.</summary>
        public string UnitId { get; set; } = "";
        public string UpgradeId { get; set; } = "";
    }

    public sealed class SetSitePriorityCommand : Command
    {
        public SetSitePriorityCommand() : base("setSitePriority") { }
        public string UnitId { get; set; } = "";
        public bool Priority { get; set; }
    }

    public sealed class SetVenueEnabledCommand : Command
    {
        public SetVenueEnabledCommand() : base("setVenueEnabled") { }
        public string UnitId { get; set; } = "";
        public bool Enabled { get; set; }
    }

    public sealed class SetVenueHoursCommand : Command
    {
        public SetVenueHoursCommand() : base("setVenueHours") { }
        public string UnitId { get; set; } = "";
        public double Open { get; set; }
        public double Close { get; set; }
    }

    public sealed class SetShaftEnabledCommand : Command
    {
        public SetShaftEnabledCommand() : base("setShaftEnabled") { }
        public string ShaftId { get; set; } = "";
        public bool Enabled { get; set; }
    }

    public sealed class ConfigureShaftCommand : Command
    {
        public ConfigureShaftCommand() : base("configureShaft") { }
        public string ShaftId { get; set; } = "";
        public List<double> Stops { get; set; } = new List<double>();
        public List<double> CarHomes { get; set; } = new List<double>();
        public ShaftSchedule Schedule { get; set; } = new ShaftSchedule();
    }

    public sealed class AnswerEventCommand : Command
    {
        public AnswerEventCommand() : base("answerEvent") { }
        public string EventId { get; set; } = "";
        public string Choice { get; set; } = "";
    }

    public sealed class ChangeFilmCommand : Command
    {
        public ChangeFilmCommand() : base("changeFilm") { }
        public string UnitId { get; set; } = "";
    }

    public sealed class RenameUnitCommand : Command
    {
        public RenameUnitCommand() : base("renameUnit") { }
        public string UnitId { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class RenamePersonCommand : Command
    {
        public RenamePersonCommand() : base("renamePerson") { }
        public string PersonId { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class FollowPersonCommand : Command
    {
        public FollowPersonCommand() : base("followPerson") { }
        public string PersonId { get; set; } = "";
    }

    public sealed class UnfollowPersonCommand : Command
    {
        public UnfollowPersonCommand() : base("unfollowPerson") { }
        public string PersonId { get; set; } = "";
    }

    public sealed class AcceptStarsCommand : Command
    {
        public AcceptStarsCommand() : base("acceptStars") { }
    }

    /// <summary>Borrows from the bank, in whole steps of LOAN_STEP.</summary>
    public sealed class TakeLoanCommand : Command
    {
        public TakeLoanCommand() : base("takeLoan") { }
        public double Amount { get; set; }
    }

    /// <summary>Pays back up to `Amount` of what the tower owes.</summary>
    public sealed class RepayLoanCommand : Command
    {
        public RepayLoanCommand() : base("repayLoan") { }
        public double Amount { get; set; }
    }

    public sealed class CommandConverter : TaggedUnionConverter<Command>
    {
        public CommandConverter() : base("type", new Dictionary<string, Type>
        {
            ["buildFloor"] = typeof(BuildFloorCommand),
            ["buildLobby"] = typeof(BuildLobbyCommand),
            ["buildUnit"] = typeof(BuildUnitCommand),
            ["buildTransport"] = typeof(BuildTransportCommand),
            ["buildShaft"] = typeof(BuildShaftCommand),
            ["addCar"] = typeof(AddCarCommand),
            ["resizeShaft"] = typeof(ResizeShaftCommand),
            ["demolish"] = typeof(DemolishCommand),
            ["removeCar"] = typeof(RemoveCarCommand),
            ["setPrice"] = typeof(SetPriceCommand),
            ["setListed"] = typeof(SetListedCommand),
            ["buyBackCondo"] = typeof(BuyBackCondoCommand),
            ["buyUpgrade"] = typeof(BuyUpgradeCommand),
            ["setSitePriority"] = typeof(SetSitePriorityCommand),
            ["setVenueEnabled"] = typeof(SetVenueEnabledCommand),
            ["setVenueHours"] = typeof(SetVenueHoursCommand),
            ["setShaftEnabled"] = typeof(SetShaftEnabledCommand),
            ["configureShaft"] = typeof(ConfigureShaftCommand),
            ["answerEvent"] = typeof(AnswerEventCommand),
            ["changeFilm"] = typeof(ChangeFilmCommand),
            ["renameUnit"] = typeof(RenameUnitCommand),
            ["renamePerson"] = typeof(RenamePersonCommand),
            ["followPerson"] = typeof(FollowPersonCommand),
            ["unfollowPerson"] = typeof(UnfollowPersonCommand),
            ["acceptStars"] = typeof(AcceptStarsCommand),
            ["takeLoan"] = typeof(TakeLoanCommand),
            ["repayLoan"] = typeof(RepayLoanCommand),
        })
        { }
    }

    /// <summary>A command with the id its result and events carry.</summary>
    public class QueuedCommand
    {
        public string Id { get; set; } = "";
        public Command Command { get; set; } = new AcceptStarsCommand();
    }

    /// <summary>
    /// What became of one queued command (protocol `CommandResult`): accepted with its cost and refund,
    /// or rejected with an error code. The fields of the other case are left out of the JSON.
    /// </summary>
    public sealed class CommandResult
    {
        public string Id { get; set; } = "";
        public bool Ok { get; set; }
        public double Step { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Cost { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Refund { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? Error { get; set; }

        public static CommandResult Accepted(string id, double step, double cost, double refund) =>
            new CommandResult { Id = id, Ok = true, Step = step, Cost = cost, Refund = refund };

        public static CommandResult Rejected(string id, double step, string error) =>
            new CommandResult { Id = id, Ok = false, Step = step, Error = error };
    }
}

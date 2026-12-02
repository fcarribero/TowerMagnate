using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>The four 32-bit words of the generator; rng.ts keeps each one with `>>> 0`.</summary>
    public class RngState
    {
        public uint A { get; set; }
        public uint B { get; set; }
        public uint C { get; set; }
        public uint D { get; set; }
    }

    /// <summary>
    /// Noise and dirt by level then column, and a pair (noise, dirt) per elevator car by shaft id.
    /// </summary>
    public class HeatMaps
    {
        public JsRecord<List<double>> Noise { get; set; } = new JsRecord<List<double>>();
        public JsRecord<List<double>> Dirt { get; set; } = new JsRecord<List<double>>();
        public JsRecord<List<double>> Cars { get; set; } = new JsRecord<List<double>>();
    }

    /// <summary>A VIP visit (events spec 6, people spec 9).</summary>
    public class VipVisit
    {
        public string Id { get; set; } = "";
        public double Day { get; set; }
        public double StartedAtStars { get; set; }
        /// <summary>The suite booked at 12:00; null before the booking.</summary>
        public string? UnitId { get; set; }
        /// <summary>Person number of the VIP once they appear; null before.</summary>
        public double? PersonId { get; set; }
        /// <summary>"pending", "approved" or "rejected".</summary>
        public string Outcome { get; set; } = "";
    }

    /// <summary>A weekend day's wedding attempt.</summary>
    public class WeddingAttempt
    {
        public double Day { get; set; }
        /// <summary>The cathedral the guests travel to.</summary>
        public string Cathedral { get; set; } = "";
        /// <summary>Steps at which the guests still to come appear, earliest first.</summary>
        public List<double> Arrivals { get; set; } = new List<double>();
        public double Inside { get; set; }
        /// <summary>"pending", "completed" or "failed".</summary>
        public string Outcome { get; set; } = "";
    }

    public class ParkingState
    {
        /// <summary>Parked vehicles by the person number of their driver; the value is the space's unit number.</summary>
        public JsRecord<double> Spaces { get; set; } = new JsRecord<double>();
        /// <summary>The step each parked vehicle came in, by the person number of its driver.</summary>
        public JsRecord<double> ParkedAt { get; set; } = new JsRecord<double>();
        public double Price { get; set; }
        public double NoticeDay { get; set; }
        public List<string> Noticed { get; set; } = new List<string>();
    }

    public class MedicalDay
    {
        public double Day { get; set; }
        /// <summary>Visits so far today, by unit number of the medical center.</summary>
        public JsRecord<double> Visits { get; set; } = new JsRecord<double>();
        public List<string> Noticed { get; set; } = new List<string>();
    }

    /// <summary>The values a news text fills in. Every field may be missing.</summary>
    public class NoticeParams
    {
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Level { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Amount { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? N { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? M { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? Option { get; set; }
    }

    /// <summary>A news line the player was shown; `Key` names its text.</summary>
    public class Notice
    {
        /// <summary>`n&lt;step&gt;.&lt;index&gt;`, unique within the tower.</summary>
        public string Id { get; set; } = "";
        public double Step { get; set; }
        public string Key { get; set; } = "";
        public string? UnitId { get; set; }
        public NoticeParams Params { get; set; } = new NoticeParams();
    }

    public class TowerState
    {
        public double SchemaVersion { get; set; }
        public double Step { get; set; }
        public RngState Rng { get; set; } = new RngState();
        public double NextId { get; set; }
        public double Money { get; set; }
        public double Stars { get; set; }
        public JsRecord<Unit> Units { get; set; } = new JsRecord<Unit>();
        public JsRecord<ConstructionSite> Sites { get; set; } = new JsRecord<ConstructionSite>();
        public JsRecord<Transport> Transports { get; set; } = new JsRecord<Transport>();
        public JsRecord<Shaft> Shafts { get; set; } = new JsRecord<Shaft>();
        public GridState Grid { get; set; } = new GridState();
        public PersonPool People { get; set; } = new PersonPool();
        /// <summary>Pairs of end step and trip stress per person number, oldest first.</summary>
        public JsRecord<List<double>> TripLedger { get; set; } = new JsRecord<List<double>>();
        /// <summary>Missing in a tower that has not filled it yet.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public HeatMaps? Heat { get; set; }
        /// <summary>Upgrades bought for lobbies, by lobby id; missing until the first one.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public JsRecord<LobbyUpgrades>? Lobbies { get; set; }
        /// <summary>Pairs of end step and trip stress per unit id, oldest first.</summary>
        public JsRecord<List<double>> UnitLedger { get; set; } = new JsRecord<List<double>>();
        public Ledger Ledger { get; set; } = new Ledger();
        public List<ActiveEvent> ActiveEvents { get; set; } = new List<ActiveEvent>();
        public List<string> ClosedDecisions { get; set; } = new List<string>();
        public List<Notice> Notices { get; set; } = new List<Notice>();
        public JsRecord<double> NewsSent { get; set; } = new JsRecord<double>();
        public List<double> TreasureLevels { get; set; } = new List<double>();
        /// <summary>True while a rating rise waits for the player; left out in older saves.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? StarsPending { get; set; }
        public bool VipApproved { get; set; }
        public VipVisit? VipVisit { get; set; }
        public double VipDryDays { get; set; }
        public double? LastMedicalFailureStep { get; set; }
        public double? LastParkingFailureStep { get; set; }
        public MedicalDay MedicalDay { get; set; } = new MedicalDay();
        public ParkingState Parking { get; set; } = new ParkingState();
        public WeddingAttempt? Wedding { get; set; }
        public double? LastWeddingDay { get; set; }
        /// <summary>Missing in saves made before it existed.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public ProgressState? Progress { get; set; }

        /// <summary>A deep copy, written out type by type (StateClone); equal to a trip through the save format.</summary>
        public TowerState Clone() => StateClone.Clone(this);

        /// <summary>
        /// Takes over every field of `other`, sharing its objects. The step uses it to keep the
        /// state it was given when a command's draft is accepted.
        /// </summary>
        public void CopyFrom(TowerState other)
        {
            SchemaVersion = other.SchemaVersion;
            Step = other.Step;
            Rng = other.Rng;
            NextId = other.NextId;
            Money = other.Money;
            Stars = other.Stars;
            Units = other.Units;
            Sites = other.Sites;
            Transports = other.Transports;
            Shafts = other.Shafts;
            Grid = other.Grid;
            People = other.People;
            TripLedger = other.TripLedger;
            Heat = other.Heat;
            Lobbies = other.Lobbies;
            UnitLedger = other.UnitLedger;
            Ledger = other.Ledger;
            ActiveEvents = other.ActiveEvents;
            ClosedDecisions = other.ClosedDecisions;
            Notices = other.Notices;
            NewsSent = other.NewsSent;
            TreasureLevels = other.TreasureLevels;
            StarsPending = other.StarsPending;
            VipApproved = other.VipApproved;
            VipVisit = other.VipVisit;
            VipDryDays = other.VipDryDays;
            LastMedicalFailureStep = other.LastMedicalFailureStep;
            LastParkingFailureStep = other.LastParkingFailureStep;
            MedicalDay = other.MedicalDay;
            Parking = other.Parking;
            Wedding = other.Wedding;
            LastWeddingDay = other.LastWeddingDay;
            Progress = other.Progress;
        }
    }
}

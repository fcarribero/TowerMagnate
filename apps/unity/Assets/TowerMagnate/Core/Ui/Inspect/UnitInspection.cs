using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One upgrade a unit or lobby can buy (inspect.ts UnitUpgradeView).</summary>
    public struct UpgradeView
    {
        public string Id;
        public int Level;
        public int MaxLevel;
        /// <summary>Null once the upgrade is at its top level.</summary>
        public double? NextPrice;
    }

    /// <summary>One week of a unit's money by finance reason, as snapshot.ts financeWeek: only the reasons that moved money.</summary>
    public sealed class FinanceWeekView
    {
        public double WeekStartStep;
        public readonly Dictionary<string, double> Income = new Dictionary<string, double>();
        public readonly Dictionary<string, double> Expenses = new Dictionary<string, double>();

        public void CopyFrom(FinanceWeekView source)
        {
            WeekStartStep = source.WeekStartStep;
            InspectCopy.Dictionary(source.Income, Income);
            InspectCopy.Dictionary(source.Expenses, Expenses);
        }
    }

    /// <summary>snapshot.ts weekSummary of one unit's ledger: this week and, past the first week, last week.</summary>
    public sealed class UnitFinances
    {
        public readonly FinanceWeekView ThisWeek = new FinanceWeekView();
        /// <summary>False in the tower's first week (the web's null lastWeek).</summary>
        public bool HasLastWeek;
        public readonly FinanceWeekView LastWeek = new FinanceWeekView();

        public void CopyFrom(UnitFinances source)
        {
            ThisWeek.CopyFrom(source.ThisWeek);
            HasLastWeek = source.HasLastWeek;
            LastWeek.CopyFrom(source.LastWeek);
        }
    }

    /// <summary>What a unit's grade is made of now (inspect.ts unitEvaluationParts).</summary>
    public sealed class EvaluationPartsView
    {
        public double OccupantScore;
        public double FairPrice;
        public bool Noisy;
        /// <summary>A stress cause, or null for a shop.</summary>
        public string? MainCause;
        public bool NeighborPull;
        /// <summary>"has", "missing" or null when nobody asks for parking.</summary>
        public string? Parking;
        public readonly List<string> Synergies = new List<string>();

        public void CopyFrom(EvaluationPartsView source)
        {
            OccupantScore = source.OccupantScore;
            FairPrice = source.FairPrice;
            Noisy = source.Noisy;
            MainCause = source.MainCause;
            NeighborPull = source.NeighborPull;
            Parking = source.Parking;
            InspectCopy.List(source.Synergies, Synergies);
        }
    }

    /// <summary>
    /// The type's own fields of a unit window: every group of inspect.ts InspectedUnitDetails in one
    /// object, so a slot reuses it whatever the unit is. Group says which fields are filled; the
    /// others keep whatever they held before.
    /// </summary>
    public sealed class UnitDetails
    {
        public const string Lease = "lease";
        public const string Condo = "condo";
        public const string Hotel = "hotel";
        public const string Cinema = "cinema";
        public const string Cleaning = "cleaning";
        public const string Security = "security";
        public const string Parking = "parking";
        public const string Visit = "visit";
        public const string Venue = "venue";
        public const string Construction = "construction";
        public const string Service = "service";
        public const string Housekeeping = "housekeeping";

        /// <summary>One of the constants above.</summary>
        public string Group = "";

        // lease, condo, hotel and parking: "occupied"/"forRent", "sold"/"forSale", the hotel room state, "free"/"assigned"/"disconnected".
        public string State = "";
        // lease, condo, hotel.
        public int Capacity;
        /// <summary>"good", "fair", "poor" or null.</summary>
        public string? Evaluation;
        /// <summary>
        /// lease, condo and hotel always; a priced construction site. Price, PriceMin, PriceMax and
        /// PriceStep are also filled for parking, which has no appraisal, band or score.
        /// </summary>
        public bool HasPricing;
        public double Price;
        public double Appraisal;
        /// <summary>"low", "normal" or "high".</summary>
        public string PriceBand = "";
        public double PriceMin;
        public double PriceMax;
        public double PriceStep;
        /// <summary>lease, condo and hotel; not construction.</summary>
        public double OccupantScore;
        /// <summary>lease and condo always; a condo, office or shop site.</summary>
        public bool HasListed;
        public bool Listed;
        public bool HasEvaluationParts;
        public readonly EvaluationPartsView EvaluationParts = new EvaluationPartsView();

        // lease.
        public int Persons;
        public double? WeeklyRent;
        public double? NextPaymentStep;

        /// <summary>lease, cinema, cleaning, visit, venue, housekeeping; an obrador's builders (service).</summary>
        public bool HasWorkers;
        public readonly List<string> Workers = new List<string>();
        /// <summary>lease (empty for offices), cinema, visit, venue.</summary>
        public bool HasCustomers;
        public readonly List<string> Customers = new List<string>();

        // condo.
        public readonly List<string> Residents = new List<string>();
        public int ResidentCount;
        public double? NextEvaluationStep;

        // hotel.
        public int Guests;
        public readonly List<string> Tenants = new List<string>();
        public double? CheckoutStep;

        // cinema.
        public int? FilmWeek;
        public int? FilmAgeDays;

        // security.
        public readonly List<string> Officers = new List<string>();

        // parking.
        public string? Holder;
        public string? HolderKind;
        public string? HolderUnitId;

        // venue.
        public int Served;
        public int Inside;
        public int WorkersInside;
        public int Opens;
        public int Closes;
        public int HoursOpen;
        public int HoursClose;
        public bool Enabled;
        public bool ActiveToday;
        public double ResultToday;
        public readonly List<double> Today = new List<double>();
        public readonly List<double> Average = new List<double>();

        // construction.
        public bool Priority;

        // service: each effect only for the types that have it.
        public double Upkeep;
        public int? Crew;
        public bool HasCalm;
        public double CalmFactor;
        public int CalmCells;
        public double? NoiseKeep;
        public bool HasSynergy;
        public readonly List<string> SynergyTargets = new List<string>();
        public int SynergyLevels;
        public int SynergyCells;
        public int SynergyPercent;
        public int SynergyLifted;
        public double? DailyIncome;
        public double? DailyReputation;
        public bool HasRamp;
        public bool RampConnected;
        public int RampSpaces;
        public double? ServesPeople;
        public double? VisitorFactor;

        // housekeeping.
        public int MaidsWorking;
        public int Maids;
        public int DirtyRooms;

        public void CopyFrom(UnitDetails source)
        {
            Group = source.Group;
            State = source.State;
            Capacity = source.Capacity;
            Evaluation = source.Evaluation;
            HasPricing = source.HasPricing;
            Price = source.Price;
            Appraisal = source.Appraisal;
            PriceBand = source.PriceBand;
            PriceMin = source.PriceMin;
            PriceMax = source.PriceMax;
            PriceStep = source.PriceStep;
            OccupantScore = source.OccupantScore;
            HasListed = source.HasListed;
            Listed = source.Listed;
            HasEvaluationParts = source.HasEvaluationParts;
            EvaluationParts.CopyFrom(source.EvaluationParts);
            Persons = source.Persons;
            WeeklyRent = source.WeeklyRent;
            NextPaymentStep = source.NextPaymentStep;
            HasWorkers = source.HasWorkers;
            InspectCopy.List(source.Workers, Workers);
            HasCustomers = source.HasCustomers;
            InspectCopy.List(source.Customers, Customers);
            InspectCopy.List(source.Residents, Residents);
            ResidentCount = source.ResidentCount;
            NextEvaluationStep = source.NextEvaluationStep;
            Guests = source.Guests;
            InspectCopy.List(source.Tenants, Tenants);
            CheckoutStep = source.CheckoutStep;
            FilmWeek = source.FilmWeek;
            FilmAgeDays = source.FilmAgeDays;
            InspectCopy.List(source.Officers, Officers);
            Holder = source.Holder;
            HolderKind = source.HolderKind;
            HolderUnitId = source.HolderUnitId;
            Served = source.Served;
            Inside = source.Inside;
            WorkersInside = source.WorkersInside;
            Opens = source.Opens;
            Closes = source.Closes;
            HoursOpen = source.HoursOpen;
            HoursClose = source.HoursClose;
            Enabled = source.Enabled;
            ActiveToday = source.ActiveToday;
            ResultToday = source.ResultToday;
            InspectCopy.List(source.Today, Today);
            InspectCopy.List(source.Average, Average);
            Priority = source.Priority;
            Upkeep = source.Upkeep;
            Crew = source.Crew;
            HasCalm = source.HasCalm;
            CalmFactor = source.CalmFactor;
            CalmCells = source.CalmCells;
            NoiseKeep = source.NoiseKeep;
            HasSynergy = source.HasSynergy;
            InspectCopy.List(source.SynergyTargets, SynergyTargets);
            SynergyLevels = source.SynergyLevels;
            SynergyCells = source.SynergyCells;
            SynergyPercent = source.SynergyPercent;
            SynergyLifted = source.SynergyLifted;
            DailyIncome = source.DailyIncome;
            DailyReputation = source.DailyReputation;
            HasRamp = source.HasRamp;
            RampConnected = source.RampConnected;
            RampSpaces = source.RampSpaces;
            ServesPeople = source.ServesPeople;
            VisitorFactor = source.VisitorFactor;
            MaidsWorking = source.MaidsWorking;
            Maids = source.Maids;
            DirtyRooms = source.DirtyRooms;
        }

        /// <summary>Clears the flags and lists a group may leave unset, before a builder fills the group.</summary>
        internal void Reset(string group)
        {
            Group = group;
            HasPricing = false;
            HasListed = false;
            HasEvaluationParts = false;
            HasWorkers = false;
            HasCustomers = false;
            HasCalm = false;
            HasSynergy = false;
            HasRamp = false;
            Crew = null;
            NoiseKeep = null;
            DailyIncome = null;
            DailyReputation = null;
            ServesPeople = null;
            VisitorFactor = null;
            Workers.Clear();
            Customers.Clear();
        }
    }

    /// <summary>
    /// The unit window's data for a unit or a construction site (inspect.ts inspectUnit and
    /// inspectSite with status "ok").
    /// </summary>
    public sealed class UnitInspection : IInspectionView<UnitInspection>
    {
        public string Id = "";
        /// <summary>The player's name, or null; always null for a site.</summary>
        public string? Name;
        public string Type = "";
        public int Level;
        public int From;
        public int To;
        /// <summary>True for a construction site (inspectSite): no inside list, no finances, no upgrades.</summary>
        public bool IsSite;
        /// <summary>False for the types that show only the common fields (the web's null details).</summary>
        public bool HasDetails;
        public readonly UnitDetails Details = new UnitDetails();
        public readonly List<UpgradeView> Upgrades = new List<UpgradeView>();
        /// <summary>The people standing inside now; empty for a site.</summary>
        public readonly List<string> Inside = new List<string>();
        /// <summary>The kind of each person in the unit's people blocks ("p12" to "child"), so the people row draws each one as they are.</summary>
        public readonly Dictionary<string, string> PersonKinds = new Dictionary<string, string>();
        /// <summary>Only for the venues the tower runs itself.</summary>
        public bool HasFinances;
        public readonly UnitFinances Finances = new UnitFinances();

        public void CopyFrom(UnitInspection source)
        {
            Id = source.Id;
            Name = source.Name;
            Type = source.Type;
            Level = source.Level;
            From = source.From;
            To = source.To;
            IsSite = source.IsSite;
            HasDetails = source.HasDetails;
            if (source.HasDetails) Details.CopyFrom(source.Details);
            InspectCopy.List(source.Upgrades, Upgrades);
            InspectCopy.List(source.Inside, Inside);
            InspectCopy.Dictionary(source.PersonKinds, PersonKinds);
            HasFinances = source.HasFinances;
            if (source.HasFinances) Finances.CopyFrom(source.Finances);
        }
    }
}

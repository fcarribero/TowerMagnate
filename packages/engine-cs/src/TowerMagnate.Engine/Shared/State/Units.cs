using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    public class Unit
    {
        public string Id { get; set; } = "";
        /// <summary>The catalog unit type, such as "office".</summary>
        public string Type { get; set; } = "";
        /// <summary>Leftmost column.</summary>
        public double X { get; set; }
        /// <summary>Bottom level.</summary>
        public double Level { get; set; }
        /// <summary>Player-chosen name; null shows the default name.</summary>
        public string? Name { get; set; }
        public double Price { get; set; }
        public double Appraisal { get; set; }
        public bool Listed { get; set; }
        public bool Enabled { get; set; }
        public bool ActiveToday { get; set; }
        public VenueHours? Hours { get; set; }
        public double Paid { get; set; }
        public double PlacedAtStep { get; set; }
        /// <summary>Money this unit moved this week and last week; missing until it moves any.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public UnitLedger? Money { get; set; }
        public bool Used { get; set; }
        public Lease? Lease { get; set; }
        public HotelRoom? Hotel { get; set; }
        public CondoSale? Sale { get; set; }
        /// <summary>"good", "fair" or "poor"; null shows "Sin evaluar".</summary>
        public string? Evaluation { get; set; }
        public VenueDay? Venue { get; set; }
        /// <summary>Level of each upgrade bought, by upgrade id. Missing means every upgrade is at 0.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public JsRecord<double>? Upgrades { get; set; }
        /// <summary>Furniture seed, a 32-bit unsigned integer; missing on most units.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Look { get; set; }
    }

    /// <summary>A unit that has been paid for and marked on the grid but is not built yet.</summary>
    public class ConstructionSite
    {
        public string Id { get; set; } = "";
        public string Type { get; set; } = "";
        public double X { get; set; }
        public double Level { get; set; }
        public double Paid { get; set; }
        public double PlacedAtStep { get; set; }
        /// <summary>Construction points the builders have added so far.</summary>
        public double Points { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? Listed { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Price { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? Priority { get; set; }
    }

    public class VenueHours
    {
        public double Open { get; set; }
        public double Close { get; set; }
    }

    /// <summary>Count and payout of a venue's last paid day.</summary>
    public class VenueYesterday
    {
        public double Visits { get; set; }
        public double? Result { get; set; }
    }

    public class VenueDay
    {
        public double Visits { get; set; }
        public double EveningShowVisits { get; set; }
        public VenueYesterday? Yesterday { get; set; }
        public double CountToday { get; set; }
        public double PreviousDayCount { get; set; }
        public double StressSum { get; set; }
        public double StressTrips { get; set; }
        /// <summary>Steps at which today's outside customers still to come appear, earliest first.</summary>
        public List<double> Customers { get; set; } = new List<double>();
        public double? FilmChangedAtStep { get; set; }
        public double Garbage { get; set; }
        public double GarbageDay { get; set; }
        /// <summary>Counted visits of today by hour of the day; missing in older saves.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<double>? Hourly { get; set; }
        /// <summary>`hourly` of the last 7 finished days, oldest first; missing in older saves.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<List<double>>? PastHourly { get; set; }
    }

    public class HotelRoom
    {
        /// <summary>"clean", "occupied", "dirty" or "infested".</summary>
        public string State { get; set; } = "";
        public double? StayEndStep { get; set; }
        public double? CheckInStep { get; set; }
        public double? PaidRatio { get; set; }

        /// <summary>
        /// Nightly price agreed at check-in. TS `stayRate?: number | null`: it can be missing,
        /// null or a number, so `StayRateSpecified` tells missing from null.
        /// </summary>
        public double? StayRate
        {
            get => _stayRate;
            set
            {
                _stayRate = value;
                StayRateSpecified = true;
            }
        }

        [JsonIgnore]
        public bool StayRateSpecified { get; set; }

        public double? ArrivalStep { get; set; }
        public bool RollDue { get; set; }
        public double DirtyChecks { get; set; }

        private double? _stayRate;
    }

    public class Lease
    {
        public double AnchorStep { get; set; }
        public double NextDueStep { get; set; }
        public double WeekVisits { get; set; }
        public double Rent { get; set; }
    }

    public class CondoSale
    {
        public double Price { get; set; }
        public double AnchorStep { get; set; }
        public double NextEvaluationStep { get; set; }
    }
}

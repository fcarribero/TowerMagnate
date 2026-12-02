using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    // Types of the unit catalog and the balance tables (units.ts and the shapes inside balance.ts).
    // Property names are the TS field names in PascalCase, so the JSON matches the TS values.

    /// <summary>`UnitHeight`: the `kind` says which subclass it is.</summary>
    public abstract class UnitHeight
    {
        public abstract string Kind { get; }

        public static UnitHeight Fixed(double floors) => new FixedHeight { Floors = floors };

        public static UnitHeight Choice(params double[] floors) => new ChoiceHeight { Floors = new List<double>(floors) };

        public static UnitHeight Shaft(double? maxFloorsServed) => new ShaftHeight { MaxFloorsServed = maxFloorsServed };
    }

    public sealed class FixedHeight : UnitHeight
    {
        public override string Kind => "fixed";
        public double Floors { get; set; }
    }

    public sealed class ChoiceHeight : UnitHeight
    {
        public override string Kind => "choice";
        public List<double> Floors { get; set; } = new List<double>();
    }

    public sealed class ShaftHeight : UnitHeight
    {
        public override string Kind => "shaft";
        /// <summary>Null for no limit.</summary>
        public double? MaxFloorsServed { get; set; }
    }

    /// <summary>`UnitCost`: the `kind` says which subclass it is.</summary>
    public abstract class UnitCost
    {
        public abstract string Kind { get; }

        public static UnitCost PerUnit(double amount) => new PerUnitCost { Amount = amount };

        public static UnitCost PerCell(double amount) => new PerCellCost { Amount = amount };

        public static UnitCost Shaft(double shaftAmount, double perCarAmount) =>
            new ShaftCost { ShaftAmount = shaftAmount, PerCarAmount = perCarAmount };
    }

    public sealed class PerUnitCost : UnitCost
    {
        public override string Kind => "per-unit";
        public double Amount { get; set; }
    }

    public sealed class PerCellCost : UnitCost
    {
        public override string Kind => "per-cell";
        public double Amount { get; set; }
    }

    public sealed class ShaftCost : UnitCost
    {
        public override string Kind => "shaft";
        public double ShaftAmount { get; set; }
        public double PerCarAmount { get; set; }
    }

    public sealed class UnitCapacity
    {
        public string Role { get; set; } = "";
        /// <summary>Null when the count depends on the day's customers.</summary>
        public double? People { get; set; }
    }

    public sealed class PlacementFlags
    {
        public string Zone { get; set; } = "any";
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? MustTouchExistingSameUnit { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? ElevatorStops { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? MaxCarsPerShaft { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? MustBeSeparatedFromOtherShafts { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? StaffOnly { get; set; }
    }

    public sealed class UnitDefinition
    {
        public string Type { get; set; } = "";
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        /// <summary>Width in cells.</summary>
        public double Width { get; set; }
        public UnitHeight Height { get; set; } = null!;
        public UnitCost Cost { get; set; } = null!;
        public UnitCapacity? Capacity { get; set; }
        public double UnlockStars { get; set; }
        public PlacementFlags Placement { get; set; } = null!;
        public string? LimitGroup { get; set; }
    }

    public sealed class IncomeBracket
    {
        public double MinCustomers { get; set; }
        public double Amount { get; set; }
    }

    public sealed class StarDependentAmount
    {
        public double MinStars { get; set; }
        public double Amount { get; set; }
    }

    public sealed class UpkeepRule
    {
        /// <summary>"per-unit", "per-car" or "per-column".</summary>
        public string Basis { get; set; } = "";
        public List<StarDependentAmount> AmountByStars { get; set; } = new List<StarDependentAmount>();
    }

    /// <summary>The old four-level price table: weekly rent, condo sale price or nightly rate.</summary>
    public sealed class PriceTable
    {
        public double High { get; set; }
        public double Normal { get; set; }
        public double Low { get; set; }
        public double Minimum { get; set; }

        /// <summary>The price of a level name: "high", "normal", "low" or "minimum".</summary>
        public double Of(string level)
        {
            switch (level)
            {
                case "high": return High;
                case "normal": return Normal;
                case "low": return Low;
                default: return Minimum;
            }
        }
    }

    public sealed class UpgradeDefinition
    {
        public string Id { get; set; } = "";
        public double MaxLevel { get; set; }
    }

    public sealed class NoiseRule
    {
        public double Radius { get; set; }
        public List<string> Sources { get; set; } = new List<string>();
    }

    /// <summary>A unit that lifts the fair price of other units near it.</summary>
    public sealed class SynergyRule
    {
        public string Source { get; set; } = "";
        public List<string> Targets { get; set; } = new List<string>();
        public double Levels { get; set; }
        public double Cells { get; set; }
        public double FairPricePercent { get; set; }
    }

    public sealed class ComfortAuraRule
    {
        public double Calm { get; set; }
        public double Cells { get; set; }
    }

    /// <summary>A part of a daily time window, in minutes since midnight: `from` is included, `to` is not.</summary>
    public sealed class WindowPart
    {
        public WindowPart(double from, double to, double weight)
        {
            From = from;
            To = to;
            Weight = weight;
        }

        public double From { get; set; }
        public double To { get; set; }
        /// <summary>Percent chance of the part inside its window.</summary>
        public double Weight { get; set; }
    }

    // Small shapes used by one or two constants.

    public sealed class MinMax
    {
        public MinMax(double min, double max)
        {
            Min = min;
            Max = max;
        }

        public double Min { get; set; }
        public double Max { get; set; }
    }

    public sealed class FromTo
    {
        public FromTo(double from, double to)
        {
            From = from;
            To = to;
        }

        public double From { get; set; }
        public double To { get; set; }
    }

    public sealed class FromUntil
    {
        public FromUntil(double from, double until)
        {
            From = from;
            Until = until;
        }

        public double From { get; set; }
        public double Until { get; set; }
    }

    public sealed class FirstLast
    {
        public FirstLast(double first, double last)
        {
            First = first;
            Last = last;
        }

        public double First { get; set; }
        public double Last { get; set; }
    }

    public sealed class OpensPays
    {
        public OpensPays(double opens, double pays)
        {
            Opens = opens;
            Pays = pays;
        }

        public double Opens { get; set; }
        public double Pays { get; set; }
    }

    public sealed class WeekdayWeekend
    {
        public WeekdayWeekend(double weekday, double weekend)
        {
            Weekday = weekday;
            Weekend = weekend;
        }

        public double Weekday { get; set; }
        public double Weekend { get; set; }
    }

    public sealed class TowerLayoutValues
    {
        public double FloorsAboveGround { get; set; }
        public double MainLobbyFloor { get; set; }
        public double UsableBasements { get; set; }
        public double SubwayTunnelBasement { get; set; }
        public double SiteWidthCells { get; set; }
        public double[] SkyLobbyFloors { get; set; } = new double[0];
    }

    public sealed class HotelBookingChanceValues
    {
        public double Good { get; set; }
        public double Fair { get; set; }
        public double Poor { get; set; }
        public double Ungraded { get; set; }
    }

    public sealed class SantaTimeValues
    {
        public double Month { get; set; }
        public double Day { get; set; }
        public double Hour { get; set; }
        public double Minute { get; set; }
    }

    public sealed class CinemaShowCap
    {
        public CinemaShowCap(double fromAgeDays, double cap)
        {
            FromAgeDays = fromAgeDays;
            Cap = cap;
        }

        public double FromAgeDays { get; set; }
        public double Cap { get; set; }
    }

    public sealed class LongTripExtra
    {
        public LongTripExtra(double from, double extra)
        {
            From = from;
            Extra = extra;
        }

        public double From { get; set; }
        public double Extra { get; set; }
    }

    public sealed class CarFloorsPerStepValues
    {
        public double Standard { get; set; }
        public double Service { get; set; }
        public double Express { get; set; }
    }

    public sealed class FairPriceStressPercentValues
    {
        public double Best { get; set; }
        public double NeutralAt { get; set; }
        public double Worst { get; set; }
    }

    public sealed class VenueStaffEntry
    {
        public VenueStaffEntry(double crew, double bags, double open, double close)
        {
            Crew = crew;
            Bags = bags;
            Open = open;
            Close = close;
        }

        public double Crew { get; set; }
        public double Bags { get; set; }
        public double Open { get; set; }
        public double Close { get; set; }
    }

    public sealed class VenueWeight
    {
        public VenueWeight(string type, double weight)
        {
            Type = type;
            Weight = weight;
        }

        public string Type { get; set; }
        public double Weight { get; set; }
    }

    /// <summary>Builds a JsRecord from literal entries, in the order given.</summary>
    internal static class Records
    {
        public static JsRecord<T> Of<T>(params (string Key, T Value)[] entries)
        {
            var record = new JsRecord<T>();
            foreach (var entry in entries) record.Set(entry.Key, entry.Value);
            return record;
        }
    }
}

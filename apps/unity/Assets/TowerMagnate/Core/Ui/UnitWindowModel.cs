using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>How a state value is colored: green is good, red is bad, yellow is in between.</summary>
    public enum RowTone
    {
        Plain,
        Good,
        Warn,
        Bad,
    }

    /// <summary>One label and value pair of a unit window.</summary>
    public readonly struct UnitRow
    {
        public UnitRow(string id, string label, string value, RowTone tone)
        {
            Id = id;
            Label = label;
            Value = value;
            Tone = tone;
        }

        public string Id { get; }
        public string Label { get; }
        public string Value { get; }
        public RowTone Tone { get; }

        public override string ToString() => Id + " " + Label + ": " + Value + " (" + Tone + ")";
    }

    /// <summary>The price the player can change: the price, the fair price, the band and the limits.</summary>
    public readonly struct PriceControl
    {
        public PriceControl(double price, double appraisal, string? band, double min, double max, double step)
        {
            Price = price;
            Appraisal = appraisal;
            Band = band;
            Min = min;
            Max = max;
            Step = step;
        }

        public double Price { get; }
        public double Appraisal { get; }
        /// <summary>"low", "normal" or "high"; null for the parking price, which has no fair price.</summary>
        public string? Band { get; }
        public double Min { get; }
        public double Max { get; }
        public double Step { get; }
    }

    /// <summary>Why a unit has its grade: what counts in favor and what counts against.</summary>
    public sealed class UnitReasons
    {
        public readonly List<string> Good = new List<string>();
        public readonly List<string> Bad = new List<string>();
    }

    /// <summary>One line of the reasons tooltip: "+ reason" in green or "- reason" in red.</summary>
    public readonly struct ReasonLine
    {
        public ReasonLine(string text, RowTone tone)
        {
            Text = text;
            Tone = tone;
        }

        public string Text { get; }
        public RowTone Tone { get; }
    }

    /// <summary>One upgrade the unit can buy.</summary>
    public sealed class UpgradeRow
    {
        public string Id = "";
        public string Label = "";
        /// <summary>"2/3": the level the unit has and the top level.</summary>
        public string LevelText = "";
        /// <summary>The price of the next level, or null at the top level.</summary>
        public string? PriceText;
        /// <summary>True when the next level cannot be bought now: top level, not enough money, or the unit is gone.</summary>
        public bool Disabled;
        public string? Tooltip;
    }

    /// <summary>Whether the film change can be asked for now, and why not.</summary>
    public readonly struct FilmChangeState
    {
        public FilmChangeState(bool disabled, string? tooltip)
        {
            Disabled = disabled;
            Tooltip = tooltip;
        }

        public bool Disabled { get; }
        public string? Tooltip { get; }
    }

    /// <summary>A point of the customers chart, in chart units (160 x 48, y down).</summary>
    public readonly struct ChartPoint
    {
        public ChartPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }
        public float Y { get; }
    }

    /// <summary>A span of the chart's width under the closed veil.</summary>
    public readonly struct ChartSpan
    {
        public ChartSpan(float x, float width)
        {
            X = x;
            Width = width;
        }

        public float X { get; }
        public float Width { get; }
    }

    /// <summary>
    /// The customers-per-hour chart of a fast food or restaurant (venueChart of unitWindowModel.ts):
    /// the whole day across 160 units, both lines on one vertical scale of 48 units, a point in the
    /// middle of every counted hour, the closed hours veiled.
    /// </summary>
    public sealed class VenueChart
    {
        public const float Width = 160f;
        public const float Height = 48f;
        public const int DayHours = 24;

        public readonly List<ChartPoint> Today = new List<ChartPoint>();
        public readonly List<ChartPoint> Average = new List<ChartPoint>();
        public readonly List<ChartSpan> Closed = new List<ChartSpan>();
        /// <summary>The x of each point, one per counted hour.</summary>
        public readonly List<float> PointX = new List<float>();
        public readonly List<double> TodayValues = new List<double>();
        public readonly List<double> AverageValues = new List<double>();
        /// <summary>The largest value of the vertical axis, at least 1.</summary>
        public double Max;
        public int StartHour;
        public int Hours;
        public string From = "";
        public string To = "";
    }

    /// <summary>A people block of a unit window: who lives, works, stays or is inside as a customer.</summary>
    public sealed class PeopleGroup
    {
        public PeopleGroup(string id, string label, IReadOnlyList<string> people, string kind, int columns = 0)
        {
            Id = id;
            Label = label;
            People = people;
            Kind = kind;
            Columns = columns;
        }

        public string Id { get; }
        public string Label { get; }
        /// <summary>Person ids, in the view's order.</summary>
        public IReadOnlyList<string> People { get; }
        /// <summary>The person kind used to draw someone the tower view does not know.</summary>
        public string Kind { get; }
        /// <summary>People per row side by side, or 0 for a queue that packs to fit.</summary>
        public int Columns { get; }
    }

    /// <summary>Everything a unit window shows for one inspection, as UnitWindowModel.Build makes it.</summary>
    public sealed class UnitRows
    {
        public string Title = "";
        /// <summary>The type and level under a custom name; null without one.</summary>
        public string? Subtitle;
        /// <summary>The floor only, never the columns (locationText). The web's window does not draw it.</summary>
        public string Location = "";
        /// <summary>The type name, the rename field's placeholder.</summary>
        public string TypeName = "";
        /// <summary>Every row of the type, in order.</summary>
        public readonly List<UnitRow> Rows = new List<UnitRow>();
        /// <summary>State, evaluation, served and result: drawn as stat tiles.</summary>
        public readonly List<UnitRow> Tiles = new List<UnitRow>();
        /// <summary>Next payment: drawn as chips.</summary>
        public readonly List<UnitRow> Chips = new List<UnitRow>();
        /// <summary>The rest: drawn as label and value lines.</summary>
        public readonly List<UnitRow> Lines = new List<UnitRow>();
        /// <summary>The reasons tooltip of the evaluation tile; empty without reasons.</summary>
        public readonly List<ReasonLine> Reasons = new List<ReasonLine>();
        /// <summary>The price control's title, or null when the unit has no price the player sets.</summary>
        public string? PriceLabel;
        public PriceControl? Price;
        /// <summary>"Alto", "Normal" or "Bajo" under the price; null for the parking price.</summary>
        public string? PriceBandLabel;
        /// <summary>"Precio justo $X", the fair price mark's tooltip; null when there is no fair price to mark.</summary>
        public string? AppraisalMark;
        /// <summary>The on-the-market switch, or null; never for a sold condo.</summary>
        public bool? Listed;
        public string ListedLabel = "";
        /// <summary>The builders' priority of a construction site, or null.</summary>
        public bool? Priority;
        /// <summary>A sold condo: the buyback button shows.</summary>
        public bool BuyBack;
        /// <summary>A cinema: the film change button shows.</summary>
        public bool FilmChange;
        /// <summary>The customers chart of a fast food or restaurant.</summary>
        public VenueChart? Chart;
        /// <summary>A fast food: the on and off switch and the opening hours.</summary>
        public bool VenueControls;
        public bool VenueEnabled;
        public bool VenueActiveToday;
        public int HoursOpen;
        public int HoursClose;
        public readonly List<PeopleGroup> People = new List<PeopleGroup>();
    }

    /// <summary>
    /// The unit window's words and numbers for an inspection, a port of the web's
    /// <c>ui/unit/unitWindowModel.ts</c>: the title, the type's rows and how they are grouped, the
    /// evaluation reasons, the price control, the switches, the chart, the upgrades and the film
    /// change. Every text comes from the string table.
    /// </summary>
    public static class UnitWindowModel
    {
        public const int NameMaxLength = 24;
        public const double FilmChangeCost = 300_000;

        /// <summary>Office workers stand side by side in one row of up to 6, a full office.</summary>
        public const int OfficePeopleColumns = 6;

        /// <summary>Workers under this score raise the fair price: the neutral point of the fair price.</summary>
        const double CalmWorkersScore = 3;

        static readonly string[] TileIds = { "status", "evaluation", "served", "result" };
        static readonly string[] ChipIds = { "lease", "nextPayment" };

        /// <summary>Everything the window shows for the view. unitLabelOf names another unit of the tower (the parking holder's), or null.</summary>
        public static UnitRows Build(UnitInspection view, StringTable strings, Func<string, string?>? unitLabelOf = null)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var rows = new UnitRows
            {
                Title = UnitTitle(strings, view.Name, view.Type, view.Level),
                Subtitle = view.Name == null ? null : UnitSubtitle(strings, view.Type, view.Level),
                Location = LevelText(strings, view.Level),
                TypeName = TypeName(strings, view.Type),
            };
            rows.Rows.AddRange(Rows(view, strings, unitLabelOf));
            foreach (var row in rows.Rows)
            {
                if (Array.IndexOf(TileIds, row.Id) >= 0) rows.Tiles.Add(row);
                else if (Array.IndexOf(ChipIds, row.Id) >= 0) rows.Chips.Add(row);
                else rows.Lines.Add(row);
            }
            var reasons = Reasons(view, strings);
            if (reasons != null) rows.Reasons.AddRange(ReasonLines(reasons));

            var priceKey = PriceLabelKey(view.Type);
            var price = PriceControlOf(view);
            if (priceKey != null && price.HasValue)
            {
                rows.PriceLabel = strings.Get(priceKey);
                rows.Price = price;
                var band = price.Value.Band;
                rows.PriceBandLabel = band == null ? null : PriceBandLabel(strings, band);
                if (price.Value.Appraisal > 0)
                {
                    rows.AppraisalMark = strings.Format(StringKeys.UnitAppraisalMark, ("price", UiFormat.Money(price.Value.Appraisal)));
                }
            }
            var listed = ListedOf(view);
            if (listed.HasValue && !IsSoldCondo(view))
            {
                rows.Listed = listed;
                rows.ListedLabel = strings.Get(view.Type == "condo" ? StringKeys.ListedSale : StringKeys.ListedRent);
            }
            rows.Priority = PriorityOf(view);
            rows.BuyBack = IsSoldCondo(view);
            rows.FilmChange = view.Type == "cinema";
            var details = view.Details;
            if (view.HasDetails && details.Group == UnitDetails.Venue)
            {
                rows.Chart = Chart(details);
                if (view.Type == "fast-food")
                {
                    rows.VenueControls = true;
                    rows.VenueEnabled = details.Enabled;
                    rows.VenueActiveToday = details.ActiveToday;
                    rows.HoursOpen = details.HoursOpen;
                    rows.HoursClose = details.HoursClose;
                }
            }
            rows.People.AddRange(PeopleGroups(view, strings));
            return rows;
        }

        // ---- Names ----

        /// <summary>"Piso 12", "S2", "Catedral".</summary>
        public static string LevelText(StringTable strings, int level)
        {
            if (level < 0) return strings.Format(StringKeys.LevelBasement, ("n", (-level).ToString(CultureInfo.InvariantCulture)));
            if (level >= UiFormat.FirstCathedralLevel) return strings.Get(StringKeys.LevelCathedral);
            return strings.Format(StringKeys.LevelFloor, ("n", level.ToString(CultureInfo.InvariantCulture)));
        }

        public static string TypeName(StringTable strings, string type) => strings.Get("unit." + type);

        /// <summary>The custom name, or "Oficina · Piso 12".</summary>
        public static string UnitTitle(StringTable strings, string? name, string type, int level) =>
            name ?? strings.Format(StringKeys.UnitTitle, ("type", TypeName(strings, type)), ("level", LevelText(strings, level)));

        public static string UnitSubtitle(StringTable strings, string type, int level) =>
            strings.Format(StringKeys.UnitSubtitle, ("type", TypeName(strings, type)), ("level", LevelText(strings, level)));

        // ---- Price ----

        public static string? PriceLabelKey(string type)
        {
            switch (type)
            {
                case "office":
                case "retail-shop":
                    return StringKeys.UnitPricePerWeek;
                case "single-room":
                case "double-room":
                case "suite":
                    return StringKeys.UnitPricePerNight;
                case "parking-space":
                    return StringKeys.UnitPricePerHour;
                case "condo":
                    return StringKeys.UnitSalePrice;
                default:
                    return null;
            }
        }

        public static bool IsSoldCondo(UnitInspection view) =>
            view.HasDetails && view.Details.Group == UnitDetails.Condo && view.Details.State == "sold";

        /// <summary>The price the player can change, or null for a unit with no price and for a sold condo.</summary>
        public static PriceControl? PriceControlOf(UnitInspection view)
        {
            if (!view.HasDetails) return null;
            var details = view.Details;
            // The parking price is one for all spaces and has no fair price to mark.
            if (details.Group == UnitDetails.Parking) return new PriceControl(details.Price, 0, null, details.PriceMin, details.PriceMax, details.PriceStep);
            if (!details.HasPricing || IsSoldCondo(view)) return null;
            return new PriceControl(details.Price, details.Appraisal, details.PriceBand, details.PriceMin, details.PriceMax, details.PriceStep);
        }

        /// <summary>A typed or dragged price, rounded to the step (halves up, as Math.round) and kept inside the limits.</summary>
        public static double ClampPrice(double value, double min, double max, double step)
        {
            var stepped = min + Math.Floor((value - min) / step + 0.5) * step;
            return Math.Min(Math.Max(stepped, min), max);
        }

        /// <summary>Where the appraisal sits along the price bar, 0 to 100.</summary>
        public static double AppraisalPercent(double appraisal, double min, double max)
        {
            if (max <= min) return 0;
            return Math.Min(100, Math.Max(0, (appraisal - min) / (max - min) * 100));
        }

        public static string PriceBandLabel(StringTable strings, string band) => strings.Get("value.price." + band);

        /// <summary>Whether the builders take this site first; null for anything that is not a site.</summary>
        public static bool? PriorityOf(UnitInspection view) =>
            view.HasDetails && view.Details.Group == UnitDetails.Construction ? view.Details.Priority : (bool?)null;

        /// <summary>Whether the unit is on the market; null for units with no such switch.</summary>
        public static bool? ListedOf(UnitInspection view)
        {
            if (!view.HasDetails) return null;
            var details = view.Details;
            if (details.Group == UnitDetails.Lease || details.Group == UnitDetails.Condo) return details.Listed;
            if (details.Group == UnitDetails.Construction && details.HasListed) return details.Listed;
            return null;
        }

        // ---- Venue hours ----

        /// <summary>Opening and closing hour after one of them moved: the close stays at least an hour after the open.</summary>
        public static (int Open, int Close) ClampHours(double open, double close, bool movedOpen)
        {
            var nextOpen = (int)Math.Min(23, Math.Max(0, Math.Floor(open + 0.5)));
            var nextClose = (int)Math.Min(24, Math.Max(1, Math.Floor(close + 0.5)));
            if (nextClose <= nextOpen)
            {
                if (movedOpen) nextOpen = nextClose - 1;
                else nextClose = nextOpen + 1;
            }
            return (nextOpen, nextClose);
        }

        /// <summary>"08:00".</summary>
        /// <summary>A count as JavaScript prints it ("3", "2.5"), for the chart's labels.</summary>
        public static string NumberText(double value) => JsNumber.ToJsString(value);

        public static string HourText(int hour) => hour.ToString("00", CultureInfo.InvariantCulture) + ":00";

        // ---- Rows ----

        /// <summary>The evaluation word and its tone, as the Evaluación overlay colors it.</summary>
        public static (string Label, RowTone Tone) EvaluationView(StringTable strings, string? evaluation)
        {
            switch (evaluation)
            {
                case "good": return (strings.Get("value.evaluation.good"), RowTone.Good);
                case "fair": return (strings.Get("value.evaluation.fair"), RowTone.Warn);
                case "poor": return (strings.Get("value.evaluation.poor"), RowTone.Bad);
                default: return (strings.Get("value.evaluation.none"), RowTone.Plain);
            }
        }

        /// <summary>The rows below the title. Types without details have none, or an in-service row.</summary>
        public static List<UnitRow> Rows(UnitInspection view, StringTable strings, Func<string, string?>? unitLabelOf = null)
        {
            var rows = new List<UnitRow>();
            if (!view.HasDetails)
            {
                if (view.Type == "security" || view.Type == "subway-station") rows.Add(InService(strings));
                return rows;
            }
            var details = view.Details;
            switch (details.Group)
            {
                case UnitDetails.Lease:
                    LeaseRows(details, view.Type == "office", strings, rows);
                    break;
                case UnitDetails.Condo:
                    rows.Add(EvaluationRow(strings, details.Evaluation));
                    if (details.Appraisal > 0) rows.Add(new UnitRow("appraisal", strings.Get(StringKeys.UnitAppraisalCondo), UiFormat.Money(details.Appraisal), RowTone.Plain));
                    break;
                case UnitDetails.Hotel:
                    rows.Add(new UnitRow("status", strings.Get(StringKeys.UnitStatus), strings.Get(RoomStateKey(details.State)), RoomStateTone(details.State)));
                    rows.Add(EvaluationRow(strings, details.Evaluation));
                    break;
                case UnitDetails.Cinema:
                    if (details.FilmWeek.HasValue && details.FilmAgeDays.HasValue)
                    {
                        rows.Add(new UnitRow("film", strings.Get(StringKeys.UnitFilm), strings.Format(StringKeys.UnitFilmAge,
                            ("w", details.FilmWeek.Value.ToString(CultureInfo.InvariantCulture)),
                            ("age", details.FilmAgeDays.Value.ToString(CultureInfo.InvariantCulture))), RowTone.Plain));
                    }
                    break;
                case UnitDetails.Housekeeping:
                    rows.Add(new UnitRow("dirtyRooms", strings.Get(StringKeys.UnitDirtyRooms), details.DirtyRooms.ToString(CultureInfo.InvariantCulture), RowTone.Plain));
                    break;
                case UnitDetails.Venue:
                    rows.Add(new UnitRow("result", strings.Get(StringKeys.UnitResultToday), UiFormat.Money(details.ResultToday), MoneyTone(details.ResultToday)));
                    // A fast food has the hours slider, so the plain hours row would say it twice.
                    if (view.Type != "fast-food")
                    {
                        rows.Add(new UnitRow("hours", strings.Get(StringKeys.UnitHours), strings.Format(StringKeys.UnitHoursValue,
                            ("from", HourText(details.Opens)), ("to", HourText(details.Closes))), RowTone.Plain));
                    }
                    break;
                case UnitDetails.Security:
                    rows.Add(InService(strings));
                    break;
                case UnitDetails.Parking:
                    rows.Add(new UnitRow("status", strings.Get(StringKeys.UnitStatus), strings.Get("value.parking." + details.State), ParkingTone(details.State)));
                    var label = details.HolderUnitId == null ? null : unitLabelOf?.Invoke(details.HolderUnitId);
                    if (label != null) rows.Add(new UnitRow("usedBy", strings.Get(StringKeys.UnitParkingUsedBy), label, RowTone.Plain));
                    break;
                case UnitDetails.Service:
                    ServiceRows(details, strings, rows);
                    break;
                case UnitDetails.Construction:
                    rows.Add(new UnitRow("status", strings.Get(StringKeys.UnitStatus), strings.Get(StringKeys.ConstructionInProgress), RowTone.Plain));
                    break;
            }
            return rows;
        }

        static UnitRow InService(StringTable strings) =>
            new UnitRow("status", strings.Get(StringKeys.UnitStatus), strings.Get(StringKeys.ServiceActive), RowTone.Good);

        static UnitRow EvaluationRow(StringTable strings, string? evaluation)
        {
            var (label, tone) = EvaluationView(strings, evaluation);
            return new UnitRow("evaluation", strings.Get(StringKeys.UnitEvaluation), label, tone);
        }

        static void LeaseRows(UnitDetails lease, bool office, StringTable strings, List<UnitRow> rows)
        {
            var leased = lease.State == "occupied";
            rows.Add(new UnitRow("status", strings.Get(StringKeys.UnitStatus), strings.Get(leased ? "value.lease.occupied" : "value.lease.forRent"), leased ? RowTone.Good : RowTone.Plain));
            rows.Add(EvaluationRow(strings, lease.Evaluation));
            if (!office && lease.NextPaymentStep.HasValue)
            {
                rows.Add(new UnitRow("nextPayment", strings.Get(StringKeys.UnitNextPayment), WeekdayAndTime(strings, lease.NextPaymentStep.Value), RowTone.Plain));
            }
            if (lease.WeeklyRent.HasValue)
            {
                rows.Add(new UnitRow("weeklyRent", strings.Get(StringKeys.UnitWeeklyRent), UiFormat.Money(lease.WeeklyRent.Value), RowTone.Plain));
            }
        }

        static string WeekdayAndTime(StringTable strings, double step)
        {
            var day = (int)Math.Floor(step / CalendarText.StepsPerDay);
            return strings.Format(StringKeys.UnitWeekdayTime,
                ("weekday", CalendarText.Weekday(strings, CalendarText.WeekdayOf(day))),
                ("time", UiFormat.Time(step)));
        }

        static string RoomStateKey(string state)
        {
            switch (state)
            {
                case "occupied": return "value.room.occupied";
                case "dirty": return "value.room.dirty";
                case "infested": return "value.room.infested";
                default: return "value.room.free";
            }
        }

        static RowTone RoomStateTone(string state)
        {
            switch (state)
            {
                case "occupied": return RowTone.Good;
                case "dirty":
                case "infested": return RowTone.Bad;
                default: return RowTone.Plain;
            }
        }

        static RowTone ParkingTone(string state) => state == "assigned" ? RowTone.Good : state == "disconnected" ? RowTone.Bad : RowTone.Plain;

        static RowTone MoneyTone(double amount) => amount > 0 ? RowTone.Good : amount < 0 ? RowTone.Bad : RowTone.Plain;

        /// <summary>What a service or amenity unit does for the tower, and what it costs a week.</summary>
        static void ServiceRows(UnitDetails service, StringTable strings, List<UnitRow> rows)
        {
            rows.Add(InService(strings));
            void Row(string id, string labelKey, string value, RowTone tone = RowTone.Plain) => rows.Add(new UnitRow(id, strings.Get(labelKey), value, tone));
            if (service.Crew.HasValue)
            {
                Row("crew", StringKeys.UnitServiceCrew, strings.Format(StringKeys.ServiceCrew, ("count", service.Crew.Value.ToString(CultureInfo.InvariantCulture))));
            }
            if (service.DailyIncome.HasValue) Row("income", StringKeys.UnitServiceIncome, UiFormat.Money(service.DailyIncome.Value), RowTone.Good);
            if (service.HasCalm)
            {
                Row("calm", StringKeys.UnitServiceCalm, strings.Format(StringKeys.ServiceCalm,
                    ("percent", Rounded((1 - service.CalmFactor) * 100)),
                    ("cells", service.CalmCells.ToString(CultureInfo.InvariantCulture))), RowTone.Good);
            }
            if (service.NoiseKeep.HasValue)
            {
                Row("quiet", StringKeys.UnitServiceQuiet, strings.Format(StringKeys.ServiceQuiet, ("percent", Rounded((1 - service.NoiseKeep.Value) * 100))), RowTone.Good);
            }
            if (service.HasSynergy)
            {
                var names = new List<string>(service.SynergyTargets.Count);
                foreach (var target in service.SynergyTargets) names.Add(TypeName(strings, target));
                Row("synergy", StringKeys.UnitServiceSynergy, strings.Format(StringKeys.ServiceSynergy,
                    ("targets", string.Join(", ", names)),
                    ("percent", service.SynergyPercent.ToString(CultureInfo.InvariantCulture)),
                    ("levels", service.SynergyLevels.ToString(CultureInfo.InvariantCulture)),
                    ("cells", service.SynergyCells.ToString(CultureInfo.InvariantCulture))));
                Row("lifted", StringKeys.UnitServiceLifted, service.SynergyLifted.ToString(CultureInfo.InvariantCulture), service.SynergyLifted > 0 ? RowTone.Good : RowTone.Plain);
            }
            if (service.DailyReputation.HasValue)
            {
                Row("reputation", StringKeys.UnitServiceReputation, strings.Format(StringKeys.ServiceReputation, ("points", JsNumber.ToJsString(service.DailyReputation.Value))), RowTone.Good);
            }
            if (service.HasRamp)
            {
                Row("ramp", StringKeys.UnitServiceRamp, strings.Get(service.RampConnected ? StringKeys.ServiceRampConnected : StringKeys.ServiceRampCut),
                    service.RampConnected ? RowTone.Good : RowTone.Bad);
                Row("spaces", StringKeys.UnitServiceSpaces, service.RampSpaces.ToString(CultureInfo.InvariantCulture));
            }
            if (service.ServesPeople.HasValue)
            {
                Row("serves", StringKeys.UnitServiceServes, strings.Format(StringKeys.ServicePeople, ("count", UiFormat.Count((long)service.ServesPeople.Value))));
            }
            if (service.VisitorFactor.HasValue)
            {
                Row("visitors", StringKeys.UnitServiceVisitors, strings.Format(StringKeys.ServiceVisitors, ("percent", Rounded((service.VisitorFactor.Value - 1) * 100))), RowTone.Good);
            }
            Row("upkeep", StringKeys.UnitServiceUpkeep, strings.Format(StringKeys.ServiceUpkeep, ("amount", UiFormat.Money(service.Upkeep))));
        }

        /// <summary>Math.round as JavaScript does it: halves up.</summary>
        static string Rounded(double value) => Math.Floor(value + 0.5).ToString("F0", CultureInfo.InvariantCulture);

        // ---- People ----

        /// <summary>The people blocks of the unit: who lives, works, stays or is inside as a customer.</summary>
        public static List<PeopleGroup> PeopleGroups(UnitInspection view, StringTable strings)
        {
            var groups = new List<PeopleGroup>();
            if (!view.HasDetails) return groups;
            var details = view.Details;
            PeopleGroup Group(string id, string labelKey, IReadOnlyList<string> people, string kind, int columns = 0) =>
                new PeopleGroup(id, strings.Get(labelKey), people, kind, columns);
            switch (details.Group)
            {
                case UnitDetails.Condo:
                    groups.Add(Group("residents", StringKeys.UnitResidents, details.Residents, "resident"));
                    break;
                case UnitDetails.Hotel:
                    groups.Add(Group("tenants", StringKeys.UnitPeopleTenants, details.Tenants, "hotelGuest"));
                    break;
                case UnitDetails.Lease:
                    if (view.Type == "office")
                    {
                        groups.Add(Group("workers", StringKeys.UnitPeopleWorkers, details.Workers, "officeWorker", OfficePeopleColumns));
                    }
                    else
                    {
                        groups.Add(Group("staff", StringKeys.UnitPeopleStaff, details.Workers, "staff"));
                        groups.Add(Group("customers", StringKeys.UnitPeopleCustomers, details.Customers, "customer"));
                    }
                    break;
                case UnitDetails.Venue:
                    groups.Add(Group("staff", StringKeys.UnitPeopleStaff, details.Workers, "staff"));
                    groups.Add(Group("customers", StringKeys.UnitPeopleCustomers, details.Customers, "customer"));
                    break;
                case UnitDetails.Housekeeping:
                    groups.Add(Group("maids", StringKeys.UnitPeopleMaids, details.Workers, "maid"));
                    break;
                case UnitDetails.Service:
                    if (details.HasWorkers) groups.Add(Group("builders", StringKeys.UnitPeopleBuilders, details.Workers, "builder"));
                    break;
                case UnitDetails.Cleaning:
                    groups.Add(Group("cleaners", StringKeys.UnitPeopleCleaners, details.Workers, "cleaner"));
                    break;
                case UnitDetails.Security:
                    groups.Add(Group("officers", StringKeys.UnitPeopleOfficers, details.Officers, "police"));
                    break;
                case UnitDetails.Parking:
                    if (details.Holder != null && details.HolderKind != null)
                    {
                        groups.Add(Group("holder", StringKeys.UnitPeopleHolder, new[] { details.Holder }, details.HolderKind));
                    }
                    break;
                case UnitDetails.Cinema:
                    if (details.Workers.Count > 0) groups.Add(Group("staff", StringKeys.UnitPeopleStaff, details.Workers, "staff"));
                    groups.Add(Group("audience", StringKeys.UnitPeopleAudience, details.Customers, "audience"));
                    break;
                case UnitDetails.Visit:
                    groups.Add(view.Type == "medical-center"
                        ? Group("doctors", StringKeys.UnitPeopleDoctors, details.Workers, "doctor")
                        : Group("staff", StringKeys.UnitPeopleStaff, details.Workers, "staff"));
                    groups.Add(Group("customers", StringKeys.UnitPeopleCustomers, details.Customers, "customer"));
                    break;
            }
            return groups;
        }

        // ---- Chart ----

        static float Round1(double value) => (float)(Math.Floor(value * 10 + 0.5) / 10);

        /// <summary>Where an hour of the day falls across the plot: 00:00 on the left edge, 24:00 on the right.</summary>
        static float HourX(double hour) => Round1(hour / VenueChart.DayHours * VenueChart.Width);

        static void Line(List<double> values, int startHour, double max, List<ChartPoint> points)
        {
            for (var index = 0; index < values.Count; index++)
            {
                var y = VenueChart.Height - values[index] / max * VenueChart.Height;
                points.Add(new ChartPoint(HourX(startHour + index + 0.5), Round1(y)));
            }
        }

        /// <summary>The customers chart of a venue's details: the whole day, one vertical scale, the closed hours veiled.</summary>
        public static VenueChart Chart(UnitDetails venue)
        {
            var chart = new VenueChart();
            var hours = Math.Max(1, venue.Closes - venue.Opens);
            var max = 1.0;
            foreach (var value in venue.Today) max = Math.Max(max, value);
            foreach (var value in venue.Average) max = Math.Max(max, value);
            chart.Max = max;
            chart.StartHour = venue.Opens;
            chart.Hours = hours;
            chart.From = HourText(0);
            chart.To = HourText(VenueChart.DayHours);
            Line(venue.Today, venue.Opens, max, chart.Today);
            Line(venue.Average, venue.Opens, max, chart.Average);
            var opensX = HourX(venue.HoursOpen);
            var closesX = HourX(venue.HoursClose);
            if (opensX > 0) chart.Closed.Add(new ChartSpan(0, opensX));
            var after = Round1(VenueChart.Width - closesX);
            if (after > 0) chart.Closed.Add(new ChartSpan(closesX, after));
            for (var index = 0; index < hours; index++) chart.PointX.Add(HourX(venue.Opens + index + 0.5));
            chart.TodayValues.AddRange(venue.Today);
            chart.AverageValues.AddRange(venue.Average);
            return chart;
        }

        /// <summary>The finance rows a unit of this type always shows, money or not.</summary>
        public static string[] FinanceCategoriesOf(string type)
        {
            switch (type)
            {
                case "parking-space": return new[] { "parking" };
                case "viewpoint":
                case "data-center": return new[] { "venues" };
                case "cinema": return new[] { "venues", "films", "upkeep" };
                case "fast-food":
                case "restaurant":
                case "party-hall": return new[] { "venues", "upkeep" };
                default: return Array.Empty<string>();
            }
        }

        // ---- Upgrades and the film ----

        /// <summary>The upgrades the unit's type can buy, in catalog order; empty when it has none.</summary>
        public static List<UpgradeRow> UpgradeRows(UnitInspection view, double money, bool gone, StringTable strings) =>
            UpgradeRows(view.Upgrades, money, gone, strings);

        /// <summary>The upgrade rows of a unit or of a lobby (the lobby window shows the same rows).</summary>
        public static List<UpgradeRow> UpgradeRows(IReadOnlyList<UpgradeView> upgrades, double money, bool gone, StringTable strings)
        {
            var rows = new List<UpgradeRow>(upgrades.Count);
            foreach (var upgrade in upgrades)
            {
                var top = !upgrade.NextPrice.HasValue;
                var shortOfMoney = upgrade.NextPrice.HasValue && money < upgrade.NextPrice.Value;
                rows.Add(new UpgradeRow
                {
                    Id = upgrade.Id,
                    Label = strings.Get("window.unit.upgrade." + upgrade.Id),
                    LevelText = upgrade.Level.ToString(CultureInfo.InvariantCulture) + "/" + upgrade.MaxLevel.ToString(CultureInfo.InvariantCulture),
                    PriceText = upgrade.NextPrice.HasValue ? UiFormat.Money(upgrade.NextPrice.Value) : null,
                    Disabled = gone || top || shortOfMoney,
                    Tooltip = shortOfMoney && !gone ? strings.Error("INSUFFICIENT_FUNDS") : null,
                });
            }
            return rows;
        }

        public static FilmChangeState FilmChange(double money, bool gone, StringTable strings)
        {
            if (gone) return new FilmChangeState(true, null);
            var shortOfMoney = money < FilmChangeCost;
            return new FilmChangeState(shortOfMoney, shortOfMoney ? strings.Error("INSUFFICIENT_FUNDS") : null);
        }

        // ---- Evaluation reasons ----

        /// <summary>The words of each evaluated unit: a price over or under the fair price, and too far.</summary>
        static bool WordsOf(string type, out string? dear, out string? cheap, out string far)
        {
            switch (type)
            {
                case "office":
                    dear = StringKeys.ReasonDearRent;
                    cheap = StringKeys.ReasonCheapRent;
                    far = StringKeys.ReasonFarOffice;
                    return true;
                case "retail-shop":
                    dear = StringKeys.ReasonDearRent;
                    cheap = StringKeys.ReasonCheapRent;
                    far = StringKeys.ReasonFarShop;
                    return true;
                case "condo":
                    // A condo's grade does not depend on its sale price, so the price is never a reason.
                    dear = null;
                    cheap = null;
                    far = StringKeys.ReasonFarCondo;
                    return true;
                case "single-room":
                case "double-room":
                case "suite":
                    dear = StringKeys.ReasonDearRate;
                    cheap = StringKeys.ReasonCheapRate;
                    far = StringKeys.ReasonFarRoom;
                    return true;
                default:
                    dear = cheap = null;
                    far = "";
                    return false;
            }
        }

        /// <summary>
        /// Why a unit has its grade, as what is good or bad about the place: a price over the fair
        /// price, calm or the main cause of the occupants' stress, the parking its people ask for and
        /// the services nearby. A price under the fair price is in favor; a price equal to it is not
        /// listed. Null when the view has no parts.
        /// </summary>
        public static UnitReasons? Reasons(UnitInspection view, StringTable strings)
        {
            if (!WordsOf(view.Type, out var dear, out var cheap, out var far)) return null;
            if (!view.HasDetails) return null;
            var details = view.Details;
            var group = details.Group;
            if ((group != UnitDetails.Lease && group != UnitDetails.Condo && group != UnitDetails.Hotel) || !details.HasEvaluationParts) return null;
            var parts = details.EvaluationParts;
            var reasons = new UnitReasons();
            if (dear != null && details.Price > parts.FairPrice) reasons.Bad.Add(strings.Get(dear));
            else if (cheap != null && details.Price < parts.FairPrice) reasons.Good.Add(strings.Get(cheap));
            if (parts.OccupantScore < CalmWorkersScore)
            {
                reasons.Good.Add(strings.Get(StringKeys.ReasonCalm));
            }
            else
            {
                var cause = parts.MainCause;
                if (cause != null && cause != "calm") reasons.Bad.Add(cause == "walk" ? strings.Get(far) : strings.Get("window.unit.reason.cause." + cause));
            }
            if (parts.Parking == "has") reasons.Good.Add(strings.Get(StringKeys.ReasonParking));
            else if (parts.Parking == "missing") reasons.Bad.Add(strings.Get(StringKeys.ReasonNoParking));
            foreach (var type in parts.Synergies)
            {
                reasons.Good.Add(strings.Format(StringKeys.ReasonNear, ("name", TypeName(strings, type))));
            }
            return reasons;
        }

        /// <summary>The reasons as tooltip lines with no headings: each one in favor "+ " in green, each one against "- " in red.</summary>
        public static List<ReasonLine> ReasonLines(UnitReasons reasons)
        {
            var lines = new List<ReasonLine>(reasons.Good.Count + reasons.Bad.Count);
            foreach (var reason in reasons.Good) lines.Add(new ReasonLine("+ " + reason, RowTone.Good));
            foreach (var reason in reasons.Bad) lines.Add(new ReasonLine("- " + reason, RowTone.Bad));
            return lines;
        }
    }
}

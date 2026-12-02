using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Today's numbers of a fast food or restaurant, for its unit window (TS `FoodVenueSummary`).</summary>
    public sealed class FoodVenueSummaryData
    {
        /// <summary>Customers served today.</summary>
        public double Served { get; set; }
        /// <summary>Outside customers inside right now.</summary>
        public double Inside { get; set; }
        /// <summary>Counting hours: the venue opens at `Opens` and closes at `Closes`.</summary>
        public double Opens { get; set; }
        public double Closes { get; set; }
        /// <summary>What the day pays if it ended now.</summary>
        public double ResultToday { get; set; }
        /// <summary>Visits per hour from `Opens` up to the current hour; the whole day once it is closed.</summary>
        public List<double> Today { get; set; } = new List<double>();
        /// <summary>Average visits per hour of the last finished days, over the same hours; empty before the first.</summary>
        public List<double> Average { get; set; } = new List<double>();
    }

    /// <summary>Port of venues.ts: visit counts, the day roll and the daily payouts of venues.</summary>
    public static class Venues
    {
        /// <summary>"resident", "office-worker", "hotel-guest" or "outside-customer".</summary>
        public delegate void VisitObserver(string source, string type);

        private static readonly string[] VenueTypes = Balance.VenuePayoutHours.Keys.ToArray();

        private static VisitObserver? _visitObserver;

        /// <summary>Reports every counted visit to `observer` until called with null; for balance scripts.</summary>
        public static void ObserveVenueVisits(VisitObserver? observer) => _visitObserver = observer;

        private static bool IsVenue(Unit unit) => Units.IsVenueType(unit.Type) && unit.Venue != null;

        private static double HourStep(double hour) => hour * Calendar.StepsPerHour;

        /// <summary>0 or 1 for the show the step of the day falls in, or null between shows.</summary>
        private static int? CinemaShowAt(double stepOfDay)
        {
            for (var show = 0; show < Balance.CinemaShowHours.Length; show++)
            {
                var start = HourStep(Balance.CinemaShowHours[show]);
                if (stepOfDay >= start && stepOfDay < start + HourStep(Balance.CinemaShowLengthHours)) return show;
            }
            return null;
        }

        /// <summary>Steps of the day between which visits count: payout hours, or 10:00 to 20:00 for a shop.</summary>
        private static (double From, double To)? CountingSteps(string type)
        {
            if (type == "retail-shop")
            {
                var hours = PeopleSchedules.VenueHours["retail-shop"];
                return (hours.Open * Calendar.StepsPerMinute, hours.Close * Calendar.StepsPerMinute);
            }
            if (!Units.IsVenueType(type)) return null;
            var payout = Balance.VenuePayoutHours[type];
            return (HourStep(payout.Opens), HourStep(payout.Pays));
        }

        private static bool CountsVisitsNow(Unit unit, double stepOfDay)
        {
            if (unit.Type == "retail-shop" && unit.Lease == null) return false;
            var steps = CountingSteps(unit.Type);
            return steps != null && stepOfDay >= steps.Value.From && stepOfDay < steps.Value.To;
        }

        private static bool IsBetweenCinemaShows(Unit unit, double stepOfDay) =>
            unit.Type == "cinema" && CinemaShowAt(stepOfDay) == null;

        /// <summary>Adds a visit to the payout counts: a cinema counts the show it falls in.</summary>
        private static void AddPayoutVisit(Unit unit, double stepOfDay)
        {
            var venue = unit.Venue!;
            if (unit.Type == "cinema" && CinemaShowAt(stepOfDay) == 1) venue.EveningShowVisits += 1;
            else venue.Visits += 1;
        }

        private const int HoursPerDay = 24;
        private const int HourlyDaysKept = 7;

        private static List<double> EmptyHours() => Enumerable.Repeat(0.0, HoursPerDay).ToList();

        private static List<double> WithVisitAt(List<double>? hourly, double stepOfDay)
        {
            var hours = hourly != null ? new List<double>(hourly) : EmptyHours();
            var hour = (int)Math.Floor(stepOfDay / Calendar.StepsPerHour);
            while (hours.Count <= hour) hours.Add(0);
            hours[hour] = hours[hour] + 1;
            return hours;
        }

        /// <summary>
        /// Counts a visit that starts now in a venue or retail shop. Visits outside the counting hours,
        /// entries to a cinema between its shows and visits to a shop without a tenant are not counted.
        /// The stress of the trip that brought the person, when it was walked, feeds the next day's
        /// outside customers. Returns whether the visit was counted.
        /// </summary>
        public static bool CountVenueVisit(TowerState state, Unit counted, double? tripStress = null, string source = "outside-customer")
        {
            var stepOfDay = state.Step % Clock.StepsPerDay;
            if (counted.Venue == null || !CountsVisitsNow(counted, stepOfDay)) return false;
            if (IsBetweenCinemaShows(counted, stepOfDay)) return false;
            StepCopy.WritableUnit(state, counted);
            var unit = counted;
            var venue = unit.Venue;
            if (IsVenue(unit)) AddPayoutVisit(unit, stepOfDay);
            unit.Used = true;
            venue.CountToday += 1;
            venue.Hourly = WithVisitAt(venue.Hourly, stepOfDay);
            Leases.RecordShopVisit(state, unit);
            _visitObserver?.Invoke(source, unit.Type);
            if (tripStress != null)
            {
                venue.StressSum += tripStress.Value;
                venue.StressTrips += 1;
            }
            return true;
        }

        /// <summary>Counts a visit to the unit with this id; throws if it keeps no visit counts.</summary>
        public static bool RecordVenueVisit(TowerState state, string id, double? tripStress = null)
        {
            if (!state.Units.TryGetValue(id, out var unit) || unit.Venue == null)
            {
                throw new InvalidOperationException("Unit " + id + " is not a food, entertainment or retail venue");
            }
            return CountVenueVisit(state, unit, tripStress);
        }

        /// <summary>
        /// Starts a new day at 00:00 (stars spec 3.2): today's count becomes the previous-day count and
        /// the stress sums start again. Returns the average trip stress of the day that ended, or null
        /// when no walked trip reached the venue.
        /// </summary>
        public static double? RollVenueDay(VenueDay venue)
        {
            double? averageStress = venue.StressTrips == 0 ? (double?)null : Math.Floor(venue.StressSum / venue.StressTrips);
            var past = new List<List<double>>(venue.PastHourly ?? new List<List<double>>());
            past.Add(venue.Hourly ?? EmptyHours());
            venue.PastHourly = past.Skip(Math.Max(0, past.Count - HourlyDaysKept)).ToList();
            venue.Hourly = EmptyHours();
            venue.PreviousDayCount = venue.CountToday;
            venue.CountToday = 0;
            venue.StressSum = 0;
            venue.StressTrips = 0;
            return averageStress;
        }

        /// <summary>
        /// What a day pays for this many customers. A fast food or restaurant earns on every customer: the
        /// result runs in a straight line between the bracket amounts, so each customer served adds to it
        /// and the loss at 0 customers turns into the first gain at the first bracket. The other venues pay
        /// the amount of the last bracket reached.
        /// </summary>
        public static double VenueResult(string type, double customers)
        {
            var brackets = Balance.DailyIncomeBrackets[type];
            if (type != "fast-food" && type != "restaurant") return AmountFor(brackets, customers);
            var previous = brackets[0];
            foreach (var bracket in brackets)
            {
                if (customers < bracket.MinCustomers)
                {
                    var span = bracket.MinCustomers - previous.MinCustomers;
                    var share = (customers - previous.MinCustomers) / span;
                    return JsMath.Round(previous.Amount + (bracket.Amount - previous.Amount) * share);
                }
                previous = bracket;
            }
            return previous.Amount;
        }

        private static double AmountFor(IncomeBracket[] brackets, double customers)
        {
            double amount = 0;
            foreach (var bracket in brackets)
            {
                if (customers >= bracket.MinCustomers) amount = bracket.Amount;
            }
            return amount;
        }

        private static double CustomersOf(Unit unit)
        {
            var venue = unit.Venue!;
            return unit.Type == "cinema" ? Math.Floor((venue.Visits + venue.EveningShowVisits) / 2) : venue.Visits;
        }

        private static bool WasOpenToday(Unit unit, double step)
        {
            var openingStep = Math.Floor(step / Clock.StepsPerDay) * Clock.StepsPerDay + HourStep(Balance.VenuePayoutHours[unit.Type].Opens);
            return unit.PlacedAtStep <= openingStep && unit.ActiveToday;
        }

        private static string? LossNews(string type) =>
            type == "fast-food" ? "news.fastFoodLoss" : type == "restaurant" ? "news.restaurantLoss" : null;

        /// <summary>A cinema with a young film or a party hall that pays nothing says why (messages MSG-09, MSG-10).</summary>
        private static string? UnpaidVenueNews(TowerState state, Unit unit)
        {
            if (unit.Type == "party-hall") return "news.partyHallEmpty";
            var filmIsYoung = (Films.FilmAgeDays(state, unit) ?? 0) < Balance.CinemaChangeFilmFromAgeDays;
            return unit.Type == "cinema" && filmIsYoung ? "news.cinemaLowAudience" : null;
        }

        private static void PayOut(StepContext context, Unit unit)
        {
            var state = context.State;
            var customers = CustomersOf(unit);
            double? result = null;
            if (WasOpenToday(unit, state.Step))
            {
                var amount = VenueResult(unit.Type, customers);
                result = amount;
                if (amount > 0)
                {
                    var paid = Money.CreditMoney(state, "venues", Milestones.WithMilestoneBonus(state, unit.Type, amount));
                    Money.PushUnitMoney(context, unit.Id, paid, "dailyPayout");
                }
                if (amount < 0)
                {
                    Money.ChargeMoney(state, "venues", -amount);
                    Money.PushUnitMoney(context, unit.Id, amount, "dailyPayout");
                    var lossNews = LossNews(unit.Type);
                    if (lossNews != null) context.Events.AddRange(News.EmitNews(state, lossNews, new NewsTarget { UnitId = unit.Id }));
                }
                if (amount == 0)
                {
                    var unpaidNews = UnpaidVenueNews(state, unit);
                    if (unpaidNews != null) context.Events.AddRange(News.EmitNews(state, unpaidNews, new NewsTarget { UnitId = unit.Id }));
                }
            }
            unit.Venue!.Yesterday = new VenueYesterday { Visits = customers, Result = result };
            unit.Venue.Visits = 0;
            unit.Venue.EveningShowVisits = 0;
        }

        private static ScheduledHook PayoutHook(string type) => new ScheduledHook(
            "venue-payout-" + type,
            HookSchedule.EveryDay(Balance.VenuePayoutHours[type].Pays, 0),
            (context, _) =>
            {
                foreach (var unit in context.State.Units.Values.ToList())
                {
                    if (unit.Type != type || !IsVenue(unit)) continue;
                    StepCopy.WritableUnit(context.State, unit);
                    PayOut(context, unit);
                }
            });

        /// <summary>One daily hook per venue type, each at the type's payout time.</summary>
        public static readonly IReadOnlyList<ScheduledHook> VenuePayoutHooks = VenueTypes.Select(PayoutHook).ToArray();

        private static double AverageOf(List<List<double>> days, int hour)
        {
            double total = 0;
            foreach (var day in days) total += hour < day.Count ? day[hour] : 0;
            return JsMath.Round((total / days.Count) * 10) / 10;
        }

        /// <summary>Today's numbers of a fast food or restaurant, for its unit window.</summary>
        public static FoodVenueSummaryData? FoodVenueSummary(TowerState state, Unit unit)
        {
            if (!IsVenue(unit) || (unit.Type != "fast-food" && unit.Type != "restaurant")) return null;
            var payout = Balance.VenuePayoutHours[unit.Type];
            var opens = (int)payout.Opens;
            var pays = (int)payout.Pays;
            var stepOfDay = state.Step % Clock.StepsPerDay;
            var lastHour = JsMath.Min(pays - 1, Math.Floor(stepOfDay / Calendar.StepsPerHour));
            List<double> Hours(List<double>? counts)
            {
                var hours = new List<double>();
                for (var index = 0; index < pays - opens; index++)
                {
                    var hour = opens + index;
                    hours.Add(counts != null && hour < counts.Count ? counts[hour] : 0);
                }
                return hours;
            }
            var venue = unit.Venue!;
            var past = venue.PastHourly ?? new List<List<double>>();
            var average = new List<double>();
            for (var index = 0; index < pays - opens; index++) average.Add(past.Count == 0 ? 0 : AverageOf(past, opens + index));
            return new FoodVenueSummaryData
            {
                Served = venue.Visits,
                Inside = VenueVisitors.CustomersInsideVenue(state, Units.UnitNumber(unit.Id)),
                Opens = opens,
                Closes = pays,
                ResultToday = VenueResult(unit.Type, venue.Visits),
                Today = lastHour < opens ? new List<double>() : Hours(venue.Hourly).Take((int)(lastHour - opens + 1)).ToList(),
                Average = past.Count == 0 ? new List<double>() : average,
            };
        }
    }
}

using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Yesterday in numbers, for the 07:00 notice.</summary>
    public sealed class MorningReportData
    {
        /// <summary>Yesterday's income plus expenses (expenses are negative).</summary>
        public double Net { get; set; }
        /// <summary>Rentable units taken, from 0 to 100; null when the tower has none.</summary>
        public double? OccupancyPercent { get; set; }
        public double RentableUnits { get; set; }
        public double PoorUnits { get; set; }
    }

    /// <summary>Port of morning-report.ts.</summary>
    public static class MorningReport
    {
        /// <summary>Below this share of rentable units taken, the report suggests lower prices.</summary>
        public const double ReportVacancyPercent = 50;
        /// <summary>The vacancy tip needs at least this many rentable units to mean anything.</summary>
        public const double ReportVacancyMinUnits = 4;

        private static bool IsRentable(Unit unit) =>
            unit.Type == "office" || unit.Type == "condo" || unit.Type == "retail-shop" || Units.IsHotelRoomType(unit.Type);

        /// <summary>A hotel room counts as taken when a party checked in during the last day.</summary>
        private static bool IsTaken(Unit unit, double step)
        {
            if (unit.Hotel != null) return unit.Hotel.CheckInStep != null && unit.Hotel.CheckInStep > step - Clock.StepsPerDay;
            return unit.Lease != null || unit.Sale != null;
        }

        /// <summary>TS `morningReport`; a member cannot have the name of its class.</summary>
        public static MorningReportData MorningReportOf(TowerState state)
        {
            var yesterday = state.Ledger.Yesterday ?? new CategoryTotals { Income = 0, Expense = 0 };
            double rentableUnits = 0;
            double taken = 0;
            double poorUnits = 0;
            foreach (var unit in state.Units.Values)
            {
                if (!IsRentable(unit)) continue;
                rentableUnits += 1;
                if (IsTaken(unit, state.Step)) taken += 1;
                if (unit.Evaluation == "poor") poorUnits += 1;
            }
            return new MorningReportData
            {
                Net = yesterday.Income + yesterday.Expense,
                OccupancyPercent = rentableUnits == 0 ? (double?)null : JsMath.Round(taken / rentableUnits * 100),
                RentableUnits = rentableUnits,
                PoorUnits = poorUnits,
            };
        }

        /// <summary>
        /// Every day at 07:00 a notice sums up yesterday, followed by at most one tip: units graded poor
        /// first, then many empty units, then a day that lost money.
        /// </summary>
        public static readonly ScheduledHook MorningReportHook = new ScheduledHook(
            "morning-report",
            HookSchedule.EveryDay(7, 0),
            (context, _) =>
            {
                var state = context.State;
                if (state.Ledger.Yesterday == null) return;
                var report = MorningReportOf(state);
                context.Events.AddRange(News.EmitNews(state, "news.morningReport", new NewsTarget
                {
                    Params = new NoticeParams { Amount = report.Net, N = report.OccupancyPercent ?? 0 },
                }));
                if (report.PoorUnits > 0)
                {
                    context.Events.AddRange(News.EmitNews(state, "news.reportPoorUnits", new NewsTarget
                    {
                        Params = new NoticeParams { N = report.PoorUnits },
                    }));
                }
                else if (report.OccupancyPercent != null &&
                    report.RentableUnits >= ReportVacancyMinUnits &&
                    report.OccupancyPercent < ReportVacancyPercent)
                {
                    context.Events.AddRange(News.EmitNews(state, "news.reportVacant"));
                }
                else if (report.Net < 0)
                {
                    context.Events.AddRange(News.EmitNews(state, "news.reportLoss"));
                }
            });
    }
}

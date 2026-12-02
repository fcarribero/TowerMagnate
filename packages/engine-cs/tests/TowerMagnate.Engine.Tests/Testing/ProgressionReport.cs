using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of testing/progression-report.ts.</summary>
    internal static class ProgressionReport
    {
        private static readonly double[] Ratings = { 2, 3, 4, 5, 6 };

        private static string RatingName(double stars) => stars == 6 ? "Torre" : JsNumber.ToJsString(stars) + " stars";

        /// <summary>Like toLocaleString('en-US'): thousands separators, at most three decimals.</summary>
        private static string Locale(double amount) => amount.ToString("#,##0.###", CultureInfo.InvariantCulture);

        private static string Money(double amount)
        {
            var sign = amount < 0 ? "-" : "";
            return sign + "$" + Locale(Math.Abs(amount));
        }

        /// <summary>The game day a rating came, counting the first day as day 1; null if it never came.</summary>
        private static int? DayOf(ProgressionRun run, double stars)
        {
            var reached = run.StarDays.FirstOrDefault(entry => entry.Stars == stars);
            return reached != null ? reached.Day + 1 : (int?)null;
        }

        private static int Median(IEnumerable<int> values)
        {
            var sorted = values.OrderBy(value => value).ToList();
            return sorted[sorted.Count / 2];
        }

        private static string SummaryRow(IReadOnlyList<ProgressionRun> runs, double stars)
        {
            var days = runs.Select(run => DayOf(run, stars)).ToList();
            var cells = days.Select(day => day == null ? "-" : day.Value.ToString(CultureInfo.InvariantCulture));
            var reached = days.Where(day => day != null).Select(day => day!.Value).ToList();
            var all = reached.Count == runs.Count;
            var middle = all ? Median(reached).ToString(CultureInfo.InvariantCulture) : "-";
            var spread = all ? reached.Min() + " to " + reached.Max() : "-";
            return "| " + RatingName(stars) + " | " + string.Join(" | ", cells) + " | " + middle + " | " + spread + " |";
        }

        private static string WeekRow(DaySample sample) =>
            string.Join(" | ", new[]
            {
                "",
                (sample.Day + 1).ToString(CultureInfo.InvariantCulture),
                JsNumber.ToJsString(sample.Stars),
                Locale(sample.Population),
                Money(sample.Money),
                JsNumber.ToJsString(sample.LeasedOffices) + " of " + JsNumber.ToJsString(sample.Offices),
                JsNumber.ToJsString(sample.Venues),
                JsNumber.ToJsString(sample.Cars),
                "",
            });

        private static string Percent(double part, double whole) =>
            whole == 0 ? "-" : (part / whole * 100).ToString("F1", CultureInfo.InvariantCulture) + "%";

        private static string VisitRow(StarDay entry)
        {
            var visits = entry.Visits;
            var total = visits.Resident + visits.OfficeWorker + visits.HotelGuest + visits.OutsideCustomer;
            return string.Join(" | ", new[]
            {
                "",
                RatingName(entry.Stars),
                (entry.Day + 1).ToString(CultureInfo.InvariantCulture),
                JsNumber.ToJsString(visits.Resident),
                JsNumber.ToJsString(visits.OfficeWorker),
                JsNumber.ToJsString(visits.HotelGuest),
                JsNumber.ToJsString(visits.OutsideCustomer),
                JsNumber.ToJsString(total),
                Locale(entry.Population),
                Percent(total, entry.Population),
                "",
            }).Trim();
        }

        /// <summary>Game days to each rating per seed, then a weekly trace of every seed.</summary>
        public static string FormatProgressionReport(IReadOnlyList<ProgressionRun> runs, int maxDays)
        {
            var lines = new List<string>();
            var seeds = runs.Select(run => "Seed " + JsNumber.ToJsString(run.Seed)).ToList();
            lines.Add("Game day each rating came, by seed; \"-\" means not within " + maxDays + " days.");
            lines.Add("");
            lines.Add("| Rating | " + string.Join(" | ", seeds) + " | Median | Spread |");
            lines.Add("|---|" + string.Concat(seeds.Select(_ => "---|")) + "---|---|");
            foreach (var stars in Ratings) lines.Add(SummaryRow(runs, stars));
            foreach (var run in runs)
            {
                lines.Add("");
                lines.Add("### Seed " + JsNumber.ToJsString(run.Seed));
                lines.Add("");
                lines.Add("| Day | Stars | Population | Money | Leased offices | Venues | Cars |");
                lines.Add("|---|---|---|---|---|---|---|");
                foreach (var sample in run.Samples)
                {
                    if (sample.Day % 7 == 6 || ReferenceEquals(sample, run.Samples[run.Samples.Count - 1]))
                    {
                        lines.Add(WeekRow(sample).Trim());
                    }
                }
                lines.Add("");
                lines.Add("Venue visits of the previous day when each rating came.");
                lines.Add("");
                lines.Add("| Rating | Day | Residents | Office workers | Hotel guests | Outside customers | Venues | Population | Share |");
                lines.Add("|---|---|---|---|---|---|---|---|---|");
                foreach (var entry in run.StarDays) lines.Add(VisitRow(entry));
                var failures = run.FailedCommands.Entries.ToList();
                failures.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
                if (failures.Count > 0)
                {
                    var text = string.Join(", ", failures.Select(pair => pair.Key + " " + JsNumber.ToJsString(pair.Value)));
                    lines.Add("");
                    lines.Add("Refused commands: " + text + ".");
                }
            }
            return string.Join("\n", lines) + "\n";
        }
    }
}

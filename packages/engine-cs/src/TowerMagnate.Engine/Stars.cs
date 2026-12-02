using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>One requirement of the next rating and whether the tower meets it.</summary>
    public sealed class RequirementStatus
    {
        public RequirementStatus(string requirement, bool met)
        {
            Requirement = requirement;
            Met = met;
        }

        public string Requirement { get; }
        public bool Met { get; }
    }

    /// <summary>Port of stars.ts.</summary>
    public static class Stars
    {
        private const double StarCheckHour = 17;

        /// <summary>Requirements of each step besides population, in the order their notices are shown.</summary>
        private static readonly string[][] RequirementsByRating =
        {
            Array.Empty<string>(),
            Array.Empty<string>(),
            new[] { "security" },
            new[] { "vip", "suites", "recycling", "medical", "parking" },
            new[] { "recycling", "medical", "parking", "subway" },
            new[] { "cathedral", "wedding" },
            Array.Empty<string>(),
        };

        private static readonly IReadOnlyDictionary<string, string> BlockedNews = new Dictionary<string, string>
        {
            ["security"] = "news.starBlockedSecurity",
            ["vip"] = "news.starBlockedVip",
            ["suites"] = "news.starBlockedSuites",
            ["recycling"] = "news.starBlockedRecycling",
            ["medical"] = "news.starBlockedMedical",
            ["parking"] = "news.starBlockedParking",
            ["subway"] = "news.starBlockedSubway",
        };

        /// <summary>The steps `Start <= s < End` whose medical and parking failures block a check (stars.md 6).</summary>
        private readonly struct CheckWindow
        {
            public CheckWindow(double start, double end)
            {
                Start = start;
                End = end;
            }

            public double Start { get; }
            public double End { get; }
        }

        private static double CountUnits(TowerState state, string type) => state.Units.Values.Count(unit => unit.Type == type);

        private static bool IsUsableSuite(Unit unit) => unit.Type == "suite" && unit.Hotel?.State != "infested";

        private static bool IsWeekday(double day)
        {
            var weekday = Calendar.WeekdayOfDay(day);
            return weekday != Calendar.Weekdays.Saturday && weekday != Calendar.Weekdays.Sunday;
        }

        /// <summary>The previous weekday 17:00 for a check at `checkStep`: yesterday's, or Friday's on a Monday.</summary>
        private static double PreviousCheckStep(double checkStep)
        {
            var day = Math.Floor(checkStep / Clock.StepsPerDay);
            var daysBack = Calendar.WeekdayOfDay(day) == Calendar.Weekdays.Monday ? 3 : 1;
            return checkStep - daysBack * Clock.StepsPerDay;
        }

        /// <summary>
        /// Where the window of the next check starts: the latest weekday 17:00 at or before `step`.
        /// Before the first check of the game it is step 0.
        /// </summary>
        public static double NextCheckWindowStart(double step)
        {
            var day = Math.Floor(step / Clock.StepsPerDay);
            while (day >= 0)
            {
                var checkStep = day * Clock.StepsPerDay + StarCheckHour * Calendar.StepsPerHour;
                if (IsWeekday(day) && checkStep <= step) return checkStep;
                day -= 1;
            }
            return 0;
        }

        private static bool FailedIn(double? failureStep, CheckWindow window) =>
            failureStep != null && failureStep >= window.Start && failureStep < window.End;

        private static bool IsMet(string requirement, TowerState state, double population, CheckWindow window)
        {
            switch (requirement)
            {
                case "security":
                    return CountUnits(state, "security") >= 1;
                case "vip":
                    return state.VipApproved;
                case "suites":
                    return state.Units.Values.Count(IsUsableSuite) >= Balance.SuitesForFourStars;
                case "recycling":
                    return CountUnits(state, "recycling-center") * Balance.RecyclingPeoplePerCenter >= population;
                case "medical":
                    return CountUnits(state, "medical-center") >= 1 && !FailedIn(state.LastMedicalFailureStep, window);
                case "parking":
                    return !FailedIn(state.LastParkingFailureStep, window);
                case "subway":
                    return CountUnits(state, "subway-station") >= 1;
                case "cathedral":
                    return CountUnits(state, "cathedral") >= 1;
                case "wedding":
                    return state.Stars == 6;
                default:
                    throw new InvalidOperationException("Unknown star requirement " + requirement);
            }
        }

        private static string[] RequirementsOf(double stars) => RequirementsByRating[(int)stars];

        private static List<RequirementStatus> StatusOf(TowerState state, double population, CheckWindow window) =>
            RequirementsOf(state.Stars).Select(requirement => new RequirementStatus(requirement, IsMet(requirement, state, population, window))).ToList();

        /// <summary>
        /// The window a check made right now looks at: from the latest weekday 17:00 before this step up
        /// to now, so a failure counts until the 17:00 check that follows it has gone by.
        /// </summary>
        private static CheckWindow RunningWindow(TowerState state) =>
            new CheckWindow(NextCheckWindowStart(state.Step - 1), state.Step + 1);

        /// <summary>
        /// The next step's requirements besides population, as the next check would see them if it ran
        /// now. Empty at Torre.
        /// </summary>
        public static List<RequirementStatus> NextStarRequirements(TowerState state) =>
            StatusOf(state, Population.PopulationOf(state).Total, RunningWindow(state));

        private static List<string> UnitsUnlockedAt(double stars) =>
            Shared.Units.UnitTypes.Where(type => Balance.UnitCatalog[type].UnlockStars == stars).ToList();

        private static double ThresholdOf(double stars) => Balance.StarPopulationThresholds[JsNumber.ToJsString(stars)];

        /// <summary>The weekday star check of stars.md 4: one step up when everything is met, else alerts.</summary>
        public static void RunStarCheck(StepContext context)
        {
            var state = context.State;
            if (state.Stars == 5 || state.Stars == 6 || state.StarsPending == true) return;
            var population = Population.PopulationOf(state).Total;
            if (population < ThresholdOf(state.Stars)) return;
            var window = new CheckWindow(PreviousCheckStep(state.Step), state.Step);
            var missing = StatusOf(state, population, window).Where(status => !status.Met).Select(status => status.Requirement).ToList();
            if (missing.Count == 0)
            {
                Promote(context);
                return;
            }
            foreach (var requirement in missing)
            {
                if (BlockedNews.TryGetValue(requirement, out var key)) context.Events.AddRange(News.EmitNews(state, key));
            }
        }

        private static void Promote(StepContext context)
        {
            var state = context.State;
            state.Stars += 1;
            state.StarsPending = true;
            context.Events.Add(new StarsChangedEvent { Step = state.Step, Stars = state.Stars, Unlocked = UnitsUnlockedAt(state.Stars) });
            context.Events.AddRange(News.EmitNews(state, "news.starsUp", new NewsTarget { Params = new NoticeParams { N = state.Stars } }));
        }

        /// <summary>
        /// Every game minute: as soon as the population and every requirement are met, the rating goes up
        /// at once, without waiting for the weekday 17:00 check, and the clock holds until the player accepts.
        /// </summary>
        public static void StarPromotionSystem(StepContext context)
        {
            var state = context.State;
            if (state.Step % Calendar.StepsPerMinute != 0 || state.StarsPending == true) return;
            if (state.Stars == 5 || state.Stars == 6) return;
            var population = Population.PopulationOf(state).Total;
            if (population < ThresholdOf(state.Stars)) return;
            if (StatusOf(state, population, RunningWindow(state)).All(status => status.Met)) Promote(context);
        }

        public static readonly ScheduledHook StarCheckHook = new ScheduledHook(
            "star-check",
            HookSchedule.EveryWeekday(StarCheckHour, 0),
            (context, _) => RunStarCheck(context));
    }
}

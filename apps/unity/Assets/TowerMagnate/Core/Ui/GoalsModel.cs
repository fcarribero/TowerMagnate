using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>An open city contract as the Objetivos window shows it (goalsModel.ts ContractLine).</summary>
    public sealed class GoalsContractLine
    {
        public int Id;
        /// <summary>What the contract asks for, filled in.</summary>
        public string Goal = "";
        /// <summary>Where the tower stands now, capped at the target.</summary>
        public int Current;
        public int Target;
        /// <summary>Share of the bar to fill, 0 to 1.</summary>
        public double Progress;
        /// <summary>"$1.500.000".</summary>
        public string Reward = "";
        /// <summary>Whole game days left, at least 1 while the contract is open.</summary>
        public int DaysLeft;
        /// <summary>"2 de 7 · Paga $1.500.000 · Quedan 3 días".</summary>
        public string Meta = "";
    }

    /// <summary>A plain line of a list of the Objetivos window, keyed for in-place updates.</summary>
    public sealed class GoalsLine
    {
        public string Id = "";
        public string Text = "";
    }

    /// <summary>What the Objetivos window shows under its fixed headings and help texts.</summary>
    public sealed class GoalsView
    {
        public readonly List<GoalsContractLine> Contracts = new List<GoalsContractLine>();
        /// <summary>"Contratos cumplidos: 2".</summary>
        public string ContractsDone = "";
        /// <summary>One line per open request; empty when nobody asked for anything.</summary>
        public readonly List<GoalsLine> Requests = new List<GoalsLine>();
        public string RequestsDone = "";
        /// <summary>The visitor's line, or the no-visit text.</summary>
        public string Visit = "";
        public string VisitsDone = "";
        /// <summary>The month's awards in AwardIds order.</summary>
        public readonly List<GoalsLine> Awards = new List<GoalsLine>();
        /// <summary>The last ceremony's line, or null before the first one.</summary>
        public string? LastAwards;
        public string AwardsWon = "";
    }

    /// <summary>
    /// The Objetivos window (the web's goalsModel.ts and GoalsWindow.tsx): the city contracts with
    /// progress, reward and days left; the people's requests; the visit; the month's awards and the
    /// last ceremony. Days left count from the start of the game day, so they change once a day.
    /// </summary>
    public static class GoalsModel
    {
        public const double StepsPerDay = CalendarText.StepsPerDay;
        public const string VisitPrefix = "window.goals.visit.";
        public const string AwardPrefix = "window.goals.award.";
        public const string AwardShortPrefix = "window.goals.award.short.";

        /// <summary>The step the game day of <paramref name="step"/> starts at.</summary>
        public static double DayStart(double step) => Math.Floor(step / StepsPerDay) * StepsPerDay;

        /// <summary>Whole game days from <paramref name="dayStart"/> to the deadline, at least 1.</summary>
        public static int DaysLeft(double deadlineStep, double dayStart) => (int)Math.Max(1, Math.Ceiling((deadlineStep - dayStart) / StepsPerDay));

        /// <summary>"Queda 1 día" or "Quedan {n} días".</summary>
        public static string DaysLeftText(StringTable strings, int days) =>
            days == 1 ? strings.Get(StringKeys.GoalsDayLeft) : strings.Format(StringKeys.GoalsDaysLeft, ("n", Number(days)));

        /// <summary>goalsModel.ts goalText.</summary>
        public static string GoalText(StringTable strings, ContractEntry contract)
        {
            var target = ("target", Number(contract.Target));
            switch (contract.Kind)
            {
                case "units":
                    return strings.Format(StringKeys.GoalsContractUnits, ("name", strings.Get("unit." + (contract.UnitType ?? "office"))), target);
                case "goodGrades":
                    return strings.Format(StringKeys.GoalsContractGoodGrades, target);
                case "population":
                    return strings.Format(StringKeys.GoalsContractPopulation, target);
                case "guests":
                    return strings.Format(StringKeys.GoalsContractGuests, target);
                default:
                    throw new ArgumentException("Unknown contract kind " + contract.Kind, nameof(contract));
            }
        }

        /// <summary>goalsModel.ts contractLine, with the web window's meta line.</summary>
        public static GoalsContractLine ContractLine(StringTable strings, ContractEntry contract, double step)
        {
            var line = new GoalsContractLine
            {
                Id = contract.Id,
                Goal = GoalText(strings, contract),
                Current = Math.Min(contract.Current, contract.Target),
                Target = contract.Target,
                Reward = UiFormat.Money(contract.Reward),
                DaysLeft = DaysLeft(contract.DeadlineStep, step),
            };
            line.Progress = (double)line.Current / Math.Max(1, line.Target);
            line.Meta = strings.Format(StringKeys.GoalsProgress, ("current", Number(line.Current)), ("target", Number(line.Target)))
                + " · " + strings.Format(StringKeys.GoalsReward, ("amount", line.Reward))
                + " · " + DaysLeftText(strings, line.DaysLeft);
            return line;
        }

        /// <summary>The window for the goals block at <paramref name="step"/>.</summary>
        public static GoalsView Build(GoalsBlock goals, double step, StringTable strings)
        {
            if (goals == null) throw new ArgumentNullException(nameof(goals));
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var dayStart = DayStart(step);
            var view = new GoalsView();
            foreach (var contract in goals.Contracts) view.Contracts.Add(ContractLine(strings, contract, dayStart));
            view.ContractsDone = strings.Format(StringKeys.GoalsDone, ("n", Number(goals.ContractsDone)));

            foreach (var request in goals.Requests)
            {
                view.Requests.Add(new GoalsLine
                {
                    Id = request.Id.ToString(CultureInfo.InvariantCulture),
                    Text = strings.Format(StringKeys.GoalsRequest, ("name", strings.Get("unit." + request.Wants)))
                        + " · " + DaysLeftText(strings, DaysLeft(request.DeadlineStep, dayStart)),
                });
            }
            view.RequestsDone = strings.Format(StringKeys.GoalsRequestsDone, ("n", Number(goals.RequestsDone)));

            view.Visit = goals.HasStory
                ? strings.Get(VisitPrefix + goals.StoryKind)
                    + " " + strings.Get(goals.StoryPleased ? StringKeys.GoalsVisitPleased : StringKeys.GoalsVisitDispleased)
                    + " " + DaysLeftText(strings, DaysLeft(goals.StoryEndStep, dayStart))
                : strings.Get(StringKeys.GoalsNoVisit);
            view.VisitsDone = strings.Format(StringKeys.GoalsVisitsDone, ("n", Number(goals.StoriesDone)));

            foreach (var award in Progress.AwardIds) view.Awards.Add(new GoalsLine { Id = award, Text = strings.Get(AwardPrefix + award) });
            if (goals.HasLastAwards) view.LastAwards = LastAwardsText(strings, goals.LastAwardsMonth, goals.LastAwardsWon);
            view.AwardsWon = strings.Format(StringKeys.GoalsAwardsWon, ("n", Number(goals.AwardsWon)));
            return view;
        }

        /// <summary>GoalsWindow.tsx lastAwardsText: the month and the short names of the awards won, or none.</summary>
        public static string LastAwardsText(StringTable strings, int month, IReadOnlyList<string> won)
        {
            var monthName = CalendarText.MonthName(strings, month);
            if (won.Count == 0) return strings.Format(StringKeys.GoalsLastAwardsNone, ("month", monthName));
            var names = new string[won.Count];
            for (var index = 0; index < won.Count; index++) names[index] = strings.Get(AwardShortPrefix + won[index]);
            return strings.Format(StringKeys.GoalsLastAwards, ("month", monthName), ("list", string.Join(", ", names)));
        }

        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}

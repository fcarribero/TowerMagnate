using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// What happens to a visitor who reaches a show venue (TS `ShowEntry`, a union on `kind`): "wait"
    /// until a step of the day, "enter" until the show ends at a step of the day, or "turnAway".
    /// </summary>
    public sealed class ShowEntry : IEquatable<ShowEntry>
    {
        private ShowEntry(string kind, double until, double endsAt)
        {
            Kind = kind;
            Until = until;
            EndsAt = endsAt;
        }

        public string Kind { get; }
        /// <summary>"wait" only.</summary>
        public double Until { get; }
        /// <summary>"enter" only.</summary>
        public double EndsAt { get; }

        public static ShowEntry Wait(double until) => new ShowEntry("wait", until, 0);

        public static ShowEntry Enter(double endsAt) => new ShowEntry("enter", 0, endsAt);

        public static readonly ShowEntry TurnAway = new ShowEntry("turnAway", 0, 0);

        public bool Equals(ShowEntry? other) =>
            other != null && other.Kind == Kind && other.Until == Until && other.EndsAt == EndsAt;

        public override bool Equals(object? obj) => Equals(obj as ShowEntry);

        public override int GetHashCode() => (Kind, Until, EndsAt).GetHashCode();

        public override string ToString() =>
            Kind == "wait" ? "{ kind: wait, until: " + JsNumber.ToJsString(Until) + " }"
            : Kind == "enter" ? "{ kind: enter, endsAt: " + JsNumber.ToJsString(EndsAt) + " }"
            : "{ kind: turnAway }";
    }

    /// <summary>The factors of one show's visitor count (TS `ShowGuestFactors`).</summary>
    public sealed class ShowGuestFactors
    {
        /// <summary>Most people the show or party admits.</summary>
        public double Cap { get; set; }
        /// <summary>Average trip stress of yesterday's visits in steps, or null when nobody walked there.</summary>
        public double? AverageStress { get; set; }
        public bool Subway { get; set; }
    }

    /// <summary>Port of show-visitors.ts: the audience of cinemas and the guests of party halls.</summary>
    public static class ShowVisitors
    {
        public static bool IsShowVenue(Unit unit) => (unit.Type == "cinema" || unit.Type == "party-hall") && unit.Venue != null;

        public static string ShowVisitorKind(string type) => type == "cinema" ? "audience" : "partyGuest";

        /// <summary>One show or party of the day, as steps since midnight.</summary>
        private sealed class ShowWindow
        {
            public ShowWindow(IReadOnlyList<WindowPart> appearance, double starts, double entryCloses, double ends)
            {
                Appearance = appearance;
                Starts = starts;
                EntryCloses = entryCloses;
                Ends = ends;
            }

            /// <summary>Window the visitors appear in, as minutes of the day.</summary>
            public IReadOnlyList<WindowPart> Appearance { get; }
            public double Starts { get; }
            /// <summary>First step at which a visitor is turned away.</summary>
            public double EntryCloses { get; }
            public double Ends { get; }
        }

        private static ShowWindow CinemaWindow(double startHour)
        {
            var starts = startHour * Calendar.StepsPerHour;
            var startMinute = startHour * 60;
            return new ShowWindow(
                PeopleSchedules.CinemaAudienceArrival.Select(part => new WindowPart(startMinute + part.From, startMinute + part.To, part.Weight)).ToArray(),
                starts,
                starts + PeopleSchedules.CinemaLateEntryMinutes * Calendar.StepsPerMinute + 1,
                starts + Balance.CinemaShowLengthHours * Calendar.StepsPerHour);
        }

        private static readonly OpensPays PartyHallHours = Balance.VenuePayoutHours["party-hall"];

        private static readonly ShowWindow[] CinemaWindows = Balance.CinemaShowHours.Select(CinemaWindow).ToArray();

        private static readonly ShowWindow[] PartyHallWindows =
        {
            new ShowWindow(
                PeopleSchedules.PartyGuestArrival,
                PartyHallHours.Opens * Calendar.StepsPerHour,
                PeopleSchedules.PartyHallEntryCloses * Calendar.StepsPerMinute,
                PartyHallHours.Pays * Calendar.StepsPerHour),
        };

        private static ShowWindow[] ShowWindowsOf(string type) => type == "cinema" ? CinemaWindows : PartyHallWindows;

        private static double Percent(double factor) => JsMath.Round(factor * 100);

        /// <summary>
        /// Visitors of one show or party, min(cap, floor(cap x stress x subway)) (people spec 12 and 13).
        /// The factors are multiplied as whole percents so the floor never lands one short.
        /// </summary>
        public static double ShowGuestCount(ShowGuestFactors factors)
        {
            var stress = factors.AverageStress == null ? 1 : PersonStress.VenueStressFactor(factors.AverageStress.Value);
            var subway = factors.Subway ? PeopleSchedules.SubwayVisitorFactor : 1;
            var product = factors.Cap * Percent(stress) * Percent(subway);
            return JsMath.Min(factors.Cap, Math.Floor(product / 10_000));
        }

        /// <summary>The cap of the show or party today: the film's cap for a cinema, the hall's capacity otherwise.</summary>
        public static double ShowCapacity(TowerState state, Unit unit)
        {
            if (unit.Type == "party-hall") return Balance.UnitCatalog["party-hall"].Capacity?.People ?? 0;
            return Films.CinemaShowCap(Films.FilmAgeDays(state, unit) ?? 0);
        }

        /// <summary>Appearance steps of today's visitors of every show, earliest first.</summary>
        public static List<double> DrawShowArrivals(TowerState state, Unit unit, double guestsPerShow, double dayStart)
        {
            var minutes = new List<double>();
            foreach (var show in ShowWindowsOf(unit.Type))
            {
                for (var guest = 0; guest < guestsPerShow; guest++)
                {
                    minutes.Add(TimeWindows.DrawMinuteFromWindow(state.Rng, show.Appearance));
                }
            }
            JsArray.StableSort(minutes, (a, b) => a.CompareTo(b));
            return minutes.Select(minute => dayStart + minute * Calendar.StepsPerMinute).ToList();
        }

        private static double AppearsFrom(ShowWindow show) => show.Appearance.Min(part => part.From) * Calendar.StepsPerMinute;

        /// <summary>
        /// What happens to a visitor who reaches the venue at this step of the day: wait inside for the
        /// start, go in, or leave because the entry time is over. Steps are steps of the day.
        /// </summary>
        public static ShowEntry ShowEntryAt(string type, double stepOfDay)
        {
            var show = ShowWindowsOf(type).FirstOrDefault(window => stepOfDay < window.EntryCloses);
            if (show == null || stepOfDay < AppearsFrom(show)) return ShowEntry.TurnAway;
            if (stepOfDay < show.Starts) return ShowEntry.Wait(show.Starts);
            return ShowEntry.Enter(show.Ends);
        }
    }
}

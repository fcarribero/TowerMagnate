using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>Monday to Friday, or Saturday and Sunday.</summary>
    public enum DayType
    {
        Weekday,
        Weekend,
    }

    /// <summary>One band as typed in the window: the number fields stay text until they are valid.</summary>
    public struct BandDraft
    {
        /// <summary>"normal", "expressUp" or "expressDown".</summary>
        public string Mode;
        public string Dwell;
        public string Response;

        public BandDraft(string mode, string dwell, string response)
        {
            Mode = mode;
            Dwell = dwell;
            Response = response;
        }

        public bool SameAs(in BandDraft other) =>
            string.Equals(Mode, other.Mode, StringComparison.Ordinal) &&
            string.Equals(Dwell, other.Dwell, StringComparison.Ordinal) &&
            string.Equals(Response, other.Response, StringComparison.Ordinal);
    }

    /// <summary>The band whose hours hold the game clock now.</summary>
    public readonly struct BandInForce : IEquatable<BandInForce>
    {
        public readonly DayType DayType;
        public readonly int Index;

        public BandInForce(DayType dayType, int index)
        {
            DayType = dayType;
            Index = index;
        }

        public bool Equals(BandInForce other) => DayType == other.DayType && Index == other.Index;

        public override bool Equals(object? obj) => obj is BandInForce other && Equals(other);

        public override int GetHashCode() => (int)DayType * 31 + Index;

        public override string ToString() => DayType + " " + Index;
    }

    /// <summary>
    /// Port of the web's scheduleDraft.ts: the Horarios tab's six bands for weekdays and six for the
    /// weekend, as the player types them. The draft keeps the saved bands it was reset from, so Dirty
    /// and Discard need no other copy. Parse gives the engine's schedule, or null while a field is out
    /// of range.
    /// </summary>
    public sealed class ScheduleDraft
    {
        /// <summary>ELEVATOR_MODES of the shared package, in the dropdown's order.</summary>
        public static readonly string[] Modes = { "normal", "expressUp", "expressDown" };

        const int HoursPerDay = 24;
        static readonly double StepsPerHour = CalendarText.StepsPerMinute * 60;

        readonly List<BandDraft> weekday = new List<BandDraft>();
        readonly List<BandDraft> weekend = new List<BandDraft>();
        readonly List<BandDraft> savedWeekday = new List<BandDraft>();
        readonly List<BandDraft> savedWeekend = new List<BandDraft>();

        public IReadOnlyList<BandDraft> Weekday => weekday;

        public IReadOnlyList<BandDraft> Weekend => weekend;

        public IReadOnlyList<BandDraft> Bands(DayType dayType) => dayType == DayType.Weekday ? weekday : weekend;

        /// <summary>True when a band differs from the saved schedule (scheduleChanged).</summary>
        public bool Dirty => !Same(weekday, savedWeekday) || !Same(weekend, savedWeekend);

        /// <summary>draftOf: the saved schedule becomes the draft and the saved copy.</summary>
        public void Reset(IReadOnlyList<ScheduleBand> savedWeekdays, IReadOnlyList<ScheduleBand> savedWeekends)
        {
            Fill(savedWeekday, savedWeekdays);
            Fill(savedWeekend, savedWeekends);
            Discard();
        }

        /// <summary>The draft goes back to the saved schedule.</summary>
        public void Discard()
        {
            Copy(savedWeekday, weekday);
            Copy(savedWeekend, weekend);
        }

        /// <summary>True when the saved schedule is the one given (the window's resync check).</summary>
        public bool SavedIs(IReadOnlyList<ScheduleBand> savedWeekdays, IReadOnlyList<ScheduleBand> savedWeekends) =>
            SavedIs(savedWeekday, savedWeekdays) && SavedIs(savedWeekend, savedWeekends);

        public void SetMode(DayType dayType, int index, string mode) => Update(dayType, index, mode, null, null);

        public void SetDwell(DayType dayType, int index, string dwell) => Update(dayType, index, null, dwell, null);

        public void SetResponse(DayType dayType, int index, string response) => Update(dayType, index, null, null, response);

        /// <summary>copyDay: the bands of one day type go over the other's.</summary>
        public void CopyDay(DayType from)
        {
            if (from == DayType.Weekday) Copy(weekday, weekend);
            else Copy(weekend, weekday);
        }

        /// <summary>The schedule to send, or null while any field is out of range (parseSchedule).</summary>
        public ShaftSchedule? Parse()
        {
            var result = new ShaftSchedule();
            return ParseDay(weekday, result.Weekday) && ParseDay(weekend, result.Weekend) ? result : null;
        }

        /// <summary>True when some band of either day type has a dwell out of range.</summary>
        public bool HasBadDwell() => HasBad(weekday, true) || HasBad(weekend, true);

        /// <summary>True when some band of either day type has a response distance out of range.</summary>
        public bool HasBadResponse() => HasBad(weekday, false) || HasBad(weekend, false);

        public static DayType OtherDayType(DayType dayType) => dayType == DayType.Weekday ? DayType.Weekend : DayType.Weekday;

        /// <summary>Start and end of each band as HH:MM, the last one ending at 24:00 (bandRanges).</summary>
        public static (string From, string To)[] BandRanges()
        {
            var starts = Balance.ElevatorBandStarts;
            var ranges = new (string From, string To)[starts.Length];
            for (var index = 0; index < starts.Length; index++)
            {
                var hour = (int)(starts[index] / StepsPerHour);
                var next = index + 1 < starts.Length ? (int)(starts[index + 1] / StepsPerHour) : HoursPerDay;
                ranges[index] = (HourLabel(hour), HourLabel(next));
            }
            return ranges;
        }

        /// <summary>The band in force at a step: the day type of its day and the last band started by its minute.</summary>
        public static BandInForce InForce(double step)
        {
            var dayIndex = (int)Math.Floor(step / CalendarText.StepsPerDay);
            var stepOfDay = step - dayIndex * CalendarText.StepsPerDay;
            // dateOfStep keeps whole minutes only.
            stepOfDay = Math.Floor(stepOfDay / CalendarText.StepsPerMinute) * CalendarText.StepsPerMinute;
            var index = -1;
            foreach (var start in Balance.ElevatorBandStarts)
            {
                if (start <= stepOfDay) index++;
            }
            return new BandInForce(CalendarText.IsWeekend(dayIndex) ? DayType.Weekend : DayType.Weekday, index);
        }

        /// <summary>A dwell of 0 to 60 seconds in steps of 10, or null.</summary>
        public static double? ParseDwell(string? text)
        {
            var value = WholeNumber(text);
            return value.HasValue && Array.IndexOf(Balance.DwellSecondsOptions, value.Value) >= 0 ? value : null;
        }

        /// <summary>A response distance of 1 to 99 floors, or null.</summary>
        public static double? ParseResponse(string? text)
        {
            var value = WholeNumber(text);
            return value.HasValue && value.Value >= Balance.ResponseDistanceMin && value.Value <= Balance.ResponseDistanceMax ? value : null;
        }

        public static BandDraft DraftBand(in ScheduleBand band) =>
            new BandDraft(band.Mode, Number(band.DwellSeconds), Number(band.ResponseDistance));

        void Update(DayType dayType, int index, string? mode, string? dwell, string? response)
        {
            var bands = dayType == DayType.Weekday ? weekday : weekend;
            if (index < 0 || index >= bands.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var band = bands[index];
            if (mode != null) band.Mode = mode;
            if (dwell != null) band.Dwell = dwell;
            if (response != null) band.Response = response;
            bands[index] = band;
        }

        static bool ParseDay(List<BandDraft> bands, List<ShaftBand> into)
        {
            foreach (var band in bands)
            {
                var dwell = ParseDwell(band.Dwell);
                var response = ParseResponse(band.Response);
                if (!dwell.HasValue || !response.HasValue) return false;
                into.Add(new ShaftBand { Mode = band.Mode, DwellSeconds = dwell.Value, ResponseDistance = response.Value });
            }
            return true;
        }

        static bool HasBad(List<BandDraft> bands, bool dwell)
        {
            foreach (var band in bands)
            {
                if (dwell ? !ParseDwell(band.Dwell).HasValue : !ParseResponse(band.Response).HasValue) return true;
            }
            return false;
        }

        static double? WholeNumber(string? text)
        {
            if (text == null) return null;
            var trimmed = text.Trim();
            if (trimmed.Length == 0) return null;
            foreach (var c in trimmed)
            {
                if (c < '0' || c > '9') return null;
            }
            return double.Parse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        static string HourLabel(int hour) => hour.ToString("00", CultureInfo.InvariantCulture) + ":00";

        static void Fill(List<BandDraft> into, IReadOnlyList<ScheduleBand> bands)
        {
            into.Clear();
            for (var index = 0; index < bands.Count; index++) into.Add(DraftBand(bands[index]));
        }

        static void Copy(List<BandDraft> from, List<BandDraft> to)
        {
            to.Clear();
            to.AddRange(from);
        }

        static bool Same(List<BandDraft> a, List<BandDraft> b)
        {
            if (a.Count != b.Count) return false;
            for (var index = 0; index < a.Count; index++)
            {
                if (!a[index].SameAs(b[index])) return false;
            }
            return true;
        }

        static bool SavedIs(List<BandDraft> saved, IReadOnlyList<ScheduleBand> bands)
        {
            if (saved.Count != bands.Count) return false;
            for (var index = 0; index < saved.Count; index++)
            {
                if (!saved[index].SameAs(DraftBand(bands[index]))) return false;
            }
            return true;
        }
    }
}

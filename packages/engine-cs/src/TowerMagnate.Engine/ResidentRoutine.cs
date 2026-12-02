using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What one resident is doing today, kept in the person's `trip` number (TS `ResidentRoutine`, people spec 7).</summary>
    public sealed class ResidentRoutineData
    {
        /// <summary>"works", "staysHome" or "weekend".</summary>
        public string Plan { get; set; } = "";
        /// <summary>One of `ResidentRoutine.ResidentPhases`, or "sleeping".</summary>
        public string Phase { get; set; } = "";
        /// <summary>Unit number of the venue being visited, or 0.</summary>
        public double Venue { get; set; }
        /// <summary>
        /// Weekdays out: leave, return, dinner. Weekdays at home: shopping, unused, dinner.
        /// Weekends: morning trip, afternoon trip, dinner. A value is a minute of the day plus one; 0 means none left.
        /// </summary>
        public double[] Slots { get; set; } = new double[3];
    }

    /// <summary>
    /// Port of resident-routine.ts. So far only the routine encoding, which outside-tower needs
    /// (Task 10); the routine itself comes with Task 12.
    /// </summary>
    public static class ResidentRoutine
    {
        private static readonly string[] PlanKinds = { "works", "staysHome", "weekend" };

        /// <summary>
        /// Phases stored as their index plus one. `sleeping` is stored as 0, the one code the packing
        /// leaves free, so saves made before sleep existed still read the same.
        /// </summary>
        public static readonly string[] ResidentPhases =
        {
            "home",
            "toExit",
            "outside",
            "toHome",
            "toVenue",
            "atVenue",
            "fromVenue",
        };

        private const double SlotRange = 1441;
        private const double VenueRange = 100_000;
        private const double PhaseRange = 8;
        private const double SleepingCode = 0;
        /// <summary>A sleeping routine keeps this venue so that its packed number is never 0, which means no trip.</summary>
        private const double SleepingMark = 1;

        /// <summary>Packs the routine into a positive integer; a routine always has a phase, so it is never 0.</summary>
        public static double EncodeResidentRoutine(ResidentRoutineData routine)
        {
            double packed = Array.IndexOf(PlanKinds, routine.Plan);
            packed = ((packed * SlotRange + routine.Slots[0]) * SlotRange + routine.Slots[1]) * SlotRange + routine.Slots[2];
            var sleeping = routine.Phase == "sleeping";
            packed = packed * VenueRange + (sleeping ? SleepingMark : routine.Venue);
            return packed * PhaseRange + (sleeping ? SleepingCode : Array.IndexOf(ResidentPhases, routine.Phase) + 1);
        }

        /// <summary>The phase of a packed routine, or null (the `phase` of `DecodeResidentRoutine`, without the object).</summary>
        public static string? ResidentPhaseOf(double trip)
        {
            if (trip == People.NoTrip) return null;
            var code = trip % PhaseRange;
            string? phase;
            if (code == SleepingCode)
            {
                phase = "sleeping";
            }
            else
            {
                var index = code - 1;
                phase = index >= 0 && index < ResidentPhases.Length && JsMath.IsInteger(index) ? ResidentPhases[(int)index] : null;
            }
            if (phase == null) return null;
            // The plan sits on top of the slots; a number past the plan kinds decodes to nothing.
            var rest = Math.Floor(trip / PhaseRange);
            rest = Math.Floor(rest / VenueRange);
            rest = Math.Floor(rest / SlotRange);
            rest = Math.Floor(rest / SlotRange);
            var plan = Math.Floor(rest / SlotRange);
            if (plan < 0 || plan >= PlanKinds.Length) return null;
            return phase;
        }

        public static ResidentRoutineData? DecodeResidentRoutine(double trip)
        {
            var phase = ResidentPhaseOf(trip);
            if (phase == null) return null;
            var rest = Math.Floor(trip / PhaseRange);
            var venue = phase == "sleeping" ? 0 : rest % VenueRange;
            rest = Math.Floor(rest / VenueRange);
            var third = rest % SlotRange;
            rest = Math.Floor(rest / SlotRange);
            var second = rest % SlotRange;
            rest = Math.Floor(rest / SlotRange);
            var first = rest % SlotRange;
            var plan = PlanKinds[(int)Math.Floor(rest / SlotRange)];
            return new ResidentRoutineData { Plan = plan, Phase = phase, Venue = venue, Slots = new[] { first, second, third } };
        }
    }
}

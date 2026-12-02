using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>A doctor's task: phase, shift (0 day, 1 night) and spot (0 to 3).</summary>
    public sealed class DoctorTask
    {
        public DoctorTask(string phase, double shift, double spot)
        {
            Phase = phase;
            Shift = shift;
            Spot = spot;
        }

        /// <summary>"arriving", "changingIn", "working", "changingOut" or "leaving".</summary>
        public string Phase { get; }
        /// <summary>0 for the day shift, 1 for the night shift.</summary>
        public double Shift { get; }
        /// <summary>Position within the shift, 0 to 3: where the doctor stands and whose relief they are.</summary>
        public double Spot { get; }

        public DoctorTask WithPhase(string phase) => new DoctorTask(phase, Shift, Spot);
    }

    /// <summary>
    /// Port of doctors.ts. A doctor walks in from the street in everyday clothes (`arriving`), changes
    /// in the medical center (`changingIn`), works at a spot inside it (`working`), and once the shift
    /// is over and the doctor of the same spot on the next shift is at work, changes again
    /// (`changingOut`) and walks out (`leaving`). Doctors exist only while in the tower: each shift
    /// brings new ones and the ones who leave are removed at the street.
    /// </summary>
    public static class Doctors
    {
        private static readonly double DoctorKind = Array.IndexOf(Shared.People.PersonKinds, "doctor");
        private const double ShiftSteps = PeopleSchedules.DoctorShiftHours * Calendar.StepsPerHour;
        private const double DayShiftStartStep = PeopleSchedules.DoctorDayShiftHour * Calendar.StepsPerHour;
        private const double LeadSteps = PeopleSchedules.DoctorArrivalLeadMinutes * Calendar.StepsPerMinute;
        private const double GraceSteps = PeopleSchedules.DoctorReliefGraceMinutes * Calendar.StepsPerMinute;
        private const double ChangeSteps = PeopleSchedules.DoctorChangeMinutes * Calendar.StepsPerMinute;
        /// <summary>Columns between the spots of the four doctors on duty, so they do not stand on one cell.</summary>
        private const double SpotGap = 6;

        private static readonly string[] Phases = { "arriving", "changingIn", "working", "changingOut", "leaving" };

        /// <summary>Packs the task into the person's `trip` number; never 0, which means no task.</summary>
        public static double EncodeDoctorTask(DoctorTask task) =>
            1 + Array.IndexOf(Phases, task.Phase) + Phases.Length * (task.Spot + PeopleSchedules.DoctorsPerShift * task.Shift);

        public static DoctorTask? DecodeDoctorTask(double trip)
        {
            if (trip <= 0) return null;
            var code = trip - 1;
            var index = code % Phases.Length;
            var rest = Math.Floor(code / Phases.Length);
            var shift = Math.Floor(rest / PeopleSchedules.DoctorsPerShift);
            if (!JsMath.IsInteger(index) || shift >= PeopleSchedules.DoctorShifts) return null;
            return new DoctorTask(Phases[(int)index], shift, rest % PeopleSchedules.DoctorsPerShift);
        }

        public static bool IsDoctor(PersonPool pool, int slot) => pool.Kind[slot] == DoctorKind;

        /// <summary>Doctors wear the white coat while at work and while changing out of it.</summary>
        public static bool DoctorWearsUniform(PersonPool pool, int slot)
        {
            var phase = DecodeDoctorTask(pool.Trip[slot])?.Phase;
            return phase == "working" || phase == "changingOut";
        }

        /// <summary>The shift on at `step`: 0 from 08:00 to 20:00, 1 from 20:00 to 08:00.</summary>
        public static double DoctorShiftAt(double step)
        {
            var sinceDayShift = ((step - DayShiftStartStep) % Clock.StepsPerDay + Clock.StepsPerDay) % Clock.StepsPerDay;
            return Math.Floor(sinceDayShift / ShiftSteps) % PeopleSchedules.DoctorShifts;
        }

        /// <summary>Steps since the shift ended, counted around the clock.</summary>
        private static double StepsSinceShiftEnd(double step, double shift)
        {
            var end = DayShiftStartStep + (shift + 1) * ShiftSteps;
            return ((step - end) % Clock.StepsPerDay + Clock.StepsPerDay) % Clock.StepsPerDay;
        }

        /// <summary>
        /// True once the doctor's shift is over. A doctor who came in early, before the shift starts, is
        /// not off shift: the hour before the start is excluded.
        /// </summary>
        private static bool IsShiftOver(double step, double shift)
        {
            if (DoctorShiftAt(step) == shift) return false;
            return StepsSinceShiftEnd(step, shift) < ShiftSteps * (PeopleSchedules.DoctorShifts - 1) - LeadSteps;
        }

        /// <summary>Where a doctor's spot is inside the medical center.</summary>
        public static TrekPlace DoctorSpotPlace(Unit center, double spot) => new TrekPlace(center.Level, center.X + 2 + spot * SpotGap);

        private static void Save(PersonPool pool, int slot, DoctorTask task, double dueStep = People.NothingDue)
        {
            pool.Trip[slot] = EncodeDoctorTask(task);
            pool.DueStep[slot] = dueStep;
        }

        private static bool IsAt(PersonPool pool, int slot, TrekPlace place) =>
            pool.Level[slot] == place.Level && pool.Column[slot] == place.Column;

        private static List<Unit> MedicalCenters(TowerState state) =>
            state.Units.Values.Where(unit => unit.Type == "medical-center").ToList();

        /// <summary>The doctors in the tower for a medical center, by slot.</summary>
        public static List<int> DoctorSlotsOf(PersonPool pool, double centerNumber)
        {
            var slots = new List<int>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (IsDoctor(pool, slot) && pool.HomeUnit[slot] == centerNumber) slots.Add(slot);
            }
            return slots;
        }

        /// <summary>The person ids of the doctors at work in a medical center right now, for its window.</summary>
        public static List<string> DoctorsAtWork(TowerState state, Unit center)
        {
            var pool = state.People;
            return DoctorSlotsOf(pool, Units.UnitNumber(center.Id))
                .Where(slot => DecodeDoctorTask(pool.Trip[slot])?.Phase == "working")
                .Select(slot => People.PersonEntityId(pool.Id[slot]))
                .ToList();
        }

        /// <summary>True when the doctor of this spot on the other shift is at work in the same center.</summary>
        private static bool IsRelieved(PersonPool pool, double centerNumber, DoctorTask task)
        {
            foreach (var slot in DoctorSlotsOf(pool, centerNumber))
            {
                var other = DecodeDoctorTask(pool.Trip[slot]);
                if (other != null && other.Shift != task.Shift && other.Spot == task.Spot && other.Phase == "working") return true;
            }
            return false;
        }

        private static void WalkIn(StepContext context, int slot, Unit center, DoctorTask task)
        {
            var pool = context.State.People;
            Save(pool, slot, task.WithPhase("arriving"));
            if (!Trek.StartTrek(context, slot, DoctorSpotPlace(center, task.Spot)))
            {
                // No way in yet: try again later from where the doctor stands.
                pool.DueStep[slot] = context.State.Step + PeopleSchedules.RouteRetrySteps;
            }
        }

        /// <summary>Walks out through the nearer lobby end to the map edge; true when a route was found.</summary>
        private static bool WalkOut(StepContext context, int slot)
        {
            var state = context.State;
            var near = Street.NearestStreetColumn(state.People.Column[slot]) != 0;
            foreach (var onRight in new[] { near, !near })
            {
                var exit = OfficeRoutine.EntrancePlace(state, onRight);
                if (exit != null && Trek.StartTrek(context, slot, new TrekPlace(exit.Value.Level, exit.Value.Column), Street.StreetColumn(onRight))) return true;
            }
            return false;
        }

        /// <summary>Moves one doctor on; returns true when the doctor has left the tower and should be removed.</summary>
        private static bool Advance(StepContext context, int slot, Unit center, DoctorTask task)
        {
            var state = context.State;
            var pool = state.People;
            var due = pool.DueStep[slot];
            switch (task.Phase)
            {
                case "arriving":
                    if (Trek.IsOnTrek(pool, slot)) return false;
                    if (IsAt(pool, slot, DoctorSpotPlace(center, task.Spot)))
                    {
                        Save(pool, slot, task.WithPhase("changingIn"), state.Step + ChangeSteps);
                    }
                    else if (due == People.NothingDue || due <= state.Step)
                    {
                        WalkIn(context, slot, center, task);
                    }
                    return false;
                case "changingIn":
                    if (state.Step >= due) Save(pool, slot, task.WithPhase("working"));
                    return false;
                case "working":
                {
                    if (!IsShiftOver(state.Step, task.Shift)) return false;
                    var late = StepsSinceShiftEnd(state.Step, task.Shift) >= GraceSteps;
                    if (late || IsRelieved(pool, Units.UnitNumber(center.Id), task))
                    {
                        Save(pool, slot, task.WithPhase("changingOut"), state.Step + ChangeSteps);
                    }
                    return false;
                }
                case "changingOut":
                    if (state.Step < due) return false;
                    Save(pool, slot, task.WithPhase("leaving"));
                    // With no way out the doctor goes off where they stand.
                    return !WalkOut(context, slot);
                case "leaving":
                    return !Trek.IsOnTrek(pool, slot);
                default:
                    throw new InvalidOperationException("Unknown doctor phase " + task.Phase);
            }
        }

        /// <summary>
        /// Brings in the doctors a center lacks for the shift that is on or about to start: one per spot
        /// that has no doctor of that shift on the way in or at work. This also staffs a center built in
        /// the middle of a shift, and the centers of saves made before doctors existed.
        /// </summary>
        private static void StaffCenters(StepContext context)
        {
            var state = context.State;
            var shift = DoctorShiftAt(state.Step + LeadSteps);
            foreach (var center in MedicalCenters(state))
            {
                var centerNumber = Units.UnitNumber(center.Id);
                var covered = new HashSet<double>();
                foreach (var slot in DoctorSlotsOf(state.People, centerNumber))
                {
                    var task = DecodeDoctorTask(state.People.Trip[slot]);
                    if (task != null && task.Shift == shift && task.Phase != "changingOut" && task.Phase != "leaving") covered.Add(task.Spot);
                }
                for (double spot = 0; spot < PeopleSchedules.DoctorsPerShift; spot++)
                {
                    if (covered.Contains(spot)) continue;
                    var onRight = (state.Step + centerNumber + spot) % 2 == 1;
                    var street = Street.StreetPlace(onRight);
                    var slot = state.People.Id.Count;
                    People.AddPerson(state, new NewPerson { Kind = "doctor", HomeUnit = centerNumber, Level = street.Level, Column = street.Column });
                    WalkIn(context, slot, center, new DoctorTask("arriving", shift, spot));
                }
            }
        }

        /// <summary>Runs the doctors of every medical center; new ones are brought in once a minute.</summary>
        public static SimulationSystem CreateDoctorSystem()
        {
            return context =>
            {
                var state = context.State;
                var pool = state.People;
                var gone = new List<double>();
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    if (!IsDoctor(pool, slot)) continue;
                    state.Units.TryGetValue("u" + JsNumber.ToJsString(pool.HomeUnit[slot]), out var center);
                    var task = DecodeDoctorTask(pool.Trip[slot]);
                    if (center == null || center.Type != "medical-center" || task == null)
                    {
                        gone.Add(pool.Id[slot]);
                        continue;
                    }
                    if (Advance(context, slot, center, task)) gone.Add(pool.Id[slot]);
                }
                foreach (var id in gone) People.RemovePerson(state, id);
                if (state.Step % Calendar.StepsPerMinute == 0) StaffCenters(context);
            };
        }
    }
}

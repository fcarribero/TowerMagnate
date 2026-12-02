using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of doctors.ts. PARTIAL: only the task decoding and the uniform check that `Outfit` calls
    /// (Task 11); the doctor system comes with Task 14.
    /// </summary>
    public static class Doctors
    {
        private static readonly double DoctorKind = Array.IndexOf(Shared.People.PersonKinds, "doctor");

        private static readonly string[] Phases = { "arriving", "changingIn", "working", "changingOut", "leaving" };

        public static bool IsDoctor(PersonPool pool, int slot) => pool.Kind[slot] == DoctorKind;

        private static string? PhaseAt(double trip)
        {
            if (trip <= 0) return null;
            var code = trip - 1;
            var index = code % Phases.Length;
            var rest = Math.Floor(code / Phases.Length);
            var shift = Math.Floor(rest / PeopleSchedules.DoctorsPerShift);
            if (double.IsNaN(index) || index != Math.Floor(index) || shift >= PeopleSchedules.DoctorShifts) return null;
            return Phases[(int)index];
        }

        /// <summary>Doctors wear the white coat while at work and while changing out of it.</summary>
        public static bool DoctorWearsUniform(PersonPool pool, int slot)
        {
            var phase = PhaseAt(pool.Trip[slot]);
            return phase == "working" || phase == "changingOut";
        }
    }
}

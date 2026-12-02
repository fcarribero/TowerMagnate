using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of cleaning.ts. PARTIAL: only the task decoding, the uniform check that `Outfit` calls
    /// (Task 11) and `IsCleanerCarrying`, which venue-staff calls (Task 12); the cleaner system comes
    /// with Task 13.
    /// </summary>
    public static class Cleaning
    {
        private static readonly double CleanerKind = Array.IndexOf(Shared.People.PersonKinds, "cleaner");

        private static readonly string[] Phases =
        {
            "arriving", "changingIn", "choosing", "toPile", "carrying", "toSpot", "cleaning", "idle",
            "returning", "changingOut", "leaving",
        };

        private const double TargetRange = 4194304; // 2 ** 22
        private static readonly double ShiftUnit = TargetRange * Phases.Length;

        public static bool IsCleaner(PersonPool pool, int slot) => pool.Kind[slot] == CleanerKind;

        /// <summary>The phase of the stored task, or null with none.</summary>
        private static string? PhaseAt(PersonPool pool, int slot)
        {
            var trip = pool.Trip[slot];
            if (trip <= People.NoTrip) return null;
            var code = (trip - 1) % ShiftUnit;
            var index = code % Phases.Length;
            if (double.IsNaN(index) || index < 0 || index != Math.Floor(index)) return null;
            return Phases[(int)index];
        }

        /// <summary>True for a cleaner carrying a black garbage bag out of the tower.</summary>
        public static bool IsCleanerCarrying(PersonPool pool, int slot) => IsCleaner(pool, slot) && PhaseAt(pool, slot) == "carrying";

        /// <summary>True while the cleaner wears work clothes: from changing in to the end of changing out.</summary>
        public static bool CleanerWearsUniform(PersonPool pool, int slot)
        {
            var phase = PhaseAt(pool, slot);
            return phase != null && phase != "arriving" && phase != "changingIn" && phase != "leaving";
        }
    }
}

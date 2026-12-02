using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>A police officer's routine: the phase and the lobby end they came in by.</summary>
    public sealed class PoliceRoutine
    {
        public PoliceRoutine(string phase, bool entranceOnRight)
        {
            Phase = phase;
            EntranceOnRight = entranceOnRight;
        }

        public string Phase { get; set; }

        /// <summary>The lobby end the officer came in by, tried first on the way out.</summary>
        public bool EntranceOnRight { get; set; }
    }

    /// <summary>Port of police-phase.ts.</summary>
    public static class PolicePhase
    {
        /// <summary>
        /// What a police officer is doing. `off` is outside the tower between shifts; the officer stays in
        /// the pool so the id is stable. Civilian clothes are worn in `arriving`, `changingIn` and
        /// `leaving`; every other phase is in uniform.
        /// </summary>
        public static readonly string[] PolicePhases =
        {
            "off",
            "arriving",
            "changingIn",
            "working",
            "patrolling",
            "lingering",
            "returning",
            "changingOut",
            "leaving",
            "summoned",
        };

        public static readonly double PoliceKind = Array.IndexOf(Shared.People.PersonKinds, "police");

        private const double PhaseRange = 16;

        /// <summary>Packs the routine into a positive integer; a routine always has a phase, so it is never 0.</summary>
        public static double EncodePoliceRoutine(PoliceRoutine routine) =>
            (routine.EntranceOnRight ? PhaseRange : 0) + Array.IndexOf(PolicePhases, routine.Phase) + 1;

        public static PoliceRoutine? DecodePoliceRoutine(double trip)
        {
            if (trip <= 0) return null;
            var index = (trip - 1) % PhaseRange;
            // POLICE_PHASES[index] is undefined past the last phase, or for a fractional index.
            if (!JsMath.IsInteger(index) || index >= PolicePhases.Length) return null;
            return new PoliceRoutine(PolicePhases[(int)index], trip > PhaseRange);
        }

        public static bool IsPolice(PersonPool pool, int slot) => pool.Kind[slot] == PoliceKind;

        /// <summary>The phase of the officer in this slot; an officer with no routine (old saves) is `off`.</summary>
        public static string PolicePhaseAt(PersonPool pool, int slot) =>
            DecodePoliceRoutine(slot < pool.Trip.Count ? pool.Trip[slot] : 0)?.Phase ?? "off";

        /// <summary>In the tower, in uniform and ready: the officers events may send and a relief waits for.</summary>
        public static bool IsPhaseOnDuty(string phase) =>
            phase == "working" ||
            phase == "patrolling" ||
            phase == "lingering" ||
            phase == "returning" ||
            phase == "summoned";

        public static bool IsPoliceOnDuty(PersonPool pool, int slot) =>
            IsPolice(pool, slot) && IsPhaseOnDuty(PolicePhaseAt(pool, slot));

        public static bool IsPhaseUniform(string phase) => IsPhaseOnDuty(phase) || phase == "changingOut";
    }
}

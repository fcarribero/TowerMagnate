using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// What a builder is doing; kept in the person's `trip` number. A builder of an obrador walks in
    /// from the street in everyday clothes (`arriving`), changes in the obrador (`changingIn`), works,
    /// walks back to it at the end of the day (`returning`), changes again (`changingOut`) and leaves.
    /// </summary>
    public sealed class BuilderTask
    {
        public BuilderTask(string phase, double site)
        {
            Phase = phase;
            Site = site;
        }

        /// <summary>choosing, toSite, working, leaving, arriving, changingIn, returning or changingOut.</summary>
        public string Phase { get; }
        /// <summary>Unit number of the site the builder is heading to or working on, or 0.</summary>
        public double Site { get; }
    }

    /// <summary>
    /// Port of construction.ts. Only the builder task code and the crew noise share so far, which heat
    /// needs; the rest of the module comes with Task 11.
    /// </summary>
    public static class Construction
    {
        private static readonly double BuilderKind = Array.IndexOf(Shared.People.PersonKinds, "builder");

        /// <summary>The crew that comes in from outside has no obrador; its builders keep 0 as their home unit.</summary>
        private const double OutsideCrew = 0;

        /// <summary>The first four phases are stored as positive numbers, as they always were; the obrador ones as negative.</summary>
        private static readonly string[] Phases = { "choosing", "toSite", "working", "leaving" };
        private static readonly string[] ObradorPhases = { "arriving", "changingIn", "returning", "changingOut" };

        public static double EncodeBuilderTask(BuilderTask task)
        {
            var old = Array.IndexOf(Phases, task.Phase);
            if (old >= 0) return task.Site * Phases.Length + old + 1;
            return -(task.Site * ObradorPhases.Length + Array.IndexOf(ObradorPhases, task.Phase) + 1);
        }

        public static BuilderTask? DecodeBuilderTask(double trip)
        {
            if (trip == People.NoTrip) return null;
            var list = trip > 0 ? Phases : ObradorPhases;
            var code = Math.Abs(trip) - 1;
            var index = code % list.Length;
            if (index < 0 || index != Math.Floor(index)) return null;
            return new BuilderTask(list[(int)index], Math.Floor(code / list.Length));
        }

        public static bool IsBuilder(PersonPool pool, int slot) => pool.Kind[slot] == BuilderKind;

        /// <summary>The obrador number of the builder's crew, or 0 for the crew from outside.</summary>
        public static double CrewOf(PersonPool pool, int slot) => pool.HomeUnit[slot];

        private static Unit? ObradorOf(TowerState state, double crew)
        {
            if (crew == OutsideCrew) return null;
            return state.Units.TryGetValue("u" + JsNumber.ToJsString(crew), out var unit) && unit.Type == "obrador" ? unit : null;
        }

        private static double UpgradeLevel(Unit? unit, string id)
        {
            if (unit?.Upgrades == null) return 0;
            return unit.Upgrades.TryGetValue(id, out var level) ? level : 0;
        }

        /// <summary>The share of construction noise left for a site this crew works on, from 1 down.</summary>
        public static double CrewNoiseFactor(TowerState state, double crew)
        {
            var level = UpgradeLevel(ObradorOf(state, crew), "quietEquipment");
            return JsMath.Max(0, 1 - level * PeopleSchedules.BuilderQuietShare);
        }
    }
}

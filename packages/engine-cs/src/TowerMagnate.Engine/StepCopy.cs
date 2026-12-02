using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// The part of step-copy.ts that changes what the engine does. The TS step works on a copy whose
    /// units stay shared with the input state until `writableUnit` copies one, and one module (venue
    /// staff) branches on whether that call copied the unit. The C# step changes the state in place,
    /// so this class only keeps the bookkeeping that answers the same question: would TS copy this
    /// unit now?
    /// </summary>
    /// <remarks>
    /// TS shares units only when the input state was returned by an earlier step call; any other
    /// state has all its units copied when the call starts. A unit is copied the first time it is
    /// written in a call, and only while it is still the object the call started with. A successful
    /// command replaces the working state with a full copy, which shares nothing for the rest of the
    /// call. Outside a step call nothing is shared.
    /// </remarks>
    public static class StepCopy
    {
        private sealed class SharedUnits
        {
            public SharedUnits(Dictionary<string, Unit> units) => Units = units;

            /// <summary>The unit objects the call started with, by id; an entry leaves once its unit is copied.</summary>
            public Dictionary<string, Unit> Units { get; }
        }

        private static readonly ConditionalWeakTable<TowerState, SharedUnits> SharedOf = new ConditionalWeakTable<TowerState, SharedUnits>();

        /// <summary>States a step call returned (TS `steppedStates`).</summary>
        private static readonly ConditionalWeakTable<TowerState, object> Stepped = new ConditionalWeakTable<TowerState, object>();

        private static readonly object Marker = new object();

        /// <summary>TS `stepCopy`: starts a step call on `state`.</summary>
        public static void Begin(TowerState state)
        {
            SharedOf.Remove(state);
            if (!Stepped.TryGetValue(state, out _)) return;
            var units = new Dictionary<string, Unit>();
            foreach (var entry in state.Units.Entries) units[entry.Key] = entry.Value;
            SharedOf.Add(state, new SharedUnits(units));
        }

        /// <summary>A successful command: TS goes on with a full copy of the state, which shares nothing.</summary>
        public static void Unshare(TowerState state) => SharedOf.Remove(state);

        /// <summary>TS `endStepCopy`: the call returns `state`, and a later call may share its units.</summary>
        public static void End(TowerState state)
        {
            SharedOf.Remove(state);
            Stepped.AddOrUpdate(state, Marker);
        }

        /// <summary>
        /// TS `writableUnit`, reduced to its one visible result: true when TS would copy the unit now,
        /// so that the unit it returns is a different object from the shared one.
        /// </summary>
        public static bool WritableUnit(TowerState state, Unit unit)
        {
            if (!SharedOf.TryGetValue(state, out var shared)) return false;
            if (!state.Units.TryGetValue(unit.Id, out var current)) throw new InvalidOperationException("Unit " + unit.Id + " is not in the tower");
            if (!shared.Units.TryGetValue(unit.Id, out var start) || !ReferenceEquals(start, current)) return false;
            shared.Units.Remove(unit.Id);
            return true;
        }
    }
}

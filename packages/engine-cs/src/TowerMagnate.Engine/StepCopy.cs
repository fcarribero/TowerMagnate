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
            /// <summary>The units record the call started with; it may change during the call.</summary>
            private readonly JsRecord<Unit> _record;
            private readonly Action<string> _hook;
            /// <summary>What `_record` held at the start for each key changed since, null when it held nothing.</summary>
            private Dictionary<string, Unit?>? _startValues;
            /// <summary>Entries set after the start: a unit added to the shared record, or null once a unit is copied.</summary>
            private Dictionary<string, Unit?>? _overrides;

            /// <summary>
            /// The unit objects the call started with are read from the record itself, and the record tells
            /// the first change of each key, so the call does not copy every unit when it begins.
            /// </summary>
            public SharedUnits(JsRecord<Unit> record)
            {
                _record = record;
                _hook = RememberStart;
                record.BeforeChange = _hook;
            }

            private void RememberStart(string key)
            {
                _startValues ??= new Dictionary<string, Unit?>(StringComparer.Ordinal);
                if (_startValues.ContainsKey(key)) return;
                _startValues[key] = _record.TryGetValue(key, out var unit) ? unit : null;
            }

            /// <summary>The unit object the call started with for this id; false once it is copied or when there was none.</summary>
            public bool TryGetStart(string id, out Unit? unit)
            {
                if (_overrides != null && _overrides.TryGetValue(id, out unit)) return unit != null;
                if (_startValues != null && _startValues.TryGetValue(id, out unit)) return unit != null;
                var found = _record.TryGetValue(id, out var current);
                unit = found ? current : null;
                return found;
            }

            public void SetStart(string id, Unit? unit)
            {
                _overrides ??= new Dictionary<string, Unit?>(StringComparer.Ordinal);
                _overrides[id] = unit;
            }

            /// <summary>Stops listening to the record once the sharing ends.</summary>
            public void Detach()
            {
                if (ReferenceEquals(_record.BeforeChange, _hook)) _record.BeforeChange = null;
            }

            /// <summary>
            /// True while the units record itself is still the input state's record. TS copies the record
            /// on the first `writableUnits` call, which every `writableUnit` call makes; until then a unit
            /// set straight into the record lands in the shared record too.
            /// </summary>
            public bool RecordShared { get; set; } = true;
        }

        private static readonly ConditionalWeakTable<TowerState, SharedUnits> SharedOf = new ConditionalWeakTable<TowerState, SharedUnits>();

        /// <summary>States a step call returned (TS `steppedStates`).</summary>
        private static readonly ConditionalWeakTable<TowerState, object> Stepped = new ConditionalWeakTable<TowerState, object>();

        private static readonly object Marker = new object();

        /// <summary>
        /// One token per TS units record. The C# units record of a state is one object for the whole
        /// call, while TS replaces it whenever it copies the record; the token changes at those points,
        /// so a memo kept by TS units record identity can be kept by this token instead.
        /// </summary>
        private static readonly ConditionalWeakTable<JsRecord<Unit>, object> RecordTokens = new ConditionalWeakTable<JsRecord<Unit>, object>();

        /// <summary>
        /// Stands for the identity of the TS units record of `state`: the same object while TS would
        /// keep the same record, a new one once TS would have copied it.
        /// </summary>
        public static object UnitsRecordToken(TowerState state) => RecordTokens.GetValue(state.Units, _ => new object());

        /// <summary>TS put a new units record in `state`.</summary>
        private static void NewUnitsRecord(TowerState state) => RecordTokens.AddOrUpdate(state.Units, new object());

        /// <summary>TS `stepCopy`: starts a step call on `state`.</summary>
        public static void Begin(TowerState state)
        {
            StopSharing(state);
            if (!Stepped.TryGetValue(state, out _))
            {
                // TS copies the units of a state no step call returned.
                NewUnitsRecord(state);
                return;
            }
            SharedOf.Add(state, new SharedUnits(state.Units));
        }

        private static void StopSharing(TowerState state)
        {
            if (!SharedOf.TryGetValue(state, out var shared)) return;
            shared.Detach();
            SharedOf.Remove(state);
        }

        /// <summary>A successful command: TS goes on with a full copy of the state, which shares nothing.</summary>
        public static void Unshare(TowerState state) => StopSharing(state);

        /// <summary>Drops the sharing of a step call that ended, normally or by an exception.</summary>
        public static void Abandon(TowerState state) => StopSharing(state);

        /// <summary>TS `endStepCopy`: the call returns `state`, and a later call may share its units.</summary>
        public static void End(TowerState state)
        {
            StopSharing(state);
            if (!Stepped.TryGetValue(state, out _)) Stepped.Add(state, Marker);
        }

        /// <summary>
        /// A unit set straight into the units record during a step call (construction.ts completeSite).
        /// While TS still shares the record, the new unit is in the shared record too, so a later
        /// `writableUnit` copies it like any unit the call started with.
        /// </summary>
        public static void AddedUnit(TowerState state, string id, Unit unit)
        {
            if (!SharedOf.TryGetValue(state, out var shared) || !shared.RecordShared) return;
            shared.SetStart(id, unit);
        }

        /// <summary>
        /// TS `writableUnits`: the units record is the call's own from now on. The `WritableUnit` calls
        /// make it, and Bomb.DestroyUnit calls it directly when it deletes a unit (events/bomb.ts).
        /// </summary>
        public static void WritableUnits(TowerState state)
        {
            if (SharedOf.TryGetValue(state, out var shared)) CopyRecord(state, shared);
        }

        private static void CopyRecord(TowerState state, SharedUnits shared)
        {
            if (!shared.RecordShared) return;
            shared.RecordShared = false;
            NewUnitsRecord(state);
        }

        /// <summary>
        /// TS `writableUnit`, reduced to its one visible result: true when TS would copy the unit now,
        /// so that the unit it returns is a different object from the shared one.
        /// </summary>
        public static bool WritableUnit(TowerState state, Unit unit)
        {
            if (!SharedOf.TryGetValue(state, out var shared)) return false;
            CopyRecord(state, shared);
            if (!state.Units.TryGetValue(unit.Id, out var current)) throw new InvalidOperationException("Unit " + unit.Id + " is not in the tower");
            if (!shared.TryGetStart(unit.Id, out var start) || !ReferenceEquals(start, current)) return false;
            shared.SetStart(unit.Id, null);
            return true;
        }
    }
}

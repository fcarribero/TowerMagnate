using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Columns with structure on a level, and the leftmost of them (null when there are none).</summary>
    public readonly struct LevelStructure
    {
        public LevelStructure(double columns, double? leftmost)
        {
            Columns = columns;
            Leftmost = leftmost;
        }

        public double Columns { get; }
        public double? Leftmost { get; }
    }

    /// <summary>Port of events/guards.ts.</summary>
    public static class Guards
    {
        /// <summary>Marks the officer as taken over by an event, so the shift routine leaves them alone.</summary>
        private static void Summon(PersonPool pool, int slot)
        {
            var routine = PolicePhase.DecodePoliceRoutine(pool.Trip[slot]);
            pool.Trip[slot] = PolicePhase.EncodePoliceRoutine(new PoliceRoutine("summoned", routine?.EntranceOnRight ?? false));
            pool.DueStep[slot] = People.NothingDue;
        }

        /// <summary>Removes a person's entry from a record keyed by person number.</summary>
        public static void Forget<T>(JsRecord<T> record, double person) => record.Remove(JsNumber.ToJsString(person));

        /// <summary>Slots of the police on duty in the tower (in uniform, inside it), in increasing person id.</summary>
        public static List<int> GuardSlots(PersonPool pool)
        {
            var slots = new List<int>();
            for (var slot = 0; slot < pool.Kind.Count; slot++)
            {
                if (PolicePhase.IsPoliceOnDuty(pool, slot)) slots.Add(slot);
            }
            return slots;
        }

        /// <summary>Sends the guard to `to`, dropping whatever trip it was on. False when there is no route.</summary>
        public static bool SendGuard(StepContext context, int slot, TrekPlace to)
        {
            Trek.CancelTrek(context, slot);
            Summon(context.State.People, slot);
            return Trek.StartTrek(context, slot, to);
        }

        /// <summary>True when the guard has stopped travelling and stands on `level`.</summary>
        public static bool IsStandingOn(PersonPool pool, int slot, double level) =>
            !Trek.IsOnTrek(pool, slot) && pool.Level[slot] == level;

        /// <summary>Sends the guard back to its office unless it is already there and still.</summary>
        public static void SendGuardHome(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            if (!state.Units.TryGetValue("u" + JsNumber.ToJsString(pool.HomeUnit[slot]), out var office)) return;
            var column = pool.Column[slot];
            var inOffice = pool.Level[slot] == office.Level &&
                column >= office.X &&
                column < office.X + Balance.UnitCatalog[office.Type].Width;
            if (inOffice && !Trek.IsOnTrek(pool, slot)) return;
            SendGuard(context, slot, Police.PoliceBasePlace(pool, slot, office));
        }

        public static void SendGuardsHome(StepContext context)
        {
            foreach (var slot in GuardSlots(context.State.People)) SendGuardHome(context, slot);
        }

        /// <summary>Columns with structure on a level, and the leftmost of them (null when there are none).</summary>
        public static LevelStructure StructureOfLevel(GridState grid, double level)
        {
            if (!grid.Levels.TryGetValue(JsNumber.ToJsString(level), out var row)) return new LevelStructure(0, null);
            double columns = 0;
            foreach (var span in row.Structure) columns += span.X1 - span.X0 + 1;
            return new LevelStructure(columns, row.Structure.Count > 0 ? row.Structure[0].X0 : (double?)null);
        }
    }
}

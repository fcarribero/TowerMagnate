using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of police.ts. PARTIAL: so far the roster and `WatchedCells`, which trek needs (Task 10), and
    /// `TopUpOffice`, which the buyUpgrade command calls (Task 11); the police
    /// system and `policeRosterHook` come with Task 14.
    /// </summary>
    public static class Police
    {
        /// <summary>
        /// The officers of each security office in id order: the first 7 are the first shift, the next 7
        /// the second, the last 7 the third. An officer's place in that list gives the shift and the spot
        /// (the position inside the shift), so the roster needs no stored fields and old saves fit it.
        /// </summary>
        private sealed class Roster
        {
            public Roster(int length, double nextId)
            {
                Length = length;
                NextId = nextId;
                Shift = new byte[length];
                Spot = new byte[length];
                Relief = new int[length];
                for (var slot = 0; slot < length; slot++) Relief[slot] = -1;
            }

            public int Length { get; }
            public double NextId { get; }
            /// <summary>Office numbers in the order the TS map first saw them, for iteration.</summary>
            public List<double> OfficeOrder { get; } = new List<double>();
            public Dictionary<double, List<int>> Offices { get; } = new Dictionary<double, List<int>>();
            public byte[] Shift { get; }
            public byte[] Spot { get; }
            /// <summary>The slot of the officer who takes over this officer's spot, or -1.</summary>
            public int[] Relief { get; }
            public double PoliceCount { get; set; }
        }

        private static readonly ConditionalWeakTable<PersonPool, Roster> Rosters = new ConditionalWeakTable<PersonPool, Roster>();

        private static Roster BuildRoster(PersonPool pool)
        {
            var length = pool.Id.Count;
            var roster = new Roster(length, pool.NextId);
            for (var slot = 0; slot < length; slot++)
            {
                if (!PolicePhase.IsPolice(pool, slot)) continue;
                var office = pool.HomeUnit[slot];
                if (!roster.Offices.TryGetValue(office, out var list))
                {
                    list = new List<int>();
                    roster.Offices[office] = list;
                    roster.OfficeOrder.Add(office);
                }
                list.Add(slot);
                roster.PoliceCount += 1;
            }
            var baseCount = (int)(Balance.SecurityShifts * Balance.SecuritySpots);
            var shifts = (int)Balance.SecurityShifts;
            var spots = (int)Balance.SecuritySpots;
            foreach (var office in roster.OfficeOrder)
            {
                var list = roster.Offices[office];
                for (var index = 0; index < list.Count; index++)
                {
                    var slot = list[index];
                    int shift;
                    int spot;
                    int next;
                    if (index < baseCount)
                    {
                        shift = (index / spots) % shifts;
                        spot = index % spots;
                        next = ((shift + 1) % shifts) * spots + spot;
                    }
                    else
                    {
                        // Officers added by the guards upgrade come after the first 21, one per shift in turn.
                        var extra = index - baseCount;
                        shift = extra % shifts;
                        spot = spots + extra / shifts;
                        next = baseCount + (spot - spots) * shifts + ((shift + 1) % shifts);
                    }
                    // Uint8Array stores the number mod 256.
                    roster.Shift[slot] = unchecked((byte)shift);
                    roster.Spot[slot] = unchecked((byte)spot);
                    roster.Relief[slot] = next < list.Count ? list[next] : -1;
                }
            }
            return roster;
        }

        private static Roster RosterOf(PersonPool pool)
        {
            if (Rosters.TryGetValue(pool, out var known) && known.Length == pool.Id.Count && known.NextId == pool.NextId) return known;
            var fresh = BuildRoster(pool);
            Rosters.AddOrUpdate(pool, fresh);
            return fresh;
        }

        /// <summary>
        /// Adds the officers an office lacks, off duty, so every office has its three shifts, and the
        /// officers its guards upgrade pays for (SECURITY_GUARDS_PER_LEVEL per shift and level).
        /// </summary>
        public static void TopUpOffice(TowerState state, Unit office)
        {
            var people = People.UnitPeople(office.Type);
            if (people == null || people.Value.Kind != "police") return;
            var homeUnit = Units.UnitNumber(office.Id);
            double guards = 0;
            office.Upgrades?.TryGetValue("guards", out guards);
            var have = PoliceRosterOf(state.People, homeUnit).Count;
            var extra = guards * Balance.SecurityGuardsPerLevel * Balance.SecurityShifts;
            for (double index = have; index < people.Value.Count + extra; index++)
            {
                var slot = state.People.Id.Count;
                People.AddPerson(state, new NewPerson { Kind = "police", HomeUnit = homeUnit, Level = office.Level, Column = office.X });
                state.People.Trip[slot] = PolicePhase.EncodePoliceRoutine(new PoliceRoutine("off", false));
            }
        }

        private static readonly List<int> NoOfficers = new List<int>();

        /// <summary>The slots of the officers of one office in roster order.</summary>
        public static IReadOnlyList<int> PoliceRosterOf(PersonPool pool, double officeNumber) =>
            RosterOf(pool).Offices.TryGetValue(officeNumber, out var list) ? list : NoOfficers;

        private sealed class WatchedMemo
        {
            public WatchedMemo(double step, Dictionary<double, byte[]>? watched)
            {
                Step = step;
                Watched = watched;
            }

            public double Step { get; }
            public Dictionary<double, byte[]>? Watched { get; }
        }

        private static readonly ConditionalWeakTable<TowerState, WatchedMemo> WatchedMemos = new ConditionalWeakTable<TowerState, WatchedMemo>();

        /// <summary>
        /// The cells that patrolling officers of offices with cameras watch at this step, by level, or null
        /// when there are none. Worked out once per state and step from where the officers stand.
        /// </summary>
        public static Dictionary<double, byte[]>? WatchedCells(TowerState state)
        {
            if (WatchedMemos.TryGetValue(state, out var kept) && kept.Step == state.Step) return kept.Watched;
            Dictionary<double, byte[]>? watched = null;
            var pool = state.People;
            var roster = RosterOf(pool);
            if (roster.PoliceCount > 0)
            {
                foreach (var officeNumber in roster.OfficeOrder)
                {
                    var list = roster.Offices[officeNumber];
                    double cameras = 0;
                    if (state.Units.TryGetValue("u" + JsNumber.ToJsString(officeNumber), out var office) && office.Type == "security")
                    {
                        cameras = office.Upgrades != null && office.Upgrades.TryGetValue("cameras", out var level) ? level : 0;
                    }
                    if (cameras <= 0) continue;
                    var reach = cameras * Balance.SecurityCameraColumns;
                    foreach (var slot in list)
                    {
                        var phase = PolicePhase.PolicePhaseAt(pool, slot);
                        if (phase != "patrolling" && phase != "lingering") continue;
                        var level = pool.Level[slot];
                        var column = pool.Column[slot];
                        if (watched == null) watched = new Dictionary<double, byte[]>();
                        if (!watched.TryGetValue(level, out var row))
                        {
                            row = new byte[(int)Levels.LastColumn + 1];
                            watched[level] = row;
                        }
                        Fill(row, JsMath.Max(0, column - reach), JsMath.Min(Levels.LastColumn, column + reach) + 1);
                    }
                }
            }
            WatchedMemos.AddOrUpdate(state, new WatchedMemo(state.Step, watched));
            return watched;
        }

        /// <summary>`Uint8Array.prototype.fill(1, start, end)`: whole indexes from start up to end.</summary>
        private static void Fill(byte[] row, double start, double end)
        {
            var from = (int)Math.Max(0, Math.Min(row.Length, Math.Truncate(start)));
            var to = (int)Math.Max(0, Math.Min(row.Length, Math.Truncate(end)));
            for (var index = from; index < to; index++) row[index] = 1;
        }
    }
}

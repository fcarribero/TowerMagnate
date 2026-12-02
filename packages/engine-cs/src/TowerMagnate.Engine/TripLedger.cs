using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of trip-ledger.ts.</summary>
    public static class TripLedger
    {
        private static readonly double MaidKind = Array.IndexOf(Shared.People.PersonKinds, "maid");
        private static readonly double PoliceKind = Array.IndexOf(Shared.People.PersonKinds, "police");
        private static readonly double BuilderKind = Array.IndexOf(Shared.People.PersonKinds, "builder");
        private static readonly double CourierKind = Array.IndexOf(Shared.People.PersonKinds, "courier");
        private static readonly double CleanerKind = Array.IndexOf(Shared.People.PersonKinds, "cleaner");
        private static readonly double DoctorKind = Array.IndexOf(Shared.People.PersonKinds, "doctor");
        private static readonly double OfficeWorkerKind = Array.IndexOf(Shared.People.PersonKinds, "officeWorker");

        /// <summary>Office workers mind neither noise nor long walks; they still feel dirt and everything else.</summary>
        public static bool MindsNoiseAndWalks(PersonPool pool, int slot) => pool.Kind[slot] != OfficeWorkerKind;

        /// <summary>
        /// What the person feels of the cell they are on. Office workers do not feel noise, and a person
        /// inside their own hotel room does not feel its dirt: the maids clean it.
        /// </summary>
        public static Felt FeltAt(TowerState state, int slot, double level, double column)
        {
            var pool = state.People;
            var occupant = Grid.OccupantAt(state.Grid, level, column);
            var ownRoom = false;
            if (occupant is UnitOccupant unitOccupant &&
                unitOccupant.Id == "u" + JsNumber.ToJsString(pool.HomeUnit[slot]) &&
                state.Units.TryGetValue(unitOccupant.Id, out var unit))
            {
                ownRoom = unit.Hotel != null;
            }
            return new Felt(MindsNoiseAndWalks(pool, slot), !ownRoom);
        }

        private static bool RecordsStress(PersonPool pool, int slot) =>
            pool.Kind[slot] != MaidKind &&
            pool.Kind[slot] != PoliceKind &&
            pool.Kind[slot] != BuilderKind &&
            pool.Kind[slot] != CourierKind &&
            pool.Kind[slot] != CleanerKind &&
            pool.Kind[slot] != DoctorKind;

        /// <summary>The trips a person ended in the last week, oldest first.</summary>
        public static List<RecordedTrip> TripsOf(TowerState state, double personId)
        {
            var trips = new List<RecordedTrip>();
            if (!state.TripLedger.TryGetValue(JsNumber.ToJsString(personId), out var flat)) return trips;
            for (var at = 0; at < flat.Count; at += 2)
            {
                trips.Add(new RecordedTrip { EndStep = flat[at], Stress = flat[at + 1] });
            }
            return trips;
        }

        /// <summary>The stress of the part under way. A ride counts the stops it passes when it ends, not its time.</summary>
        private static double UnderWaySteps(TowerState state, int slot, string? part)
        {
            var pool = state.People;
            var elapsed = state.Step - pool.TripPartStep[slot];
            if (part == "queued") return JsMath.Max(0, elapsed - pool.TripPartCut[slot]);
            return 0;
        }

        private struct LedgerWindow
        {
            public double Sum;
            public double Count;
            /// <summary>First step after the current one at which a trip enters or leaves the window.</summary>
            public double NextChange;
        }

        private static LedgerWindow WindowOf(TowerState state, int slot)
        {
            // A number key finds the same entry as its string without building the string.
            state.TripLedger.TryGetValue(JsNumber.ToJsString(state.People.Id[slot]), out var flat);
            var oldest = state.Step - Balance.StressWindowSteps;
            double sum = 0;
            double count = 0;
            var nextChange = double.PositiveInfinity;
            if (flat != null)
            {
                for (var at = 0; at < flat.Count; at += 2)
                {
                    var endStep = flat[at];
                    if (endStep > state.Step)
                    {
                        nextChange = JsMath.Min(nextChange, endStep);
                        continue;
                    }
                    if (endStep < oldest) continue;
                    sum += flat[at + 1];
                    count += 1;
                    nextChange = JsMath.Min(nextChange, endStep + Balance.StressWindowSteps + 1);
                }
            }
            return new LedgerWindow { Sum = sum, Count = count, NextChange = nextChange };
        }

        /// <summary>
        /// First step at which the stress so far of the part under way pushes the average up by one, or
        /// Infinity when it can't before the trip cap.
        /// </summary>
        private static double NextStressRise(TowerState state, int slot, string? part, LedgerWindow window, double stress)
        {
            if (part == null) return double.PositiveInfinity;
            var pool = state.People;
            var neededSoFar = (stress + 1) * (window.Count + 1) - window.Sum;
            if (neededSoFar > Balance.StressTripCap) return double.PositiveInfinity;
            var startsCounting = pool.TripPartStep[slot] + (part == "queued" ? pool.TripPartCut[slot] : 0);
            return startsCounting + neededSoFar - pool.TripSum[slot];
        }

        /// <summary>
        /// Sets the stored person stress P from the trips ended in the last week and, when the person is
        /// on a trip, the stress so far of that trip including the wait or ride under way. Returns the
        /// first later step at which P can change while the trip parts stay as they are. `part` is
        /// "queued", "riding" or null.
        /// </summary>
        public static double RefreshPersonStress(TowerState state, int slot, bool onTrip, string? part = null)
        {
            var pool = state.People;
            if (!RecordsStress(pool, slot)) return double.PositiveInfinity;
            var soFar = pool.TripSum[slot] + UnderWaySteps(state, slot, part);
            var window = WindowOf(state, slot);
            var stress = PersonStress.AverageStress(window.Sum, window.Count, onTrip ? TripStress.CappedStress(soFar) : (double?)null);
            pool.Stress[slot] = stress;
            var rise = onTrip ? NextStressRise(state, slot, part, window, stress) : double.PositiveInfinity;
            return JsMath.Max(state.Step + 1, JsMath.Min(window.NextChange, rise));
        }

        /// <summary>A trip that ends mid-wait or mid-ride keeps the part under way.</summary>
        public static void SettlePartUnderWay(TowerState state, int slot, string? part)
        {
            var pool = state.People;
            var steps = UnderWaySteps(state, slot, part);
            pool.TripSum[slot] = pool.TripSum[slot] + steps;
            AddCause(pool, slot, part == "riding" ? "ride" : "wait", steps);
            pool.TripPartStep[slot] = 0;
        }

        private static void ClearParts(PersonPool pool, int slot)
        {
            pool.TripSum[slot] = 0;
            pool.TripSlowFloors[slot] = 0;
            pool.TripPartStep[slot] = 0;
            pool.TripPartCut[slot] = 0;
        }

        private static List<double> StillInWindow(TowerState state, List<double>? flat)
        {
            var oldest = state.Step - Balance.StressWindowSteps;
            var kept = new List<double>();
            if (flat == null) return kept;
            for (var at = 0; at < flat.Count; at += 2)
            {
                if (flat[at] >= oldest)
                {
                    kept.Add(flat[at]);
                    kept.Add(flat[at + 1]);
                }
            }
            return kept;
        }

        /// <summary>
        /// Files the trip the person is on, or has pending after failed searches, into their ledger at
        /// the current step. Maids and police record nothing. The trip parts start again from zero.
        /// </summary>
        public static void RecordTrip(TowerState state, int slot, bool nightReset = false)
        {
            var pool = state.People;
            if (!RecordsStress(pool, slot))
            {
                ClearParts(pool, slot);
                return;
            }
            var failedAttempt = nightReset ? Balance.StressNoRoute : 0;
            var sum = pool.TripSum[slot] + failedAttempt;
            var stress = TripStress.FinishedTripStress(sum, pool.TripSlowFloors[slot]);
            AddCause(pool, slot, "noRoute", failedAttempt);
            // The extra for a long slow trip counts as riding.
            AddCause(pool, slot, "ride", JsMath.Max(0, stress - sum));
            var key = JsNumber.ToJsString(pool.Id[slot]);
            state.TripLedger.TryGetValue(key, out var previous);
            var entries = StillInWindow(state, previous);
            entries.Add(state.Step);
            entries.Add(stress);
            state.TripLedger.Set(key, entries);
            if (state.Units.TryGetValue("u" + JsNumber.ToJsString(pool.HomeUnit[slot]), out var home) && home.Type != "retail-shop")
            {
                UnitEvaluation.FileUnitTrip(state, home, state.Step, stress);
            }
            ClearParts(pool, slot);
            RefreshPersonStress(state, slot, false);
        }

        /// <summary>Trip stress of the person's trip that ended at the current step, or null if none did.</summary>
        public static double? StressOfTripEndedNow(TowerState state, int slot)
        {
            if (!state.TripLedger.TryGetValue(JsNumber.ToJsString(state.People.Id[slot]), out var flat)) return null;
            if (flat.Count < 2 || flat[flat.Count - 2] != state.Step) return null;
            return flat[flat.Count - 1];
        }

        /// <summary>Trip stress of the last trip the person ended, or null if they have none on record.</summary>
        public static double? StressOfLastTrip(TowerState state, int slot)
        {
            if (!state.TripLedger.TryGetValue(JsNumber.ToJsString(state.People.Id[slot]), out var flat)) return null;
            return flat.Count < 2 ? (double?)null : flat[flat.Count - 1];
        }

        /// <summary>True when the person has stress parts that no recorded trip holds yet.</summary>
        public static bool HasPendingTrip(PersonPool pool, int slot) =>
            pool.TripSum[slot] > 0 || pool.TripSlowFloors[slot] > 0;

        /// <summary>
        /// Adds stress steps to the running total of one cause (stress-evaluation 2.8). Only people who
        /// record stress keep causes; the totals fade every day with `FadeStressCausesHook`.
        /// </summary>
        public static void AddCause(PersonPool pool, int slot, string cause, double steps)
        {
            if (steps <= 0 || !RecordsStress(pool, slot)) return;
            var totals = People.CauseArray(pool, cause);
            totals[slot] = totals[slot] + steps;
        }

        /// <summary>The running total of every cause for one person.</summary>
        public static JsRecord<double> StressCausesOf(PersonPool pool, int slot)
        {
            var totals = new JsRecord<double>();
            foreach (var cause in Shared.People.StressCauses) totals.Set(cause, People.CauseArray(pool, cause)[slot]);
            return totals;
        }

        /// <summary>At 00:00 every cause total keeps STRESS_CAUSE_DAILY_KEEP of itself, so old causes fade.</summary>
        public static readonly ScheduledHook FadeStressCausesHook = new ScheduledHook(
            "stress-causes-fade",
            HookSchedule.EveryDay(0, 0),
            (context, occurrence) =>
            {
                var pool = context.State.People;
                foreach (var cause in Shared.People.StressCauses)
                {
                    var totals = People.CauseArray(pool, cause);
                    for (var slot = 0; slot < totals.Count; slot++)
                    {
                        var kept = totals[slot] * Balance.StressCauseDailyKeep;
                        totals[slot] = kept < 0.5 ? 0 : JsMath.Round(kept * 100) / 100;
                    }
                }
            });

        /// <summary>A vehicle that finds every parking space taken weighs on the trip in (people spec 17.2).</summary>
        public static void AddParkingFailure(PersonPool pool, int slot, string cause = "parking")
        {
            if (!RecordsStress(pool, slot)) return;
            pool.TripSum[slot] = pool.TripSum[slot] + Balance.StressNoParking;
            AddCause(pool, slot, cause, Balance.StressNoParking);
        }

        public static void AddFailedSearch(PersonPool pool, int slot)
        {
            pool.TripSum[slot] = pool.TripSum[slot] + Balance.StressNoRoute;
            AddCause(pool, slot, "noRoute", Balance.StressNoRoute);
        }

        /// <summary>
        /// The stress of walking a column (`walk`); only people who record stress feel it. A negative
        /// amount is calm, which takes stress off and is kept as its own cause.
        /// </summary>
        public static void AddAmbient(PersonPool pool, int slot, double delta)
        {
            if (delta == 0 || !RecordsStress(pool, slot)) return;
            pool.TripSum[slot] = pool.TripSum[slot] + delta;
            if (delta > 0) AddCause(pool, slot, "walk", delta);
            else AddCause(pool, slot, "calm", -delta);
        }

        /// <summary>
        /// Noise and dirt felt where the person is, as whole steps from `StepsFelt` over their sum. The
        /// steps go to the `noise` and `dirt` causes in proportion to the two parts; calm takes stress off.
        /// </summary>
        public static void AddSurroundings(PersonPool pool, int slot, double delta, (double Noise, double Dirt) parts)
        {
            if (delta == 0 || !RecordsStress(pool, slot)) return;
            pool.TripSum[slot] = pool.TripSum[slot] + delta;
            if (delta < 0)
            {
                AddCause(pool, slot, "calm", -delta);
                return;
            }
            var total = parts.Noise + parts.Dirt;
            var noiseShare = total > 0 ? parts.Noise / total : 0;
            AddCause(pool, slot, "noise", delta * noiseShare);
            AddCause(pool, slot, "dirt", delta * (1 - noiseShare));
        }

        /// <summary>
        /// The time since the person's last trip ended, spent where they stand now, counts into the trip
        /// they start. It is one lookup per trip, so people sitting still cost nothing.
        /// </summary>
        public static void AddStay(TowerState state, int slot)
        {
            var pool = state.People;
            if (!RecordsStress(pool, slot)) return;
            if (!state.TripLedger.TryGetValue(JsNumber.ToJsString(pool.Id[slot]), out var flat) || flat.Count < 2) return;
            var minutes = JsMath.Min(Heat.StayMaxMinutes, Math.Floor((state.Step - flat[flat.Count - 2]) / 6));
            var level = pool.Level[slot];
            var column = pool.Column[slot];
            var parts = Lobbies.CellStressParts(state, level, column, FeltAt(state, slot, level, column));
            AddSurroundings(
                pool,
                slot,
                Heat.StepsFelt(parts.Noise + parts.Dirt, minutes, pool.Id[slot], Math.Floor(state.Step / 6)),
                parts);
        }

        public static void AddFullQueueEvent(PersonPool pool, int slot)
        {
            pool.TripSum[slot] = pool.TripSum[slot] + Balance.StressQueueFull;
            AddCause(pool, slot, "queue", Balance.StressQueueFull);
        }

        /// <summary>`kind` is "stairs" or "escalator".</summary>
        public static void AddFlight(PersonPool pool, int slot, string kind)
        {
            var stairs = kind == "stairs";
            var stress = stairs ? Balance.StressStairFloor : Balance.StressEscalatorFloor;
            pool.TripSum[slot] = pool.TripSum[slot] + stress;
            AddCause(pool, slot, "stairs", stress);
            if (stairs) pool.TripSlowFloors[slot] = pool.TripSlowFloors[slot] + 1;
        }

        public static List<(double Level, double Height)> LobbyBases(GridState grid)
        {
            var bases = new List<(double Level, double Height)>();
            if (grid.MainLobbyHeight is double main && main != 0) bases.Add((1, main));
            foreach (var entry in grid.SkyLobbyHeights.Entries)
            {
                if (entry.Value != 0) bases.Add((double.Parse(entry.Key, System.Globalization.CultureInfo.InvariantCulture), entry.Value));
            }
            return bases;
        }

        /// <summary>Height of the lobby that has a lobby cell at this level and column, or null.</summary>
        public static double? LobbyHeightAt(GridState grid, double level, double column)
        {
            var onLobbyCell = false;
            if (grid.Levels.TryGetValue(JsNumber.ToJsString(level), out var row) && row != null)
            {
                foreach (var span in row.Structure)
                {
                    if (span.Kind == "lobby" && span.X0 <= column && column <= span.X1)
                    {
                        onLobbyCell = true;
                        break;
                    }
                }
            }
            if (!onLobbyCell) return null;
            foreach (var (baseLevel, height) in LobbyBases(grid))
            {
                if (BuildLobby.LobbyRows(baseLevel, height).Contains(level)) return height;
            }
            return null;
        }

        /// <summary>
        /// A person joins a queue: the wait starts, and a tall lobby cuts it when the ride goes up.
        /// `lobbyHeight` is `LobbyHeightAt` the person's level and the shaft's column.
        /// </summary>
        public static void StartWait(TowerState state, int slot, string direction, double? lobbyHeight)
        {
            var pool = state.People;
            pool.TripPartStep[slot] = state.Step;
            pool.TripPartCut[slot] = TripStress.TallLobbyCut(direction, lobbyHeight);
        }

        /// <summary>The person steps into a car: the counted wait is final and the ride starts.</summary>
        public static void BoardCar(TowerState state, int slot)
        {
            var pool = state.People;
            var wait = state.Step - pool.TripPartStep[slot];
            var counted = JsMath.Max(0, wait - pool.TripPartCut[slot]);
            pool.TripSum[slot] = pool.TripSum[slot] + counted;
            AddCause(pool, slot, "wait", counted);
            pool.TripPartStep[slot] = state.Step;
            pool.TripPartCut[slot] = 0;
        }

        /// <summary>Enabled stops of the shaft strictly between two levels: the stops the car passes.</summary>
        private static double StopsPassed(Shaft shaft, double from, double to)
        {
            var low = JsMath.Min(TransportGraph.FloorIndex(from), TransportGraph.FloorIndex(to));
            var high = JsMath.Max(TransportGraph.FloorIndex(from), TransportGraph.FloorIndex(to));
            double passed = 0;
            foreach (var stop in shaft.Stops)
            {
                if (TransportGraph.FloorIndex(stop) > low && TransportGraph.FloorIndex(stop) < high) passed++;
            }
            return passed;
        }

        /// <summary>
        /// The person leaves the car at `to`; their level is still the one they boarded on. The ride's
        /// stress is 5 for each enabled stop the car passes, however long it takes: a car that goes straight
        /// to the person's floor adds nothing. Outside an express, those stops count toward the long-trip
        /// extra.
        /// </summary>
        public static void FinishRide(TowerState state, int slot, Shaft? shaft, double to)
        {
            var pool = state.People;
            var from = pool.Level[slot];
            var passed = shaft != null ? StopsPassed(shaft, from, to) : 0;
            var stress = passed * Balance.StressRideStopPassed;
            pool.TripSum[slot] = pool.TripSum[slot] + stress;
            AddCause(pool, slot, "ride", stress);
            if (shaft != null && shaft.Type != "express")
            {
                pool.TripSlowFloors[slot] = pool.TripSlowFloors[slot] + passed;
            }
            pool.TripPartStep[slot] = 0;
        }

        /// <summary>
        /// At 03:00 everyone still on a trip, or waiting to retry one, ends it with one more failed
        /// attempt (people P-07). `endTrip` stops the walk of a person who is on a trek.
        /// </summary>
        public static ScheduledHook CreateNightReset(Action<StepContext, int> endTrip, Func<PersonPool, int, bool> isOnTrip)
        {
            return new ScheduledHook(
                "trip-night-reset",
                HookSchedule.EveryDay(3, 0),
                (context, occurrence) =>
                {
                    var state = context.State;
                    var pool = state.People;
                    for (var slot = 0; slot < pool.Id.Count; slot++)
                    {
                        if (isOnTrip(pool, slot)) endTrip(context, slot);
                        else if (HasPendingTrip(pool, slot)) RecordTrip(state, slot, true);
                        else RefreshPersonStress(state, slot, false);
                    }
                });
        }
    }
}

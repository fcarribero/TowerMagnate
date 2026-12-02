using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests.Testing
{
    internal sealed class SliceDay
    {
        public double Day { get; set; }
        public double LeasedOffices { get; set; }
        public double Population { get; set; }
        public double StairTrips { get; set; }
        public double ElevatorTrips { get; set; }
        /// <summary>Rent credited during the day.</summary>
        public double RentIncome { get; set; }
        /// <summary>The rating at the end of the day.</summary>
        public double Stars { get; set; }

        public override bool Equals(object? obj) =>
            obj is SliceDay other && Day == other.Day && LeasedOffices == other.LeasedOffices && Population == other.Population
            && StairTrips == other.StairTrips && ElevatorTrips == other.ElevatorTrips && RentIncome == other.RentIncome && Stars == other.Stars;

        public override int GetHashCode() => Day.GetHashCode();
    }

    /// <summary>A worker setting off: where from and when.</summary>
    internal sealed class WorkerDeparture
    {
        public double Step { get; set; }
        public double HomeUnit { get; set; }
        public bool FromLobby { get; set; }
    }

    internal sealed class SliceRun
    {
        public TowerState State { get; set; } = null!;
        public List<SliceDay> Days { get; set; } = new List<SliceDay>();
        public List<WorkerDeparture> WorkerDepartures { get; set; } = new List<WorkerDeparture>();
        /// <summary>People on a trip at 03:00 of each day.</summary>
        public List<double> MovingAtThreeAm { get; set; } = new List<double>();
        /// <summary>The longest single trip, from setting off to arriving or leaving the tower.</summary>
        public double LongestTripSteps { get; set; }
        /// <summary>The longest time a person on a trip kept the same level, column and phase.</summary>
        public double LongestStuckSteps { get; set; }
        /// <summary>Rating changes, decisions, disasters and their notices, in the order they happened.</summary>
        public List<EngineEvent> Events { get; set; } = new List<EngineEvent>();
        /// <summary>Each bomb threat as it stood on the step it opened.</summary>
        public List<BombThreat> BombThreats { get; set; } = new List<BombThreat>();
        public string Hash { get; set; } = "";
    }

    /// <summary>Port of testing/vertical-slice.ts.</summary>
    internal static class VerticalSlice
    {
        public const double VerticalSliceSeed = 7;
        public const int VerticalSliceDays = 14;
        /// <summary>The day of the forced bomb threat (events 13.7): the last Sunday of the run.</summary>
        public const double ForcedBombDay = 13;

        private const double ShaftCars = 3;
        private static readonly double[] StairColumns = { 194, 202 };
        private const double TowerX1 = 209;
        private const double TopLevel = 10;
        private const double LobbyLevel = 1;
        private static readonly double ThreeAm = 3 * Calendar.StepsPerHour;
        private static readonly double StepsPerWeek = 7 * Clock.StepsPerDay;

        private static readonly double Idle = Array.IndexOf(Trek.TrekPhases, "idle");
        private static readonly double OnStairs = Array.IndexOf(Trek.TrekPhases, "onStairs");
        private static readonly double Riding = Array.IndexOf(Trek.TrekPhases, "riding");
        private static readonly double OfficeWorker = Array.IndexOf(Shared.People.PersonKinds, "officeWorker");

        /// <summary>
        /// The 10-floor office tower of stars 8.6 with a stair flight between every pair of levels.
        /// Flights alternate between two columns so each landing sits on free floor.
        /// </summary>
        public static TowerPlan VerticalSliceTowerPlan()
        {
            var plan = TenFloorOfficeTower.TenFloorOfficeTowerPlan();
            var flights = new List<PlannedFlight>();
            for (var level = LobbyLevel; level < TopLevel; level++)
            {
                flights.Add(new PlannedFlight { Type = "stairs", X = StairColumns[(int)(level % 2)], Level = level });
            }
            return new TowerPlan
            {
                Seed = VerticalSliceSeed,
                Lobby = (100, TowerX1, null),
                Floors = new List<PlannedFloors> { new PlannedFloors { From = 2, To = TopLevel, X0 = 100, X1 = TowerX1 } },
                Units = plan.Units,
                Shafts = plan.Shafts.Select(shaft => new PlannedShaft { Type = shaft.Type, X = shaft.X, Bottom = shaft.Bottom, Top = shaft.Top, Cars = ShaftCars }).ToList(),
                Flights = flights,
            };
        }

        public static TowerState VerticalSliceTower() => TowerBuilder.BuildTower(VerticalSliceTowerPlan()).State;

        /// <summary>
        /// The scenario's 09:00 bomb roll (EV-38, EV-39): off before the forced day, then a threat that
        /// skips the 1 in 60 draw but keeps every other condition of events 4.1.
        /// </summary>
        private static readonly BombRoll ForcedBombRoll = context =>
        {
            var day = Math.Floor(context.State.Step / Clock.StepsPerDay);
            if (day != ForcedBombDay || !Bomb.CanOpenBombThreat(context.State)) return;
            Bomb.OpenRandomBombThreat(context);
        };

        private static readonly SimulationSystem SliceEventsPhase = TowerMagnate.Engine.Events.CreateEventsPhase(ForcedBombRoll);

        /// <summary>The tower systems with the scenario's bomb roll in place of the daily one.</summary>
        public static List<SimulationSystem> VerticalSliceSystems() =>
            Step.TowerSystems.Select(system => ReferenceEquals(system, TowerMagnate.Engine.Events.EventsPhase) ? SliceEventsPhase : system).ToList();

        public static Engine CreateVerticalSliceEngine(IReadOnlyList<SimulationSystem>? extraSystems = null)
        {
            var systems = VerticalSliceSystems();
            if (extraSystems != null) systems.AddRange(extraSystems);
            return Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, systems));
        }

        private sealed class OpenTrip
        {
            public double StartStep;
            public bool UsedStairs;
            public bool Rode;
            public double SeenAt;
            public string Place = "";
            public double PlaceSince;
        }

        private sealed class TripTally
        {
            public double StairTrips;
            public double ElevatorTrips;
            public double LongestTripSteps;
            public double LongestStuckSteps;

            public TripTally Copy() => (TripTally)MemberwiseClone();
        }

        private static string PlaceOf(PersonPool pool, int slot) =>
            JsNumber.ToJsString(pool.Level[slot]) + ":" + JsNumber.ToJsString(pool.Column[slot]) + ":" + JsNumber.ToJsString(pool.Trek[slot]);

        /// <summary>Watches every person's trip phase after each step and counts the trips that end.</summary>
        private static SimulationSystem TripWatcher(TripTally tally, List<WorkerDeparture> departures, List<double> movingAtThreeAm)
        {
            // Keyed by person id; enumerated only in insertion order through `order`, as a JS Map is.
            var open = new Dictionary<double, OpenTrip>();
            var order = new List<double>();
            void Close(OpenTrip trip, double now)
            {
                if (trip.UsedStairs) tally.StairTrips += 1;
                if (trip.Rode) tally.ElevatorTrips += 1;
                tally.LongestTripSteps = Math.Max(tally.LongestTripSteps, now - trip.StartStep);
            }
            void Follow(OpenTrip trip, double phase, string place, double now)
            {
                trip.UsedStairs = trip.UsedStairs || phase == OnStairs;
                trip.Rode = trip.Rode || phase == Riding;
                trip.SeenAt = now;
                if (place == trip.Place)
                {
                    tally.LongestStuckSteps = Math.Max(tally.LongestStuckSteps, now - trip.PlaceSince);
                }
                else
                {
                    trip.Place = place;
                    trip.PlaceSince = now;
                }
            }
            return context =>
            {
                var pool = context.State.People;
                var now = context.State.Step;
                var moving = 0;
                for (var slot = 0; slot < People.PeopleCount(pool); slot++)
                {
                    var personId = pool.Id[slot];
                    var phase = slot < pool.Trek.Count ? pool.Trek[slot] : Idle;
                    open.TryGetValue(personId, out var trip);
                    if (phase == Idle)
                    {
                        if (trip != null)
                        {
                            Close(trip, now);
                            open.Remove(personId);
                            order.Remove(personId);
                        }
                        continue;
                    }
                    moving += 1;
                    var place = PlaceOf(pool, slot);
                    if (trip != null)
                    {
                        Follow(trip, phase, place, now);
                        continue;
                    }
                    open[personId] = new OpenTrip
                    {
                        StartStep = now,
                        UsedStairs = phase == OnStairs,
                        Rode = phase == Riding,
                        SeenAt = now,
                        Place = place,
                        PlaceSince = now,
                    };
                    order.Add(personId);
                    if (pool.Kind[slot] == OfficeWorker)
                    {
                        departures.Add(new WorkerDeparture { Step = now, HomeUnit = pool.HomeUnit[slot], FromLobby = pool.Level[slot] == LobbyLevel });
                    }
                }
                foreach (var personId in order.ToList())
                {
                    var trip = open[personId];
                    if (trip.SeenAt == now) continue;
                    Close(trip, now);
                    open.Remove(personId);
                    order.Remove(personId);
                }
                if (now % Clock.StepsPerDay == ThreeAm) movingAtThreeAm.Add(moving);
            };
        }

        /// <summary>Keeps a copy of each bomb threat on the step it opens.</summary>
        private static SimulationSystem BombThreatWatcher(List<BombThreat> threats) => context =>
        {
            foreach (var active in context.State.ActiveEvents)
            {
                if (!(active is BombThreat bomb) || bomb.Decision.OpenStep != context.State.Step) continue;
                var clone = Newtonsoft.Json.JsonConvert.DeserializeObject<ActiveEvent>(
                    Newtonsoft.Json.JsonConvert.SerializeObject(bomb, Serialization.Settings), Serialization.Settings);
                threats.Add((BombThreat)clone!);
            }
        };

        private static double LeasedOffices(TowerState state) =>
            state.Units.Values.Count(unit => unit.Type == "office" && unit.Lease != null);

        private static readonly HashSet<string> StoryEventTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "starsChanged", "decisionOpened", "decisionClosed", "disaster",
        };

        private static readonly HashSet<string> StoryNewsKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "news.starsUp", "news.bombThreat", "news.decisionDefault", "news.bombSearch", "news.bombFound", "news.bombExploded",
        };

        private static bool IsStoryEvent(EngineEvent engineEvent)
        {
            if (engineEvent is NewsEvent news) return StoryNewsKeys.Contains(news.Key);
            return StoryEventTypes.Contains(engineEvent.Type);
        }

        /// <summary>Plays the vertical slice day by day and reads the summary at the end of each day.</summary>
        public static SliceRun RunVerticalSlice(int days = VerticalSliceDays, TowerState? tower = null)
        {
            var tally = new TripTally();
            var run = new SliceRun();
            var engine = CreateVerticalSliceEngine(new[]
            {
                TripWatcher(tally, run.WorkerDepartures, run.MovingAtThreeAm),
                BombThreatWatcher(run.BombThreats),
            });
            var state = tower ?? VerticalSliceTower();
            double rentCredited = 0;
            for (var day = 0; day < days; day++)
            {
                var before = tally.Copy();
                var result = AcceptStars.StepAcceptingStars((s, c, n) => engine.Step(s, c, n), state, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay);
                state = result.State;
                run.Events.AddRange(result.Events.Where(IsStoryEvent));
                var rentSoFar = RentIncomeOfWeek(state);
                run.Days.Add(new SliceDay
                {
                    Day = day,
                    LeasedOffices = LeasedOffices(state),
                    Population = Population.PopulationOf(state).Total,
                    StairTrips = tally.StairTrips - before.StairTrips,
                    ElevatorTrips = tally.ElevatorTrips - before.ElevatorTrips,
                    RentIncome = rentSoFar - rentCredited,
                    Stars = state.Stars,
                });
                rentCredited = state.Step % StepsPerWeek == 0 ? 0 : rentSoFar;
            }
            run.State = state;
            run.LongestTripSteps = tally.LongestTripSteps;
            run.LongestStuckSteps = tally.LongestStuckSteps;
            run.Hash = Hash.HashState(state);
            return run;
        }

        /// <summary>Rent credited this week; on the step that starts a week the totals have just rolled over.</summary>
        private static double RentIncomeOfWeek(TowerState state)
        {
            var weekJustRolled = state.Step % StepsPerWeek == 0;
            var week = weekJustRolled ? state.Ledger.PreviousWeek : state.Ledger.CurrentWeek;
            return week["rent"].Income;
        }

        private static readonly string[] WeekdayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        /// <summary>`toLocaleString('en-US')` of a whole number: thousands separated by commas.</summary>
        public static string EnUs(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);

        /// <summary>One line per day: leased offices, population, stair trips, elevator trips, rent income, stars.</summary>
        public static string FormatSliceDays(IReadOnlyList<SliceDay> days)
        {
            const string header = "Day  Leased  Population  Stair trips  Elevator trips  Rent income  Stars";
            var lines = new List<string> { header };
            foreach (var day in days)
            {
                lines.Add(string.Join(
                    " ",
                    WeekdayNames[(int)(day.Day % 7)].PadRight(3),
                    JsNumber.ToJsString(day.LeasedOffices).PadLeft(7),
                    JsNumber.ToJsString(day.Population).PadLeft(11),
                    JsNumber.ToJsString(day.StairTrips).PadLeft(12),
                    JsNumber.ToJsString(day.ElevatorTrips).PadLeft(15),
                    ("$" + EnUs(day.RentIncome)).PadLeft(12),
                    JsNumber.ToJsString(day.Stars).PadLeft(6)));
            }
            return string.Join("\n", lines);
        }

        private static string DescribeEvent(EngineEvent engineEvent)
        {
            switch (engineEvent)
            {
                case StarsChangedEvent stars:
                    return "starsChanged to " + JsNumber.ToJsString(stars.Stars);
                case DecisionOpenedEvent opened:
                    return "decisionOpened " + opened.Kind + ", deadline " + JsNumber.ToJsString(opened.DeadlineStep);
                case DecisionClosedEvent closed:
                    return "decisionClosed " + closed.Choice;
                case DisasterEvent disaster:
                    return "disaster " + disaster.Kind + ", " + disaster.Cells.Count + " ruined spans";
                case NewsEvent news:
                    return news.Params.Level == null ? news.Key : news.Key + " on level " + JsNumber.ToJsString(news.Params.Level.Value);
                default:
                    return engineEvent.Type;
            }
        }

        /// <summary>One line per rating change, decision, disaster and notice, with its step.</summary>
        public static string FormatSliceEvents(IReadOnlyList<EngineEvent> events) =>
            string.Join("\n", events.Select(engineEvent => JsNumber.ToJsString(engineEvent.Step).PadLeft(7) + "  " + DescribeEvent(engineEvent)));
    }
}

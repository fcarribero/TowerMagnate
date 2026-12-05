using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using static TowerMagnate.Engine.Tests.ProgressionLayout;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class ProgressionOptions
    {
        public ProgressionOptions(double seed, int maxDays)
        {
            Seed = seed;
            MaxDays = maxDays;
        }

        public double Seed { get; }

        /// <summary>Stop after this many game days if Torre has not come.</summary>
        public int MaxDays { get; }

        /// <summary>Called at the end of every game day.</summary>
        public Action<int, TowerState>? OnDay { get; set; }
    }

    /// <summary>Counted visits to fast food, restaurants and shops in one day, by who made them.</summary>
    internal sealed class VisitSplit
    {
        public double Resident { get; set; }
        public double OfficeWorker { get; set; }
        public double HotelGuest { get; set; }
        public double OutsideCustomer { get; set; }

        public VisitSplit Copy() => (VisitSplit)MemberwiseClone();

        public void Add(string source)
        {
            switch (source)
            {
                case "resident": Resident += 1; break;
                case "office-worker": OfficeWorker += 1; break;
                case "hotel-guest": HotelGuest += 1; break;
                case "outside-customer": OutsideCustomer += 1; break;
                default: throw new InvalidOperationException("Unknown visit source " + source);
            }
        }
    }

    internal sealed class StarDay
    {
        public double Stars { get; set; }
        public int Day { get; set; }
        public double Population { get; set; }
        public double Money { get; set; }

        /// <summary>The previous day's visits by source, which is what the venue population counts.</summary>
        public VisitSplit Visits { get; set; } = new VisitSplit();
    }

    internal sealed class DaySample
    {
        public int Day { get; set; }
        public double Stars { get; set; }
        public double Population { get; set; }
        public double Money { get; set; }
        public double Offices { get; set; }
        public double LeasedOffices { get; set; }
        public double Venues { get; set; }
        public double Cars { get; set; }
    }

    internal sealed class ProgressionRun
    {
        public double Seed { get; set; }
        public List<StarDay> StarDays { get; set; } = new List<StarDay>();
        public List<DaySample> Samples { get; set; } = new List<DaySample>();
        public JsRecord<double> FailedCommands { get; set; } = new JsRecord<double>();
        public TowerState State { get; set; } = null!;
    }

    internal sealed class BotAction
    {
        public List<Command> Commands { get; } = new List<Command>();
        public double Cost { get; set; }
    }

    internal sealed class SupportPlanner
    {
        private readonly Dictionary<double, List<(double X0, double X1)>> _planned = new Dictionary<double, List<(double, double)>>();
        private readonly TowerState _state;

        public SupportPlanner(TowerState state)
        {
            _state = state;
        }

        private bool HasStructure(double level, double x)
        {
            if (Grid.StructureAt(_state.Grid, level, x) != null) return true;
            return _planned.TryGetValue(level, out var spans) && spans.Any(span => x >= span.X0 && x <= span.X1);
        }

        private void Plan(double level, double x0, double x1)
        {
            if (!_planned.TryGetValue(level, out var spans))
            {
                spans = new List<(double, double)>();
                _planned[level] = spans;
            }
            spans.Add((x0, x1));
        }

        /// <summary>Commands that give level `level` structure on x0..x1, with what holds it up, bottom first.</summary>
        public void StructureFor(double level, double x0, double x1, BotAction action)
        {
            double missing0 = -1;
            double missing1 = -1;
            for (var x = x0; x <= x1; x++)
            {
                if (HasStructure(level, x)) continue;
                if (missing0 < 0) missing0 = x;
                missing1 = x;
            }
            if (missing0 < 0) return;
            if (level == 1)
            {
                LobbyFor(missing0, missing1, action);
                return;
            }
            var below = level > 0 ? Levels.LevelBelow(level) : Levels.LevelAbove(level);
            if (below != null) StructureFor(below.Value, missing0, missing1, action);
            action.Commands.Add(new BuildFloorCommand { Level = level, X0 = missing0, X1 = missing1 });
            action.Cost += 500 * (missing1 - missing0 + 1);
            Plan(level, missing0, missing1);
        }

        /// <summary>The main lobby grows as one run, so it reaches the missing columns from its nearest edge.</summary>
        private void LobbyFor(double x0, double x1, BotAction action)
        {
            var lobby0 = double.PositiveInfinity;
            var lobby1 = double.NegativeInfinity;
            if (_state.Grid.Levels.TryGetValue("1", out var row))
            {
                foreach (var span in row.Structure)
                {
                    lobby0 = Math.Min(lobby0, span.X0);
                    lobby1 = Math.Max(lobby1, span.X1);
                }
            }
            var from = x0;
            var to = x1;
            if (!double.IsInfinity(lobby0))
            {
                if (to < lobby0) to = lobby0 - 1;
                if (from > lobby1) from = lobby1 + 1;
            }
            action.Commands.Add(new BuildLobbyCommand { Level = 1, X0 = from, X1 = to, Height = 1 });
            action.Cost += 5_000 * (to - from + 1);
            Plan(1, from, to);
        }
    }

    /// <summary>Port of testing/progression-bot.ts.</summary>
    internal sealed class ProgressionBot
    {
        /// <summary>The bot looks at the tower and acts every 10 game minutes.</summary>
        public const double TickSteps = 10 * Calendar.StepsPerMinute;
        /// <summary>Money the bot keeps back from growth, for upkeep and events, on top of a week of upkeep.</summary>
        private const double GrowthReserveBase = 100_000;
        /// <summary>Leased offices that keep one more fast food busy at lunch.</summary>
        private const double OfficesPerFastFood = 10;
        /// <summary>Hotel rooms one housekeeping unit is planned for.</summary>
        private const double RoomsPerHousekeeping = 24;
        /// <summary>Money the bot keeps back from star requirements and transport.</summary>
        private const double NeedReserve = 50_000;
        /// <summary>Zone load (people and visits a day) one local car is planned for.</summary>
        private const double LoadPerLocalCar = 150;
        /// <summary>Load above zone 0 one express car is planned for.</summary>
        private const double LoadPerExpressCar = 450;
        private const double MaxCars = 8;
        private const double MaxLocalShafts = 4;
        /// <summary>Expected medical visits a leased office makes per weekday, and visits planned per center.</summary>
        private const double MedicalVisitsPerOffice = 0.6;
        private const double MedicalVisitsPerCenter = 70;
        private const double MaxMedicalCenters = 10;
        /// <summary>Parking spaces kept free above the number of holders.</summary>
        private const double ParkingMargin = 8;
        private const double VenueLoad = 35;

        /// <summary>
        /// Condos sell within days for nearly twice their price, and a fast food next to busy offices counts
        /// its 35 to 50 customers a day in population, so a careful player builds both first.
        /// </summary>
        private static bool IsPreferred(string type) => type == "condo" || type == "fast-food";

        // The trace case drives these four, as the deleted TypeScript trace generator did: State, CommandCount, Decide, CountFailures.
        internal TowerState State;
        internal int CommandCount;
        public JsRecord<double> FailedCommands { get; } = new JsRecord<double>();
        /// <summary>The highest zone the bot has opened; growth goes zone by zone.</summary>
        private int _openZone;
        /// <summary>Commands that failed, by their JSON; the bot stops trying one after a few failures.</summary>
        private readonly Dictionary<string, int> _failures = new Dictionary<string, int>(StringComparer.Ordinal);

        public ProgressionBot(double seed)
        {
            State = TowerMagnate.Engine.State.CreateTower(seed);
        }

        public TowerState Tower => State;

        /// <summary>Plays one tick: decides at its start, then runs the engine.</summary>
        public void PlayTick()
        {
            var commands = Decide();
            var queued = commands.Select(command => new QueuedCommand { Id = "b" + (++CommandCount), Command = command }).ToList();
            var outcome = Step.Run(State, queued, (int)TickSteps);
            State = outcome.State;
            CountFailures(outcome.Results, queued);
        }

        private static string Json(Command command) => JsonConvert.SerializeObject(command, Serialization.Settings);

        internal void CountFailures(IReadOnlyList<CommandResult> results, IReadOnlyList<QueuedCommand> queued)
        {
            var commands = new Dictionary<string, Command>(StringComparer.Ordinal);
            foreach (var entry in queued) commands[entry.Id] = entry.Command;
            foreach (var result in results)
            {
                if (result.Ok) continue;
                commands.TryGetValue(result.Id, out var command);
                var key = (command?.Type ?? "?") + ":" + result.Error;
                FailedCommands.TryGetValue(key, out var seen);
                FailedCommands.Set(key, seen + 1);
                if (result.Error == "INSUFFICIENT_FUNDS" || command == null) continue;
                var json = Json(command);
                _failures.TryGetValue(json, out var count);
                _failures[json] = count + 1;
            }
        }

        /// <summary>False for an action with a command that keeps failing, so the bot moves on.</summary>
        private bool Usable(BotAction? action)
        {
            if (action == null) return false;
            return action.Commands.All(command => (_failures.TryGetValue(Json(command), out var count) ? count : 0) < 3);
        }

        internal List<Command> Decide()
        {
            var budget = State.Money;
            var commands = new List<Command>();
            commands.AddRange(AnswerDecisions());
            commands.AddRange(Listing.ListingCommands(State));
            bool Take(BotAction? action, double reserve)
            {
                if (action == null || action.Commands.Count == 0) return false;
                if (budget - action.Cost < reserve) return false;
                budget -= action.Cost;
                commands.AddRange(action.Commands);
                return true;
            }
            // One construction per tick keeps the support planner's view of the grid exact.
            var needs = new Func<BotAction?>[]
            {
                RuinsAction, TransportAction, SecurityAction, MedicalAction,
                ParkingAction, RecyclingAction, SubwayAction, CathedralAction,
            };
            foreach (var need in needs)
            {
                var action = need();
                if (!Usable(action)) continue;
                Take(action, NeedReserve);
                return commands;
            }
            Take(GrowthAction(), GrowthReserve());
            return commands;
        }

        /// <summary>A careful player keeps a week of upkeep in the bank.</summary>
        private double GrowthReserve() => GrowthReserveBase + WeeklyUpkeep(State);

        /// <summary>Ruins block walking, so they are cleared before anything else is built.</summary>
        private BotAction? RuinsAction()
        {
            var action = new BotAction();
            foreach (var entry in State.Grid.Levels.Entries.ToList())
            {
                var level = double.Parse(entry.Key, System.Globalization.CultureInfo.InvariantCulture);
                foreach (var span in entry.Value.Occupants)
                {
                    if (span.Occupant.Kind != "ruins") continue;
                    for (var x = span.X0; x <= span.X1; x++)
                    {
                        action.Commands.Add(new DemolishCommand { Target = new DemolishRuins { Level = level, X = x } });
                    }
                }
            }
            return action.Commands.Count > 0 ? action : null;
        }

        private List<Command> AnswerDecisions()
        {
            var commands = new List<Command>();
            foreach (var evt in State.ActiveEvents)
            {
                if (evt.Decision.Choice != null) continue;
                if (evt is BombThreat bomb)
                {
                    var pay = bomb.Ransom + NeedReserve <= State.Money;
                    commands.Add(new AnswerEventCommand { EventId = evt.Id, Choice = pay ? "pay" : "refuse" });
                }
                else
                {
                    var helicopter = State.Money >= 2_000_000;
                    commands.Add(new AnswerEventCommand { EventId = evt.Id, Choice = helicopter ? "helicopter" : "burn" });
                }
            }
            return commands;
        }

        private bool Unlocked(string type) => Balance.UnitCatalog[type].UnlockStars <= State.Stars;

        // ---- transport ----

        private List<Shaft> ZoneShafts(int zone)
        {
            var (bottom, top) = ZoneRange(zone);
            var shafts = State.Shafts.Values.Where(shaft => shaft.Type == "standard" && shaft.Bottom >= bottom && shaft.Top <= top).ToList();
            JsArray.StableSort(shafts, (a, b) => a.X.CompareTo(b.X));
            return shafts;
        }

        private List<Shaft> ExpressShafts() => State.Shafts.Values.Where(shaft => shaft.Type == "express").ToList();

        /// <summary>The highest level with units or floor in a zone that its local shafts should reach.</summary>
        private double ZoneTop(int zone)
        {
            var (bottom, top) = ZoneRange(zone);
            var highest = bottom;
            foreach (var unit in State.Units.Values)
            {
                if (unit.Level > highest && unit.Level <= top) highest = unit.Level;
            }
            if (zone == TopZone && UnitsOf(State, "cathedral").Count > 0) highest = CathedralLevel;
            return Math.Max(highest, bottom + 1);
        }

        private BotAction ShaftAction(double x, double bottom, double top, string type)
        {
            var action = new BotAction();
            var planner = new SupportPlanner(State);
            var x1 = x + (type == "express" ? 6 : 4) - 1;
            for (var level = bottom; level <= top; level = Levels.LevelAbove(level)!.Value)
            {
                planner.StructureFor(level, x, x1, action);
                if (level == top) break;
            }
            action.Commands.Add(new BuildShaftCommand { ShaftType = type, X = x, Bottom = bottom, Top = top });
            action.Cost += FirstCarShaftCost(type == "express" ? "express-elevator" : "standard-elevator");
            return action;
        }

        private BotAction ResizeAction(Shaft shaft, double bottom, double top)
        {
            var action = new BotAction();
            var planner = new SupportPlanner(State);
            var x1 = shaft.X + (shaft.Type == "express" ? 6 : 4) - 1;
            for (var level = bottom; level <= top; level = Levels.LevelAbove(level)!.Value)
            {
                planner.StructureFor(level, shaft.X, x1, action);
                if (level == top) break;
            }
            action.Commands.Add(new ResizeShaftCommand { ShaftId = shaft.Id, Bottom = bottom, Top = top });
            return action;
        }

        private BotAction? TransportAction()
        {
            var loads = ZoneLoads(State);
            for (var zone = 0; zone <= _openZone; zone++)
            {
                var action = ZoneTransport(zone, loads[zone]);
                if (action != null) return action;
            }
            return ExpressTransport(loads);
        }

        private BotAction? ZoneTransport(int zone, double load)
        {
            var (bottom, _) = ZoneRange(zone);
            if (zone > 0 && !SkyLobbyReady(zone)) return SkyLobbyAction(zone);
            var top = ZoneTop(zone);
            var shafts = ZoneShafts(zone);
            var wantedCars = Math.Max(1, Math.Ceiling(load / LoadPerLocalCar));
            var wantedShafts = Math.Min(MaxLocalShafts, Math.Max(1, Math.Ceiling(wantedCars / 6)));
            if (shafts.Count < wantedShafts)
            {
                var x = LocalShaftColumns[shafts.Count];
                if (State.Shafts.Count >= 24) return null;
                return ShaftAction(x, bottom, top, "standard");
            }
            foreach (var shaft in shafts)
            {
                if (shaft.Top < top) return ResizeAction(shaft, shaft.Bottom, top);
            }
            if (CarCount(shafts) < Math.Min(wantedCars, shafts.Count * MaxCars))
            {
                var target = shafts.Aggregate((least, shaft) => shaft.Cars.Count < least.Cars.Count ? shaft : least);
                var action = new BotAction { Cost = 80_000 };
                action.Commands.Add(new AddCarCommand { ShaftId = target.Id, HomeLevel = target.Bottom });
                return action;
            }
            return null;
        }

        private bool SkyLobbyReady(int zone)
        {
            var lobby = SkyLobbies[zone - 1];
            var expressReaches = ExpressShafts().Any(shaft => shaft.Top >= lobby);
            return expressReaches && Grid.StructureAt(State.Grid, lobby, SkyLobbyX0) == "lobby";
        }

        private BotAction? SkyLobbyAction(int zone)
        {
            var lobby = SkyLobbies[zone - 1];
            if (Grid.StructureAt(State.Grid, lobby, SkyLobbyX0) != "lobby")
            {
                var action = new BotAction();
                var planner = new SupportPlanner(State);
                var below = Levels.LevelBelow(lobby)!.Value;
                planner.StructureFor(below, SkyLobbyX0, CoreX1, action);
                action.Commands.Add(new BuildLobbyCommand { Level = lobby, X0 = SkyLobbyX0, X1 = CoreX1, Height = 1 });
                action.Cost += 5_000 * (CoreX1 - SkyLobbyX0 + 1);
                return action;
            }
            var express = ExpressShafts();
            if (express.Count == 0) return ShaftAction(ExpressShaftColumns[0], 1, lobby, "express");
            foreach (var shaft in express)
            {
                if (shaft.Top < lobby) return ResizeAction(shaft, shaft.Bottom, lobby);
            }
            return null;
        }

        private BotAction? ExpressTransport(double[] loads)
        {
            var express = ExpressShafts();
            if (express.Count == 0) return null;
            double upper = 0;
            for (var index = 1; index < loads.Length; index++) upper += loads[index];
            var wantedCars = Math.Max(1, Math.Ceiling(upper / LoadPerExpressCar));
            if (express.Count < 2 && wantedCars > 4)
            {
                var top = express.Max(shaft => shaft.Top);
                return ShaftAction(ExpressShaftColumns[1], 1, top, "express");
            }
            if (CarCount(express) >= Math.Min(wantedCars, express.Count * MaxCars)) return null;
            var target = express.Aggregate((least, shaft) => shaft.Cars.Count < least.Cars.Count ? shaft : least);
            var action = new BotAction { Cost = 150_000 };
            action.Commands.Add(new AddCarCommand { ShaftId = target.Id, HomeLevel = 1 });
            return action;
        }

        // ---- star requirements ----

        private BotAction? ServiceAction(string type, double wanted)
        {
            if (!Unlocked(type)) return null;
            if (UnitsOf(State, type).Count >= wanted) return null;
            foreach (var slot in ServiceSlots(type))
            {
                if (slot.Level > 1 && ZoneOf(slot.Level) > _openZone) continue;
                if (!SlotIsFree(State, slot)) continue;
                var action = PlaceAction(State, slot);
                if (Usable(action)) return action;
            }
            return null;
        }

        /// <summary>True once population is close enough to the next rating to prepare its requirements.</summary>
        private bool NearNextRating(double share)
        {
            if (State.Stars >= 5) return false;
            var threshold = Balance.StarPopulationThresholds[JsNumber.ToJsString(State.Stars)];
            return Population.PopulationOf(State).Total >= threshold * share;
        }

        private BotAction? SecurityAction()
        {
            if (State.Stars == 2 && !NearNextRating(0.7)) return null;
            return ServiceAction("security", State.Stars >= 4 ? 2 : 1);
        }

        private BotAction? MedicalAction()
        {
            if (State.Stars < 3) return null;
            if (State.Stars == 3 && !NearNextRating(0.6)) return null;
            var leased = UnitsOf(State, "office").Count(unit => unit.Lease != null);
            var visits = leased * MedicalVisitsPerOffice;
            var wanted = Math.Min(MaxMedicalCenters, Math.Max(1, Math.Ceiling(visits / MedicalVisitsPerCenter)));
            return ServiceAction("medical-center", wanted);
        }

        private BotAction? ParkingAction()
        {
            if (State.Stars < 3 || !NearNextRating(0.6)) return null;
            var holders = State.Parking.Spaces.Count;
            var spaces = UnitsOf(State, "parking-space").Count;
            if (spaces >= holders + ParkingMargin) return null;
            var ramps = UnitsOf(State, "parking-ramp");
            foreach (var level in ParkingLevels)
            {
                if (!ramps.Any(ramp => ramp.Level == level))
                {
                    return PlaceAction(State, new Slot("parking-ramp", ParkingRampX, level));
                }
                var onLevel = UnitsOf(State, "parking-space").Count(unit => unit.Level == level);
                var x = ParkingRampX + WidthOf("parking-ramp") + 4 * onLevel;
                if (x + 3 <= TowerX1) return PlaceAction(State, new Slot("parking-space", x, level));
            }
            return null;
        }

        private BotAction? RecyclingAction()
        {
            if (State.Stars < 3 || State.Stars >= 5) return null;
            var population = Population.PopulationOf(State).Total;
            var threshold = Balance.StarPopulationThresholds[JsNumber.ToJsString(State.Stars)];
            if (population < threshold * 0.8) return null;
            var wanted = Math.Ceiling(Math.Max(population, threshold) * 1.1 / Balance.RecyclingPeoplePerCenter);
            var built = UnitsOf(State, "recycling-center").Count;
            if (built >= wanted) return null;
            var x = SubwayX + built * WidthOf("recycling-center");
            return PlaceAction(State, new Slot("recycling-center", x, RecyclingLevel));
        }

        private BotAction? SubwayAction()
        {
            if (State.Stars != 4 || UnitsOf(State, "subway-station").Count > 0) return null;
            return PlaceAction(State, new Slot("subway-station", SubwayX, SubwayLevel));
        }

        private BotAction? CathedralAction()
        {
            if (State.Stars != 5 || UnitsOf(State, "cathedral").Count > 0) return null;
            _openZone = TopZone;
            if (!SkyLobbyReady(TopZone)) return null;
            var action = new BotAction();
            var planner = new SupportPlanner(State);
            var cathedralX1 = CathedralX + WidthOf("cathedral") - 1;
            planner.StructureFor(Levels.CathedralBottomLevel, CoreX0, cathedralX1, action);
            action.Commands.Add(new BuildUnitCommand { UnitType = "cathedral", X = CathedralX, Level = Levels.CathedralBottomLevel });
            action.Cost += UnitCost("cathedral");
            return action;
        }

        // ---- growth ----

        private BotAction? GrowthAction()
        {
            for (var zone = 0; zone <= _openZone; zone++)
            {
                var action = ZoneGrowth(zone);
                if (action != null) return action;
            }
            var nextZone = _openZone + 1;
            var zoneIsFull = _openZone == 0 || ZoneGrowth(_openZone) == null;
            if (nextZone < ZoneCount && zoneIsFull && Unlocked("express-elevator"))
            {
                _openZone = nextZone;
                return ZoneGrowth(nextZone);
            }
            return null;
        }

        /// <summary>A careful player only adds venues and rooms that their customers and maids can keep up with.</summary>
        private bool Wanted(string type)
        {
            if (!Unlocked(type)) return false;
            double Count(string unitType) => UnitsOf(State, unitType).Count;
            switch (type)
            {
                case "fast-food":
                    {
                        var leased = UnitsOf(State, "office").Count(unit => unit.Lease != null);
                        return Count("fast-food") < 1 + Math.Floor(leased / OfficesPerFastFood);
                    }
                case "single-room":
                case "double-room":
                case "suite":
                    {
                        var rooms = Count("single-room") + Count("double-room") + Count("suite");
                        return rooms < Count("housekeeping") * RoomsPerHousekeeping;
                    }
                default:
                    return true;
            }
        }

        private BotAction? ZoneGrowth(int zone)
        {
            if (zone > 0 && !SkyLobbyReady(zone)) return null;
            var slots = GrowthSlots(zone);
            var preferred = slots.Where(slot => IsPreferred(slot.Type)).ToList();
            return FirstBuildable(preferred, true) ?? FirstBuildable(slots, false);
        }

        /// <summary>
        /// The first slot the bot wants and can place. With `onlyCheap`, slots that need more than half
        /// their price again in lobby and floor underneath are passed over.
        /// </summary>
        private BotAction? FirstBuildable(IReadOnlyList<Slot> slots, bool onlyCheap)
        {
            foreach (var slot in slots)
            {
                if (!Wanted(slot.Type)) continue;
                var ruins = SlotHasRuins(State, slot);
                if (ruins.Count > 0)
                {
                    var demolish = new BotAction();
                    foreach (var (level, x) in ruins)
                    {
                        demolish.Commands.Add(new DemolishCommand { Target = new DemolishRuins { Level = level, X = x } });
                    }
                    return demolish;
                }
                if (!SlotIsFree(State, slot)) continue;
                var action = PlaceAction(State, slot);
                if (onlyCheap && action.Cost > UnitCost(slot.Type) * 1.5) continue;
                if (Usable(action)) return action;
            }
            return null;
        }

        // ---- helpers ----

        private static List<Unit> UnitsOf(TowerState state, string type) => state.Units.Values.Where(unit => unit.Type == type).ToList();

        private static double WidthOf(string type) => Balance.UnitCatalog[type].Width;

        /// <summary>Levels a slot touches. Stairs draw one floor tall but land on the level above.</summary>
        private static double HeightOf(string type)
        {
            if (type == "stairs") return 2;
            return Balance.UnitCatalog[type].Height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
        }

        private static double UnitCost(string type) => Balance.UnitCatalog[type].Cost is PerUnitCost cost ? cost.Amount : 0;

        private static double FirstCarShaftCost(string type) =>
            Balance.UnitCatalog[type].Cost is ShaftCost cost ? cost.ShaftAmount + cost.PerCarAmount : 0;

        private static double TopLevelOf(double level, double floors)
        {
            var top = level;
            for (var count = 1; count < floors; count++) top = Levels.LevelAbove(top)!.Value;
            return top;
        }

        /// <summary>The level whose structure holds a unit up: below it above ground, above it in a basement.</summary>
        private static double? SupportLevel(double bottom, double top)
        {
            if (bottom == 1) return null;
            if (bottom > 0) return Levels.LevelBelow(bottom);
            return Levels.LevelAbove(top);
        }

        private static bool SlotIsFree(TowerState state, Slot slot)
        {
            var top = TopLevelOf(slot.Level, HeightOf(slot.Type));
            var x1 = slot.X + WidthOf(slot.Type) - 1;
            for (var level = slot.Level; ; level = Levels.LevelAbove(level)!.Value)
            {
                if (Grid.OverlappingOccupants(state.Grid, level, slot.X, x1).Count > 0) return false;
                if (level == top) return true;
            }
        }

        private static List<(double Level, double X)> SlotHasRuins(TowerState state, Slot slot)
        {
            var top = TopLevelOf(slot.Level, HeightOf(slot.Type));
            var x1 = slot.X + WidthOf(slot.Type) - 1;
            var cells = new List<(double, double)>();
            for (var level = slot.Level; ; level = Levels.LevelAbove(level)!.Value)
            {
                foreach (var span in Grid.OverlappingOccupants(state.Grid, level, slot.X, x1))
                {
                    if (span.Occupant.Kind != "ruins") continue;
                    for (var x = Math.Max(span.X0, slot.X); x <= Math.Min(span.X1, x1); x++) cells.Add((level, x));
                }
                if (level == top) return cells;
            }
        }

        private static BotAction PlaceAction(TowerState state, Slot slot)
        {
            var action = new BotAction();
            var top = TopLevelOf(slot.Level, HeightOf(slot.Type));
            var support = SupportLevel(slot.Level, top);
            var x1 = slot.X + WidthOf(slot.Type) - 1;
            var planner = new SupportPlanner(state);
            if (support != null) planner.StructureFor(support.Value, slot.X, x1, action);
            if (slot.Level > 1) WalkwayFor(planner, slot.Level, slot.X, x1, action);
            if (slot.Type == "stairs") planner.StructureFor(top, slot.X, x1, action);
            if (slot.Type == "stairs" || slot.Type == "escalator")
            {
                action.Commands.Add(new BuildTransportCommand { TransportType = slot.Type, X = slot.X, Level = slot.Level });
            }
            else
            {
                action.Commands.Add(new BuildUnitCommand { UnitType = slot.Type, X = slot.X, Level = slot.Level });
            }
            var missingFloor = Grid.CellsWithoutStructure(state.Grid, slot.Level, slot.X, x1);
            action.Cost += UnitCost(slot.Type) + 500 * missingFloor;
            return action;
        }

        /// <summary>Floor from the transport core to the unit's door, so people can walk there.</summary>
        private static void WalkwayFor(SupportPlanner planner, double level, double x0, double x1, BotAction action)
        {
            if (x0 > WalkwayRightX0) planner.StructureFor(level, WalkwayRightX0, x0 - 1, action);
            else if (x1 < WalkwayLeftX1) planner.StructureFor(level, x1 + 1, WalkwayLeftX1, action);
        }

        /// <summary>People and daily visits a unit brings to its zone's elevators.</summary>
        private static double LoadOf(Unit unit)
        {
            switch (unit.Type)
            {
                case "office": return unit.Lease != null ? 6 : 0;
                case "condo": return unit.Sale != null ? 3 : 0;
                case "single-room": return 1;
                case "double-room":
                case "suite": return 2;
                case "fast-food":
                case "restaurant":
                case "retail-shop": return VenueLoad;
                default: return 0;
            }
        }

        private static double[] ZoneLoads(TowerState state)
        {
            var loads = new double[ZoneCount];
            foreach (var unit in state.Units.Values)
            {
                if (unit.Level < 1) continue;
                var zone = ZoneOf(unit.Level);
                loads[zone] += LoadOf(unit);
            }
            return loads;
        }

        private static string ShaftUnit(string shaftType)
        {
            switch (shaftType)
            {
                case "standard": return "standard-elevator";
                case "service": return "service-elevator";
                case "express": return "express-elevator";
                default: throw new InvalidOperationException("Unknown shaft type " + shaftType);
            }
        }

        /// <summary>What next Monday's upkeep would charge for the tower as it stands.</summary>
        private static double WeeklyUpkeep(TowerState state)
        {
            double total = 0;
            foreach (var unit in state.Units.Values) total += UpkeepOf(unit.Type, state.Stars);
            foreach (var shaft in state.Shafts.Values) total += shaft.Cars.Count * UpkeepOf(ShaftUnit(shaft.Type), state.Stars);
            return total;
        }

        private static double UpkeepOf(string type, double stars)
        {
            double amount = 0;
            foreach (var step in Balance.WeeklyUpkeep[type].AmountByStars)
            {
                if (stars >= step.MinStars) amount = step.Amount;
            }
            return amount;
        }

        internal static double CarCount(IEnumerable<Shaft> shafts)
        {
            double sum = 0;
            foreach (var shaft in shafts) sum += shaft.Cars.Count;
            return sum;
        }

        // ---- run ----

        internal static DaySample SampleOf(int day, TowerState state)
        {
            var offices = UnitsOf(state, "office");
            return new DaySample
            {
                Day = day,
                Stars = state.Stars,
                Population = Population.PopulationOf(state).Total,
                Money = state.Money,
                Offices = offices.Count,
                LeasedOffices = offices.Count(unit => unit.Lease != null),
                Venues = state.Units.Values.Count(unit => unit.Venue != null),
                Cars = CarCount(state.Shafts.Values),
            };
        }

        private static bool IsPopulationVenue(string type) => type == "fast-food" || type == "restaurant" || type == "retail-shop";

        /// <summary>Plays the bot from an empty tower until the Torre rank or `maxDays`.</summary>
        public static ProgressionRun RunProgression(ProgressionOptions options)
        {
            var bot = new ProgressionBot(options.Seed);
            var starDays = new List<StarDay>();
            var samples = new List<DaySample>();
            var stars = bot.Tower.Stars;
            var today = new VisitSplit();
            var yesterday = new VisitSplit();
            Venues.ObserveVenueVisits((source, type) =>
            {
                if (IsPopulationVenue(type)) today.Add(source);
            });
            try
            {
                for (var day = 0; day < options.MaxDays; day++)
                {
                    yesterday = today;
                    today = new VisitSplit();
                    for (var tick = 0; tick < Clock.StepsPerDay / TickSteps; tick++)
                    {
                        bot.PlayTick();
                        var state = bot.Tower;
                        if (state.Stars != stars)
                        {
                            stars = state.Stars;
                            starDays.Add(new StarDay
                            {
                                Stars = stars,
                                Day = day,
                                Population = Population.PopulationOf(state).Total,
                                Money = state.Money,
                                Visits = yesterday.Copy(),
                            });
                        }
                    }
                    samples.Add(SampleOf(day, bot.Tower));
                    options.OnDay?.Invoke(day, bot.Tower);
                    if (stars == 6) break;
                }
            }
            finally
            {
                Venues.ObserveVenueVisits(null);
            }
            return new ProgressionRun
            {
                Seed = options.Seed,
                StarDays = starDays,
                Samples = samples,
                FailedCommands = bot.FailedCommands,
                State = bot.Tower,
            };
        }
    }
}

using System;
using System.Collections.Generic;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using EngineClock = TowerMagnate.Engine.Clock;
using EnginePeople = TowerMagnate.Engine.People;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Ports of packages/host/src/views/inspect.ts: inspectUnit (with inspectSite), inspectPerson,
    /// inspectShaft and inspectLobby. Each fills a view in place and returns false when the target is
    /// not in the tower (the web's status "gone"). Simulation thread only: they read the live state.
    /// The type's own fields of a unit come from UnitDetailsBuilder.
    /// </summary>
    public static class InspectionBuilders
    {
        /// <summary>Commercial venues the tower runs itself, not for rent; their window shows their own finances.</summary>
        static readonly HashSet<string> EarningTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "fast-food",
            "restaurant",
            "cinema",
            "party-hall",
            "parking-space",
            "viewpoint",
            "data-center",
        };

        /// <summary>snapshot.ts REASON_OF_CATEGORY: where each ledger category shows up in the finance reasons.</summary>
        static readonly Dictionary<string, (string Income, string Expense)> ReasonOfCategory =
            new Dictionary<string, (string Income, string Expense)>(StringComparer.Ordinal)
            {
                ["rent"] = ("rent", "rent"),
                ["hotel"] = ("hotel", "hotel"),
                ["condoSales"] = ("sale", "sale"),
                ["venues"] = ("dailyPayout", "dailyPayout"),
                ["events"] = ("treasure", "ransom"),
                ["construction"] = ("refund", "construction"),
                ["upkeep"] = ("upkeep", "upkeep"),
                ["condoBuybacks"] = ("condoBuyback", "condoBuyback"),
                ["films"] = ("film", "film"),
                ["parking"] = ("parking", "parking"),
            };

        static readonly double StepsPerWeek = EngineClock.StepsPerDay * Calendar.DaysPerWeek;

        /// <summary>inspectUnit: a unit, else a construction site with that id; false when neither exists.</summary>
        public static bool FillUnit(TowerState state, string unitId, UnitInspection view)
        {
            if (!state.Units.TryGetValue(unitId, out var unit) || unit == null) return FillSite(state, unitId, view);
            view.Id = unit.Id;
            view.Name = unit.Name;
            view.Type = unit.Type;
            view.Level = (int)unit.Level;
            view.From = (int)unit.X;
            view.To = (int)(unit.X + Balance.UnitCatalog[unit.Type].Width - 1);
            view.IsSite = false;
            view.HasDetails = UnitDetailsBuilder.Fill(state, unit, view.Details);
            FillUpgrades(unit, view.Upgrades);
            PeopleInside(state, unit, view.Inside);
            PersonKinds(state, view);
            view.HasFinances = EarningTypes.Contains(unit.Type);
            if (view.HasFinances) FillFinances(state, unit, view.Finances);
            return true;
        }

        /// <summary>inspectSite: a unit still being built shows its place and that it is under construction.</summary>
        static bool FillSite(TowerState state, string siteId, UnitInspection view)
        {
            if (!state.Sites.TryGetValue(siteId, out var site) || site == null) return false;
            view.Id = site.Id;
            view.Name = null;
            view.Type = site.Type;
            view.Level = (int)site.Level;
            view.From = (int)site.X;
            view.To = (int)(site.X + Balance.UnitCatalog[site.Type].Width - 1);
            view.IsSite = true;
            view.HasDetails = true;
            UnitDetailsBuilder.FillSite(state, site, view.Details);
            view.Upgrades.Clear();
            view.Inside.Clear();
            view.PersonKinds.Clear();
            view.HasFinances = false;
            return true;
        }

        /// <summary>upgradeViews: every upgrade of the unit's type with its level and what the next level costs.</summary>
        static void FillUpgrades(Unit unit, List<UpgradeView> upgrades)
        {
            upgrades.Clear();
            foreach (var definition in Balance.UpgradesOf(unit.Type))
            {
                double level = 0;
                if (unit.Upgrades != null && unit.Upgrades.TryGetValue(definition.Id, out var bought)) level = bought;
                upgrades.Add(new UpgradeView
                {
                    Id = definition.Id,
                    Level = (int)level,
                    MaxLevel = (int)definition.MaxLevel,
                    NextPrice = level < definition.MaxLevel ? Balance.UpgradePrice(unit.Type, level) : (double?)null,
                });
            }
        }

        /// <summary>The kind of everyone the unit's people blocks list, looked up by id (a binary search each).</summary>
        static void PersonKinds(TowerState state, UnitInspection view)
        {
            var kinds = view.PersonKinds;
            kinds.Clear();
            if (!view.HasDetails) return;
            var details = view.Details;
            AddKinds(state, details.Residents, kinds);
            AddKinds(state, details.Tenants, kinds);
            AddKinds(state, details.Workers, kinds);
            AddKinds(state, details.Customers, kinds);
            AddKinds(state, details.Officers, kinds);
            if (details.Holder != null) AddKind(state, details.Holder, kinds);
        }

        static void AddKinds(TowerState state, List<string> ids, Dictionary<string, string> kinds)
        {
            for (var index = 0; index < ids.Count; index++) AddKind(state, ids[index], kinds);
        }

        static void AddKind(TowerState state, string id, Dictionary<string, string> kinds)
        {
            var pool = state.People;
            var number = EnginePeople.ParsePersonId(id);
            var slot = number == null ? -1 : EnginePeople.SlotOfPerson(pool, number.Value);
            if (slot < 0) return;
            var kind = (int)pool.Kind[slot];
            if (kind >= 0 && kind < TowerMagnate.Engine.Shared.People.PersonKinds.Length) kinds[id] = TowerMagnate.Engine.Shared.People.PersonKinds[kind];
        }

        /// <summary>peopleInside: the people standing still inside the unit now, whoever they are. One pass over the pool.</summary>
        static void PeopleInside(TowerState state, Unit unit, List<string> inside)
        {
            inside.Clear();
            var pool = state.People;
            var last = unit.X + Balance.UnitCatalog[unit.Type].Width - 1;
            var count = (int)EnginePeople.PeopleCount(pool);
            for (var slot = 0; slot < count; slot++)
            {
                var column = pool.Column[slot];
                if (pool.Level[slot] != unit.Level || column < unit.X || column > last) continue;
                if (Trek.IsOnTrek(pool, slot) || OutsideTower.IsOutsideTower(pool, slot)) continue;
                inside.Add(EnginePeople.PersonEntityId(pool.Id[slot]));
            }
        }

        /// <summary>financesOf and weekSummary: a unit's own week totals; every parking space shows the totals of all spaces.</summary>
        static void FillFinances(TowerState state, Unit unit, UnitFinances finances)
        {
            JsRecord<CategoryTotals>? current;
            JsRecord<CategoryTotals>? previous;
            string? only = null;
            if (unit.Type == "parking-space")
            {
                current = state.Ledger.CurrentWeek;
                previous = state.Ledger.PreviousWeek;
                only = "parking";
            }
            else
            {
                current = unit.Money?.CurrentWeek;
                previous = unit.Money?.PreviousWeek;
            }
            var weekStart = state.Step - state.Step % StepsPerWeek;
            FillWeek(finances.ThisWeek, weekStart, current, only);
            finances.HasLastWeek = weekStart != 0;
            if (finances.HasLastWeek) FillWeek(finances.LastWeek, weekStart - StepsPerWeek, previous, only);
        }

        /// <summary>snapshot.ts financeWeek: only the reasons that moved money. `only` limits the categories read.</summary>
        static void FillWeek(FinanceWeekView week, double weekStartStep, JsRecord<CategoryTotals>? totals, string? only)
        {
            week.WeekStartStep = weekStartStep;
            week.Income.Clear();
            week.Expenses.Clear();
            if (totals == null) return;
            foreach (var category in LedgerCategories.All)
            {
                if (only != null && category != only) continue;
                if (!totals.TryGetValue(category, out var entry) || entry == null) continue;
                var reasons = ReasonOfCategory[category];
                if (entry.Income != 0)
                {
                    week.Income.TryGetValue(reasons.Income, out var income);
                    week.Income[reasons.Income] = income + entry.Income;
                }
                if (entry.Expense != 0)
                {
                    week.Expenses.TryGetValue(reasons.Expense, out var expense);
                    week.Expenses[reasons.Expense] = expense + entry.Expense;
                }
            }
        }

        /// <summary>inspectLobby: the lobby's place and its upgrades.</summary>
        public static bool FillLobby(TowerState state, string lobbyId, LobbyInspection view)
        {
            var lobby = Lobbies.FindLobby(state.Grid, lobbyId);
            if (lobby == null) return false;
            var levels = Lobbies.LobbyUpgradesOf(state, lobby);
            var cells = Lobbies.LobbyCells(lobby);
            view.Id = lobby.Id;
            view.Level = (int)lobby.Level;
            view.Height = (int)lobby.Height;
            view.From = (int)lobby.X0;
            view.To = (int)lobby.X1;
            view.Upgrades.Clear();
            foreach (var definition in Balance.UpgradesOf("lobby"))
            {
                levels.TryGetValue(definition.Id, out var level);
                view.Upgrades.Add(new UpgradeView
                {
                    Id = definition.Id,
                    Level = (int)level,
                    MaxLevel = (int)definition.MaxLevel,
                    NextPrice = level < definition.MaxLevel ? Balance.LobbyUpgradePrice(cells, level) : (double?)null,
                });
            }
            return true;
        }

        /// <summary>inspectShaft: the shaft's span, stops, cars and schedule, copied out of the state.</summary>
        public static bool FillShaft(TowerState state, string shaftId, ShaftInspection view)
        {
            if (!state.Shafts.TryGetValue(shaftId, out var shaft) || shaft == null) return false;
            view.Id = shaft.Id;
            view.Type = shaft.Type;
            view.Bottom = (int)shaft.Bottom;
            view.Top = (int)shaft.Top;
            view.Stops.Clear();
            foreach (var stop in shaft.Stops) view.Stops.Add((int)stop);
            view.Cars.Clear();
            for (var index = 0; index < shaft.Cars.Count; index++)
            {
                var car = shaft.Cars[index];
                view.Cars.Add(new CarInspection { Index = index, HomeLevel = (int)car.HomeLevel, Load = car.Riders.Count });
            }
            CopyBands(shaft.Schedule.Weekday, view.Weekday);
            CopyBands(shaft.Schedule.Weekend, view.Weekend);
            view.Enabled = shaft.Disabled != true;
            return true;
        }

        static void CopyBands(List<ShaftBand> bands, List<ScheduleBand> target)
        {
            target.Clear();
            foreach (var band in bands)
            {
                target.Add(new ScheduleBand { Mode = band.Mode, DwellSeconds = band.DwellSeconds, ResponseDistance = band.ResponseDistance });
            }
        }

        static readonly string[] StressLevels = { "normal", "stressed", "veryStressed" };

        /// <summary>inspectPerson: who the person is, what they do now, their stress and their trip.</summary>
        public static bool FillPerson(TowerState state, string personId, PersonInspection view)
        {
            var pool = state.People;
            var number = EnginePeople.ParsePersonId(personId);
            var slot = number == null ? -1 : EnginePeople.SlotOfPerson(pool, number.Value);
            if (slot < 0) return false;
            var person = EnginePeople.PersonAt(pool, slot);
            var phase = Trek.TrekPhaseAt(pool, slot);
            view.Id = person.Id;
            view.Name = person.Name;
            view.PersonKind = person.Kind;
            view.State = PersonState(state, slot, phase);
            view.HasDestination = phase != "idle";
            if (view.HasDestination) FillDestination(state, slot, view);
            view.StressScore = StressScore.Score(person.Stress);
            view.Stress = StressLevels[PeopleViews.StressLevel(person.Stress)];
            view.StressCauses.Clear();
            foreach (var cause in TripLedger.StressCausesOf(pool, slot).Entries)
            {
                view.StressCauses[cause.Key] = JsMath.Round(cause.Value / Calendar.StepsPerMinute * 10) / 10;
            }
            view.HomeUnitId = person.HomeUnit;
            view.ParkedIn = state.Parking.Spaces.TryGetValue(JsNumber.ToJsString(pool.Id[slot]), out var space)
                ? "u" + JsNumber.ToJsString(space)
                : null;
            view.SinceStep = StayStartOf(state, person.HomeUnit);
            view.TripsToday = TripsToday(state, pool.Id[slot]);
            view.Path.Clear();
            var path = Trek.PlannedPath(state, slot);
            if (path.Count > 1)
            {
                var count = Math.Min(path.Count, PersonInspection.MaxPathCells);
                for (var index = 0; index < count; index++) view.Path.Add(((int)path[index].Column, (int)path[index].Level));
            }
            return true;
        }

        static string PersonState(TowerState state, int slot, string phase)
        {
            if (OutsideTower.IsOutsideTower(state.People, slot)) return "outside";
            if (phase == "noRoute") return "noRoute";
            var level = (int)state.People.Level[slot];
            var column = (int)state.People.Column[slot];
            return PeopleViews.ModeOfPhase(phase, PeopleViews.StandsStill(state, slot, level, column));
        }

        /// <summary>destinationOf: the unit the person's trip ends in, or the exit when it ends anywhere else.</summary>
        static void FillDestination(TowerState state, int slot, PersonInspection view)
        {
            var pool = state.People;
            var level = slot < pool.TrekLevel.Count ? pool.TrekLevel[slot] : 0;
            var column = slot < pool.TrekColumn.Count ? pool.TrekColumn[slot] : 0;
            if (Grid.OccupantAt(state.Grid, level, column) is UnitOccupant occupant)
            {
                view.DestinationKind = "unit";
                view.DestinationUnitId = occupant.Id;
                view.DestinationLevel = (int)level;
                return;
            }
            view.DestinationKind = "exit";
            view.DestinationUnitId = null;
            view.DestinationLevel = 0;
        }

        /// <summary>stayStartOf: the condo sale or the hotel check-in; a lease gives none.</summary>
        static double? StayStartOf(TowerState state, string? homeUnit)
        {
            if (homeUnit == null || !state.Units.TryGetValue(homeUnit, out var unit) || unit == null) return null;
            return unit.Sale?.AnchorStep ?? unit.Hotel?.CheckInStep;
        }

        /// <summary>Trips of the person that ended since today's 00:00, from the trip ledger's end steps.</summary>
        static int TripsToday(TowerState state, double person)
        {
            if (!state.TripLedger.TryGetValue(JsNumber.ToJsString(person), out var entries) || entries == null) return 0;
            var dayStart = Math.Floor(state.Step / EngineClock.StepsPerDay) * EngineClock.StepsPerDay;
            var count = 0;
            for (var index = 0; index < entries.Count; index += 2)
            {
                if (entries[index] >= dayStart) count++;
            }
            return count;
        }
    }
}

using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The four questions of demolishPlan.ts.</summary>
    public enum ConfirmKind
    {
        /// <summary>A condo with owners cannot be demolished; the offer is to buy it back at its appraisal (the spec's demolishSoldCondo).</summary>
        BuyCondo,
        /// <summary>A build price of 500.000 or more, a shaft, or several swept units.</summary>
        Expensive,
        /// <summary>Rented units: a week of rent as indemnity, or let the contracts run out.</summary>
        Rented,
        /// <summary>The last car of a shaft, which goes only with the whole shaft.</summary>
        LastCar,
    }

    /// <summary>What the Topadora removes along a level by dragging.</summary>
    public enum RunKind
    {
        None,
        Floor,
        Lobby,
        Ruins,
    }

    /// <summary>A demolition that needs a yes first (Confirmation of demolishPlan.ts).</summary>
    public sealed class Confirmation
    {
        public Confirmation(ConfirmKind kind, string unitType, double price, int units = 0, bool shaft = false, double indemnity = 0,
            IReadOnlyList<string>? unlistIds = null)
        {
            Kind = kind;
            UnitType = unitType;
            Price = price;
            Units = units;
            Shaft = shaft;
            Indemnity = indemnity;
            UnlistIds = unlistIds ?? Array.Empty<string>();
        }

        public ConfirmKind Kind { get; }
        /// <summary>The catalog type the dialog names ("cinema", "standard-elevator").</summary>
        public string UnitType { get; }
        /// <summary>The build price, the summed build prices of several units, or the buyback price.</summary>
        public double Price { get; }
        /// <summary>How many units a run or a sweep removes or buys; 0 for one thing (the web leaves `units` out).</summary>
        public int Units { get; }
        /// <summary>The target is an elevator shaft.</summary>
        public bool Shaft { get; }
        /// <summary>Rented units only: one week of rent summed over the leases.</summary>
        public double Indemnity { get; }
        /// <summary>Rented units only: the leased units still listed, which "No renovar el contrato" unlists.</summary>
        public IReadOnlyList<string> UnlistIds { get; }
    }

    /// <summary>The confirm dialog of a confirmation, as DemolishConfirm.tsx picks it.</summary>
    public static class ConfirmDialogs
    {
        public const string BuyBackCondo = "buyBackCondo";
        public const string BuyBackCondos = "buyBackCondos";
        public const string DemolishExpensive = "demolishExpensive";
        public const string DemolishShaft = "demolishShaft";
        public const string DemolishUnits = "demolishUnits";
        public const string DemolishRented = "demolishRented";
        public const string DemolishRentedUnits = "demolishRentedUnits";
        public const string DemolishLastCar = "demolishLastCar";

        /// <summary>Every id DialogId can return; each has dialog.&lt;id&gt;.title and body in es.json.</summary>
        public static IReadOnlyList<string> AllIds { get; } = new[]
        {
            BuyBackCondo, BuyBackCondos, DemolishExpensive, DemolishShaft, DemolishUnits, DemolishRented, DemolishRentedUnits, DemolishLastCar,
        };

        /// <summary>
        /// The dialog for a confirmation: several units take the plural dialogs, a shaft its own (the
        /// web asks with demolishExpensive; es.json has demolishShaft, which names the shaft).
        /// </summary>
        public static string DialogId(Confirmation confirmation)
        {
            if (confirmation == null) throw new ArgumentNullException(nameof(confirmation));
            switch (confirmation.Kind)
            {
                case ConfirmKind.BuyCondo: return confirmation.Units > 0 ? BuyBackCondos : BuyBackCondo;
                case ConfirmKind.Rented: return confirmation.Units > 0 ? DemolishRentedUnits : DemolishRented;
                case ConfirmKind.LastCar: return DemolishLastCar;
                default:
                    if (confirmation.Units > 0) return DemolishUnits;
                    return confirmation.Shaft ? DemolishShaft : DemolishExpensive;
            }
        }
    }

    /// <summary>
    /// What the Topadora must know of a unit that the layout does not carry: the weekly rent locked in
    /// its lease and the price a buyback of a condo pays (today's appraisal, else the asking price).
    /// DemolishInput calls it on the main thread, which must not read the engine: an implementation
    /// answers from what the simulation thread read (UnitDealsQuery, through IUnitDealsSource). Without one no unit counts as rented and
    /// a buyback offers 0, which the engine refuses.
    /// </summary>
    public interface IUnitDeals
    {
        bool TryLeaseRent(string unitId, out double weeklyRent);
        double BuyBackPrice(string unitId);
    }

    /// <summary>
    /// Where DemolishInput gets the deals of the units a release is about to ask about. The answer may
    /// come later (SimHost.Ask on the simulation thread), and the question waits for it. ready runs at
    /// most once, on the main thread; a load that fails never calls it and the release does nothing.
    /// </summary>
    public interface IUnitDealsSource
    {
        void Load(IReadOnlyList<string> unitIds, Action<IUnitDeals?> ready);
    }

    /// <summary>A source that answers at once from deals already at hand (tests, or no host).</summary>
    public sealed class ImmediateDeals : IUnitDealsSource
    {
        readonly IUnitDeals? deals;

        public ImmediateDeals(IUnitDeals? deals)
        {
            this.deals = deals;
        }

        public void Load(IReadOnlyList<string> unitIds, Action<IUnitDeals?> ready) => ready(deals);
    }

    /// <summary>A unit or construction site of the layout, as the demolish rules read it.</summary>
    public struct UnitRef
    {
        public string Id;
        public string Type;
        public CellRect Footprint;
        /// <summary>UnitVisual.Occupied: for a condo, it has owners.</summary>
        public bool Occupied;
        public bool Listed;
        public bool IsSite;

        public static UnitRef Of(in UnitVisual unit) => new UnitRef
        {
            Id = unit.Id,
            Type = unit.Type,
            Footprint = new CellRect(unit.X, unit.Level, unit.Width, unit.Height),
            Occupied = unit.Occupied,
            Listed = unit.Listed,
        };

        public static UnitRef Of(in SiteVisual site) => new UnitRef
        {
            Id = site.Id,
            Type = site.Type,
            Footprint = new CellRect(site.X, site.Level, site.Width, site.Height),
            Listed = true,
            IsSite = true,
        };

        /// <summary>A condo with owners: the engine refuses to demolish it until it is bought back.</summary>
        public bool OwnedCondo => !IsSite && Type == "condo" && Occupied;
    }

    /// <summary>What the Topadora would remove under the pointer (DemolishPick of demolishPlan.ts), without its command.</summary>
    public struct DemolishPick
    {
        /// <summary>None, Car (remove one car), Unit, Ruins, Transport, Shaft, Lobby or Floor.</summary>
        public PickKind Kind;
        /// <summary>The unit, transport or shaft id; the shaft's for a car.</summary>
        public string Id;
        public int CarIndex;
        /// <summary>The cell picked.</summary>
        public int X;
        public int Level;
        /// <summary>The outline: a car's level of its shaft, the whole shaft for a last car.</summary>
        public CellRect Footprint;
        /// <summary>Floor, lobby and ruins are removed as a run: dragging along the level extends it.</summary>
        public RunKind Run;
        /// <summary>The catalog type of a unit, transport or shaft.</summary>
        public string? UnitType;
        /// <summary>A unit pick: the unit as the rules read it.</summary>
        public UnitRef Unit;
    }

    /// <summary>
    /// Port of the web's demolishPlan.ts: what the Topadora picks, the command that removes it, and the
    /// question asked first. The picks follow PickOrder; the questions:
    /// a condo with owners is bought back instead (always asked); a rented unit asks about the
    /// indemnity with a "keep contract" choice; a shaft and anything with a build price of 500.000 or
    /// more ask for a yes; the last car of a shaft becomes the whole shaft behind its own question.
    /// </summary>
    public static class DemolishPlan
    {
        public const double ConfirmPrice = 500_000;

        public static DemolishPick Pick(CellPoint at, RenderFrame frame, double renderStep)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            var layout = frame.Layout;
            if (layout == null) return default(DemolishPick);
            return PickOf(PickOrder.Pick(at, false, layout, frame, renderStep), layout, frame);
        }

        /// <summary>A Topadora pick of PickOrder, with the last car of a shaft turned into the shaft.</summary>
        public static DemolishPick PickOf(in PickResult picked, LayoutSnapshot layout, RenderFrame frame)
        {
            var pick = new DemolishPick
            {
                Kind = picked.Kind,
                Id = picked.Id ?? "",
                CarIndex = picked.CarIndex,
                X = picked.X,
                Level = picked.Level,
                Footprint = picked.Footprint,
                UnitType = picked.UnitType,
            };
            switch (picked.Kind)
            {
                case PickKind.Floor: pick.Run = RunKind.Floor; break;
                case PickKind.Lobby: pick.Run = RunKind.Lobby; break;
                case PickKind.Ruins: pick.Run = RunKind.Ruins; break;
                case PickKind.Unit:
                    pick.Unit = picked.IsSite ? UnitRef.Of(layout.Sites[picked.Index]) : UnitRef.Of(layout.Units[picked.Index]);
                    break;
                case PickKind.Car:
                    if (CarsOf(pick.Id, frame) <= 1)
                    {
                        // A shaft keeps at least one car: a click on its last car picks the whole shaft.
                        pick.Kind = PickKind.Shaft;
                        pick.CarIndex = -1;
                        var shafts = layout.Shafts;
                        for (var i = 0; i < shafts.Length; i++)
                        {
                            if (shafts[i].Id == picked.Id) pick.Footprint = PickOrder.ShaftFootprint(shafts[i]);
                        }
                        pick.Run = RunKind.None;
                        return pick;
                    }
                    break;
            }
            return pick;
        }

        /// <summary>A car pick that became its shaft: true for a Shaft pick made from a car.</summary>
        public static bool IsLastCar(in DemolishPick pick) => pick.Kind == PickKind.Shaft && pick.CarIndex < 0;

        static int CarsOf(string shaftId, RenderFrame frame)
        {
            var number = PeopleViews.EntityNumber(shaftId, 's');
            if (number < 0) return 0;
            var key = (uint)number;
            var count = 0;
            var cars = frame.Cars;
            for (var i = 0; i < Math.Min(frame.CarCount, cars.Length); i++)
            {
                if (cars[i].carKey / 16u == key) count++;
            }
            return count;
        }

        /// <summary>The command that removes a pick; a condo with owners is bought back instead.</summary>
        public static Command CommandOf(in DemolishPick pick, LayoutSnapshot layout, IUnitDeals? deals)
        {
            switch (pick.Kind)
            {
                case PickKind.Car: return new RemoveCarCommand { ShaftId = pick.Id, CarIndex = pick.CarIndex };
                case PickKind.Unit:
                    if (pick.Unit.OwnedCondo) return BuyBack(pick.Unit, deals);
                    return UnitDemolition(pick.Id);
                case PickKind.Transport: return new DemolishCommand { Target = new DemolishTransport { Id = pick.Id } };
                case PickKind.Shaft: return new DemolishCommand { Target = new DemolishShaft { Id = pick.Id } };
                case PickKind.Ruins: return ClearRuins(pick.Level, pick.X);
                case PickKind.Lobby: return DemolishRun(RunKind.Lobby, pick.Level, pick.X, pick.X);
                case PickKind.Floor: return DemolishRun(RunKind.Floor, pick.Level, pick.X, pick.X);
                default: throw new ArgumentException("Nothing is picked", nameof(pick));
            }
        }

        /// <summary>The question a single pick asks before its command goes, or null when it goes at once.</summary>
        public static Confirmation? ConfirmationOf(in DemolishPick pick, LayoutSnapshot layout, IUnitDeals? deals)
        {
            switch (pick.Kind)
            {
                case PickKind.Unit:
                    if (pick.Unit.OwnedCondo) return new Confirmation(ConfirmKind.BuyCondo, pick.Unit.Type, BuyBackPriceOf(pick.Unit, deals));
                    return RentedConfirmation(pick.Unit, deals) ?? ExpensiveConfirmation(pick.Unit.Type);
                case PickKind.Shaft:
                    var unitType = pick.UnitType ?? "";
                    return new Confirmation(IsLastCar(pick) ? ConfirmKind.LastCar : ConfirmKind.Expensive, unitType, BuildPlan.BuildPrice(unitType), shaft: true);
                default:
                    return null;
            }
        }

        static Confirmation? ExpensiveConfirmation(string unitType)
        {
            var price = BuildPlan.BuildPrice(unitType);
            return price >= ConfirmPrice ? new Confirmation(ConfirmKind.Expensive, unitType, price) : null;
        }

        /// <summary>
        /// What removing one swept unit asks: a lease asks about the indemnity, and a build price of
        /// 500.000 or more asks for a yes, as the spec lists. The web's singleUnitConfirmation asks only
        /// about a lease; the spec wins here.
        /// </summary>
        public static Confirmation? SingleUnitConfirmation(in UnitRef unit, IUnitDeals? deals) =>
            RentedConfirmation(unit, deals) ?? ExpensiveConfirmation(unit.Type);

        static Confirmation? RentedConfirmation(in UnitRef unit, IUnitDeals? deals)
        {
            if (unit.IsSite || deals == null || !deals.TryLeaseRent(unit.Id, out var rent)) return null;
            return new Confirmation(ConfirmKind.Rented, unit.Type, BuildPlan.BuildPrice(unit.Type), indemnity: rent,
                unlistIds: unit.Listed ? new[] { unit.Id } : Array.Empty<string>());
        }

        /// <summary>What a floor run asks: nothing over walls only, else confirmationForUnits of the units in the span.</summary>
        public static Confirmation? FloorRunConfirmation(LayoutSnapshot layout, IUnitDeals? deals, int level, int columnA, int columnB)
        {
            var inSpan = new List<UnitRef>();
            UnitsInSpan(layout, level, columnA, columnB, inSpan);
            return ConfirmationForUnits(inSpan, deals);
        }

        /// <summary>Rented units ask about the indemnity, a large total asks for a yes, else null.</summary>
        static Confirmation? ConfirmationForUnits(IReadOnlyList<UnitRef> units, IUnitDeals? deals)
        {
            if (units.Count == 0) return null;
            double total = 0;
            double indemnity = 0;
            string? rentedType = null;
            List<string>? unlist = null;
            foreach (var unit in units)
            {
                total += BuildPlan.BuildPrice(unit.Type);
                if (unit.IsSite || deals == null || !deals.TryLeaseRent(unit.Id, out var rent)) continue;
                rentedType ??= unit.Type;
                indemnity += rent;
                unlist ??= new List<string>();
                if (unit.Listed) unlist.Add(unit.Id);
            }
            if (rentedType != null)
            {
                return new Confirmation(ConfirmKind.Rented, rentedType, total, units.Count, indemnity: indemnity, unlistIds: unlist);
            }
            return total >= ConfirmPrice ? new Confirmation(ConfirmKind.Expensive, units[0].Type, total, units.Count) : null;
        }

        /// <summary>What removing several swept units asks: always a yes (unitsConfirmation).</summary>
        public static Confirmation? UnitsConfirmation(IReadOnlyList<UnitRef> units, IUnitDeals? deals)
        {
            if (units.Count == 0) return null;
            var confirmation = ConfirmationForUnits(units, deals);
            if (confirmation != null) return confirmation;
            double total = 0;
            foreach (var unit in units) total += BuildPlan.BuildPrice(unit.Type);
            return new Confirmation(ConfirmKind.Expensive, units[0].Type, total, units.Count);
        }

        /// <summary>
        /// Buying back condos with owners, which must happen before they can be demolished: one command
        /// per condo with its price, and one question with the summed prices (buyBackPlan).
        /// </summary>
        public static Confirmation? BuyBackPlan(IReadOnlyList<UnitRef> condos, IUnitDeals? deals, List<Command> commands)
        {
            if (condos.Count == 0) return null;
            double total = 0;
            foreach (var condo in condos)
            {
                var command = BuyBack(condo, deals);
                commands.Add(command);
                total += command.Price;
            }
            return new Confirmation(ConfirmKind.BuyCondo, "condo", total, condos.Count > 1 ? condos.Count : 0);
        }

        static BuyBackCondoCommand BuyBack(in UnitRef unit, IUnitDeals? deals) =>
            // The command carries the price shown in the question; the engine refuses it if the
            // appraisal has changed by the time the player says yes.
            new BuyBackCondoCommand { UnitId = unit.Id, Price = BuyBackPriceOf(unit, deals) };

        static double BuyBackPriceOf(in UnitRef unit, IUnitDeals? deals) => deals?.BuyBackPrice(unit.Id) ?? 0;

        /// <summary>The commands behind "No renovar el contrato": the contracts end at their term and are not offered again.</summary>
        public static List<Command> UnlistCommands(Confirmation confirmation)
        {
            var commands = new List<Command>();
            foreach (var id in confirmation.UnlistIds) commands.Add(new SetListedCommand { UnitId = id, Listed = false });
            return commands;
        }

        /// <summary>The units and sites a floor run over one level would demolish (the engine removes them and leaves the walls), into `into` after clearing it.</summary>
        public static void UnitsInSpan(LayoutSnapshot layout, int level, int columnA, int columnB, List<UnitRef> into)
        {
            into.Clear();
            var x0 = Math.Min(columnA, columnB);
            var x1 = Math.Max(columnA, columnB);
            foreach (var unit in layout.Units)
            {
                var item = UnitRef.Of(unit);
                if (Intersects(item.Footprint, level, x0, x1)) into.Add(item);
            }
            foreach (var site in layout.Sites)
            {
                var item = UnitRef.Of(site);
                if (Intersects(item.Footprint, level, x0, x1)) into.Add(item);
            }
        }

        static bool Intersects(in CellRect footprint, int level, int x0, int x1)
        {
            var bottom = WorldMap.LevelIndex(footprint.Level);
            var row = WorldMap.LevelIndex(level);
            return row >= bottom && row < bottom + footprint.Floors && footprint.X <= x1 && footprint.X + footprint.Width > x0;
        }

        /// <summary>The unit or site covering a cell, for a sweep: stairs, escalators, shafts and cars are not looked at.</summary>
        public static bool TryUnitAt(LayoutSnapshot layout, int column, int level, out UnitRef unit)
        {
            if (PickOrder.TryUnitAt(layout, column, level, out var picked))
            {
                unit = picked.IsSite ? UnitRef.Of(layout.Sites[picked.Index]) : UnitRef.Of(layout.Units[picked.Index]);
                return true;
            }
            unit = default(UnitRef);
            return false;
        }

        /// <summary>The unit or site with an id, if the layout still has it.</summary>
        public static bool TryFindUnit(LayoutSnapshot layout, string id, out UnitRef unit)
        {
            var units = layout.Units;
            for (var i = 0; i < units.Length; i++)
            {
                if (units[i].Id != id) continue;
                unit = UnitRef.Of(units[i]);
                return true;
            }
            var sites = layout.Sites;
            for (var i = 0; i < sites.Length; i++)
            {
                if (sites[i].Id != id) continue;
                unit = UnitRef.Of(sites[i]);
                return true;
            }
            unit = default(UnitRef);
            return false;
        }

        /// <summary>
        /// What a run between two columns of one level sends, into `into` after clearing it: floor and
        /// lobby go as one command; ruins are cleared one cell at a time, so each ruined cell gets its own.
        /// </summary>
        public static void RunCommands(RunKind kind, int level, StructureRow? row, int columnA, int columnB, List<Command> into)
        {
            into.Clear();
            if (kind != RunKind.Ruins)
            {
                into.Add(DemolishRun(kind, level, columnA, columnB));
                return;
            }
            var cells = row?.Cells;
            if (cells == null) return;
            for (var x = Math.Max(0, Math.Min(columnA, columnB)); x <= Math.Max(columnA, columnB) && x < cells.Length; x++)
            {
                if (cells[x] == 'r') into.Add(ClearRuins(level, x));
            }
        }

        /// <summary>One outcome for a batch: the first refusal, or the sum of what was charged and paid back.</summary>
        public static CommandResult Combine(IReadOnlyList<CommandResult> results)
        {
            double cost = 0;
            double refund = 0;
            var id = "";
            double step = 0;
            foreach (var result in results)
            {
                if (!result.Ok) return result;
                cost += result.Cost ?? 0;
                refund += result.Refund ?? 0;
                id = result.Id;
                step = result.Step;
            }
            return CommandResult.Accepted(id, step, cost, refund);
        }

        public static Command DemolishRun(RunKind kind, int level, int columnA, int columnB)
        {
            var x0 = Math.Min(columnA, columnB);
            var x1 = Math.Max(columnA, columnB);
            DemolishTarget target = kind == RunKind.Lobby
                ? new DemolishLobby { Level = level, X0 = x0, X1 = x1 }
                : (DemolishTarget)new DemolishFloor { Level = level, X0 = x0, X1 = x1 };
            return new DemolishCommand { Target = target };
        }

        /// <summary>The cells a floor or lobby drag would remove.</summary>
        public static CellRect RunFootprint(int level, int columnA, int columnB)
        {
            var x0 = Math.Min(columnA, columnB);
            return new CellRect(x0, level, Math.Max(columnA, columnB) - x0 + 1, 1);
        }

        static Command UnitDemolition(string id) => new DemolishCommand { Target = new DemolishUnit { Id = id } };

        public static Command UnitDemolitionOf(string id) => UnitDemolition(id);

        static Command ClearRuins(int level, int x) => new DemolishCommand { Target = new DemolishRuins { Level = level, X = x } };
    }
}

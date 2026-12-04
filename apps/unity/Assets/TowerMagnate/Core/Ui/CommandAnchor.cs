using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Where a command's floating amount rises from: the top center of what it builds or removes, as
    /// the spec places the amounts. Builds read the command; demolitions, buybacks and resizes read
    /// the layout, so their anchor is taken before the command goes out, while the thing still exists.
    /// </summary>
    public static class CommandAnchor
    {
        /// <summary>The cells a command builds or removes; false for a command with no place, or a target the layout does not have.</summary>
        public static bool TryFootprint(Command command, LayoutSnapshot? layout, out CellRect footprint)
        {
            footprint = default;
            switch (command)
            {
                case BuildFloorCommand floor:
                    footprint = Run((int)floor.Level, (int)floor.X0, (int)floor.X1, 1);
                    return true;
                case BuildLobbyCommand lobby:
                    footprint = Run((int)lobby.Level, (int)lobby.X0, (int)lobby.X1, Math.Max(1, (int)lobby.Height));
                    return true;
                case BuildUnitCommand unit:
                    footprint = new CellRect((int)unit.X, (int)unit.Level, BuildPlan.WidthOf(unit.UnitType), BuildPlan.FloorsOf(unit.UnitType));
                    return true;
                case BuildTransportCommand transport:
                    footprint = new CellRect((int)transport.X, (int)transport.Level, BuildPlan.WidthOf(transport.TransportType), BuildPlan.FloorsOf(transport.TransportType));
                    return true;
                case BuildShaftCommand shaft:
                    var type = Array.IndexOf(Units.ShaftTypes, shaft.ShaftType);
                    if (type < 0) return false;
                    footprint = Span((int)shaft.X, BuildPlan.ShaftWidth(type), (int)shaft.Bottom, (int)shaft.Top);
                    return true;
                case ResizeShaftCommand resize:
                    if (!TryShaft(layout, resize.ShaftId, out var resized)) return false;
                    footprint = Span(resized.X, BuildPlan.ShaftWidth(resized.Type), (int)resize.Bottom, (int)resize.Top);
                    return true;
                case RemoveCarCommand car:
                    if (!TryShaft(layout, car.ShaftId, out var withCar)) return false;
                    footprint = PickOrder.ShaftFootprint(withCar);
                    return true;
                case BuyBackCondoCommand buyBack:
                    return TryUnit(layout, buyBack.UnitId, out footprint);
                case DemolishCommand demolish:
                    return TryTarget(demolish.Target, layout, out footprint);
                default:
                    return false;
            }
        }

        /// <summary>The top center of a footprint on the tower front, in world units.</summary>
        public static Vec3 TopCenter(CellRect footprint) =>
            new Vec3(footprint.X + footprint.Width / 2f, WorldMap.FloorYOfIndex(WorldMap.LevelIndex(footprint.Level) + footprint.Floors), 0f);

        /// <summary>The anchor of a command, or null when it has no place.</summary>
        public static Vec3? Of(Command command, LayoutSnapshot? layout) =>
            TryFootprint(command, layout, out var footprint) ? TopCenter(footprint) : (Vec3?)null;

        static bool TryTarget(DemolishTarget target, LayoutSnapshot? layout, out CellRect footprint)
        {
            footprint = default;
            switch (target)
            {
                case DemolishFloor floor:
                    footprint = Run((int)floor.Level, (int)floor.X0, (int)floor.X1, 1);
                    return true;
                case DemolishLobby lobby:
                    footprint = Run((int)lobby.Level, (int)lobby.X0, (int)lobby.X1, 1);
                    return true;
                case DemolishRuins ruins:
                    footprint = new CellRect((int)ruins.X, (int)ruins.Level, 1, 1);
                    return true;
                case DemolishUnit unit:
                    return TryUnit(layout, unit.Id, out footprint);
                case DemolishShaft shaft:
                    if (!TryShaft(layout, shaft.Id, out var visual)) return false;
                    footprint = PickOrder.ShaftFootprint(visual);
                    return true;
                case DemolishTransport transport:
                    if (layout == null) return false;
                    foreach (var item in layout.Transports)
                    {
                        if (item.Id != transport.Id) continue;
                        var type = item.Type == 0 ? "stairs" : "escalator";
                        footprint = new CellRect(item.X, item.Level, BuildPlan.WidthOf(type), BuildPlan.FloorsOf(type));
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        static bool TryUnit(LayoutSnapshot? layout, string id, out CellRect footprint)
        {
            footprint = default;
            if (layout == null || !DemolishPlan.TryFindUnit(layout, id, out var unit)) return false;
            footprint = unit.Footprint;
            return true;
        }

        static bool TryShaft(LayoutSnapshot? layout, string id, out ShaftVisual shaft)
        {
            shaft = default;
            if (layout == null) return false;
            foreach (var item in layout.Shafts)
            {
                if (item.Id != id) continue;
                shaft = item;
                return true;
            }
            return false;
        }

        static CellRect Run(int level, int x0, int x1, int floors) => new CellRect(Math.Min(x0, x1), level, Math.Abs(x1 - x0) + 1, floors);

        static CellRect Span(int x, int width, int bottom, int top)
        {
            var low = Math.Min(WorldMap.LevelIndex(bottom), WorldMap.LevelIndex(top));
            var high = Math.Max(WorldMap.LevelIndex(bottom), WorldMap.LevelIndex(top));
            return new CellRect(x, WorldMap.LevelOfIndex(low), width, high - low + 1);
        }
    }
}

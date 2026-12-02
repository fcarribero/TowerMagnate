using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of unit-connections.ts. The TS sets of unit ids are lists of distinct ids in the order the
    /// TS set would hold them.
    /// </summary>
    public static class UnitConnections
    {
        /// <summary>A built unit or a construction site: both show the sign when no route reaches them.</summary>
        private readonly struct Placed
        {
            public Placed(string id, string type, double level, double x)
            {
                Id = id;
                Type = type;
                Level = level;
                X = x;
            }

            public string Id { get; }
            public string Type { get; }
            public double Level { get; }
            public double X { get; }
        }

        /// <summary>Maids appear at their unit's door, so a housekeeping unit needs no route from the street.</summary>
        private static bool IsVisitedFromOutside(Placed unit)
        {
            var capacity = Balance.UnitCatalog[unit.Type].Capacity;
            return capacity != null && capacity.Role != "passengers-per-car" && capacity.Role != "maids";
        }

        /// <summary>Units only workers use are reached by the worker routes, service shafts included.</summary>
        private static string RouteClassOf(Placed unit)
        {
            var role = Balance.UnitCatalog[unit.Type].Capacity?.Role;
            return role == "builders" || role == "cleaners" || role == "guards" ? UserClasses.Worker : UserClasses.Other;
        }

        private static void AddDistinct(List<string> ids, HashSet<string> seen, string id)
        {
            if (seen.Add(id)) ids.Add(id);
        }

        private static List<string> UnitsWithoutRoute(TowerState state)
        {
            var visited = new List<Placed>();
            foreach (var unit in state.Units.Values)
            {
                var placed = new Placed(unit.Id, unit.Type, unit.Level, unit.X);
                if (IsVisitedFromOutside(placed)) visited.Add(placed);
            }
            foreach (var site in state.Sites.Values)
            {
                var placed = new Placed(site.Id, site.Type, site.Level, site.X);
                if (IsVisitedFromOutside(placed)) visited.Add(placed);
            }
            var missing = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var entrance = OfficeRoutine.EntrancePlace(state, false);
            if (entrance == null)
            {
                foreach (var unit in visited) AddDistinct(missing, seen, unit.Id);
                return missing;
            }

            var graph = new TransportGraph(state);
            var planner = new TripPlanner(graph);
            var street = new RoutePoint(entrance.Value.Level, entrance.Value.Column);
            var reachableByRun = new Dictionary<double, bool>();
            foreach (var unit in visited)
            {
                var door = OfficeRoutine.UnitPlace(unit.Level, unit.X, unit.Type);
                var from = new RoutePoint(door.Level, door.Column);
                var run = graph.RunAtCell(from.Level, from.X);
                if (run == null)
                {
                    AddDistinct(missing, seen, unit.Id);
                    continue;
                }
                var userClass = RouteClassOf(unit);
                var key = run.Id * 2 + (userClass == UserClasses.Worker ? 1 : 0);
                if (!reachableByRun.TryGetValue(key, out var reachable))
                {
                    reachable = planner.Plan(state, new RouteRequest { From = from, To = street, UserClass = userClass }) != null;
                    reachableByRun[key] = reachable;
                }
                if (!reachable) AddDistinct(missing, seen, unit.Id);
            }
            return missing;
        }

        /// <summary>Ramps with no ramp chain up to S1, and spaces that reach no connected ramp.</summary>
        private static List<string> ParkingWithoutAccess(TowerState state)
        {
            var connected = new HashSet<string>(StringComparer.Ordinal);
            foreach (var unit in Parking.ConnectedRamps(state)) connected.Add(unit.Id);
            foreach (var unit in Parking.ConnectedSpaces(state)) connected.Add(unit.Id);
            var missing = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type != "parking-space" && unit.Type != "parking-ramp") continue;
                if (!connected.Contains(unit.Id)) AddDistinct(missing, seen, unit.Id);
            }
            return missing;
        }

        /// <summary>
        /// Units drawn as disconnected: a unit people visit with no route between its door and the street,
        /// a parking ramp with no ramp chain up to S1 and a parking space that reaches no connected ramp. It
        /// builds a transport graph, so callers keep the result until the layout changes.
        /// </summary>
        public static IReadOnlyList<string> DisconnectedUnits(TowerState state)
        {
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in UnitsWithoutRoute(state)) AddDistinct(ids, seen, id);
            foreach (var id in ParkingWithoutAccess(state)) AddDistinct(ids, seen, id);
            return ids;
        }
    }
}

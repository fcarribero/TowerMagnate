using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of outside-entrances.ts: the street and subway doors people come in and leave by.</summary>
    public static class OutsideEntrances
    {
        /// <summary>The station with the lowest unit id, or null when the tower has none.</summary>
        public static Unit? SubwayStation(TowerState state)
        {
            Unit? station = null;
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type != "subway-station") continue;
                if (station == null || Units.UnitNumber(unit.Id) < Units.UnitNumber(station.Id)) station = unit;
            }
            return station;
        }

        public static CustomerEntrance StreetEntrance(TowerState state) => CustomerEntrance.Street(Rng.Chance(state.Rng, 0.5));

        /// <summary>People spec 3: with a station, a quarter of outside trips use the subway, at a random station column.</summary>
        public static CustomerEntrance DrawEntrance(TowerState state, Unit? station)
        {
            if (station == null || !Rng.Chance(state.Rng, PeopleSchedules.SubwayEntranceChance)) return StreetEntrance(state);
            var lastColumn = station.X + Balance.UnitCatalog[station.Type].Width - 1;
            return CustomerEntrance.Subway(Rng.NextInt(state.Rng, station.X, lastColumn));
        }

        public static (double Level, double Column)? EntranceDoor(TowerState state, CustomerEntrance entrance)
        {
            if (entrance.Kind == "street") return OfficeRoutine.EntrancePlace(state, entrance.OnRight);
            var station = SubwayStation(state);
            if (station == null) return null;
            return (WalkableRuns.WalkableLevelOfUnit(station), entrance.Column);
        }

        /// <summary>Where a person who comes in by this entrance first appears: the map edge for the street, the station for the subway.</summary>
        public static (double Level, double Column)? EntranceStart(TowerState state, CustomerEntrance entrance)
        {
            if (entrance.Kind == "street")
            {
                return OfficeRoutine.EntrancePlace(state, entrance.OnRight) != null ? Street.StreetPlace(entrance.OnRight) : ((double Level, double Column)?)null;
            }
            return EntranceDoor(state, entrance);
        }

        /// <summary>The map edge a person walks out to after the street door; none for the subway, which has no street walk.</summary>
        public static double? EntranceStreetColumn(CustomerEntrance entrance) =>
            entrance.Kind == "street" ? Street.StreetColumn(entrance.OnRight) : (double?)null;
    }
}

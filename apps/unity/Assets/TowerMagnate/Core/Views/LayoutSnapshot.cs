using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The tower's structure and units as the client draws them. Never changed after it is made:
    /// the unit state tracker makes a new one with the same Version when unit state changes.
    /// </summary>
    public sealed class LayoutSnapshot
    {
        public const int LevelCount = 114;

        /// <summary>Bumped when the structure changes; units and sites can change under the same Version.</summary>
        public readonly int Version;
        /// <summary>By dense level index, 0 to 113; null where nothing is built.</summary>
        public readonly StructureRow?[] Rows;
        /// <summary>0 until the main lobby is built.</summary>
        public readonly int MainLobbyHeight;
        /// <summary>By dense level index; 0 where there is no sky lobby.</summary>
        public readonly byte[] SkyLobbyHeights;
        public readonly UnitVisual[] Units;
        public readonly SiteVisual[] Sites;
        public readonly TransportVisual[] Transports;
        public readonly ShaftVisual[] Shafts;

        /// <summary>The dev overlay checker is drawn over every unit and site (console `overlay checker`).</summary>
        public readonly bool Checker;

        /// <summary>
        /// By dense level index: the main lobby's height on level 1, a sky lobby's height on its level,
        /// 0 elsewhere. Worked out from MainLobbyHeight and SkyLobbyHeights on first read (the placement
        /// check reads it on the main thread), so building the layout costs nothing more; a snapshot
        /// made by WithUnits shares the array.
        /// </summary>
        public IReadOnlyList<int> LobbyHeights => lobbyHeights ??= BuildLobbyHeights();

        int[]? lobbyHeights;

        /// <summary>Ids of the units no route reaches, kept so the tracker needs no second transport graph.</summary>
        internal readonly HashSet<string> DisconnectedIds;

        internal LayoutSnapshot(
            int version,
            StructureRow?[] rows,
            int mainLobbyHeight,
            byte[] skyLobbyHeights,
            UnitVisual[] units,
            SiteVisual[] sites,
            TransportVisual[] transports,
            ShaftVisual[] shafts,
            HashSet<string> disconnectedIds,
            bool checker = false)
        {
            Version = version;
            Rows = rows;
            MainLobbyHeight = mainLobbyHeight;
            SkyLobbyHeights = skyLobbyHeights;
            Units = units;
            Sites = sites;
            Transports = transports;
            Shafts = shafts;
            DisconnectedIds = disconnectedIds;
            Checker = checker;
        }

        /// <summary>The same structure with new unit and site state.</summary>
        internal LayoutSnapshot WithUnits(UnitVisual[] units, SiteVisual[] sites) =>
            new LayoutSnapshot(Version, Rows, MainLobbyHeight, SkyLobbyHeights, units, sites, Transports, Shafts, DisconnectedIds, Checker)
            {
                lobbyHeights = lobbyHeights,
            };

        int[] BuildLobbyHeights()
        {
            var heights = new int[LevelCount];
            for (var index = 0; index < heights.Length && index < SkyLobbyHeights.Length; index++) heights[index] = SkyLobbyHeights[index];
            heights[WorldMap.LevelIndex(1)] = MainLobbyHeight;
            return heights;
        }
    }
}

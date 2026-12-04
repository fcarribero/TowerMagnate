using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;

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

        /// <summary>
        /// The overlay the layout was built for (SimHost.SetOverlay). Evaluación, Precios and Hotel
        /// draw the checker over every unit, site, stair and escalator; the others draw none.
        /// </summary>
        public readonly OverlayKind Overlay;

        /// <summary>
        /// By dense level index: the main lobby's height on level 1, a sky lobby's height on its level,
        /// 0 elsewhere. Made with the snapshot from MainLobbyHeight and SkyLobbyHeights (114 ints per
        /// layout build); a snapshot made by WithUnits shares the array.
        /// </summary>
        public IReadOnlyList<int> LobbyHeights => lobbyHeights;

        readonly int[] lobbyHeights;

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
            OverlayKind overlay = OverlayKind.Normal,
            int[]? lobbyHeights = null)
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
            Overlay = overlay;
            this.lobbyHeights = lobbyHeights ?? BuildLobbyHeights();
        }

        /// <summary>The same structure with new unit and site state.</summary>
        internal LayoutSnapshot WithUnits(UnitVisual[] units, SiteVisual[] sites) =>
            new LayoutSnapshot(Version, Rows, MainLobbyHeight, SkyLobbyHeights, units, sites, Transports, Shafts, DisconnectedIds, Overlay, lobbyHeights);

        int[] BuildLobbyHeights()
        {
            var heights = new int[LevelCount];
            for (var index = 0; index < heights.Length && index < SkyLobbyHeights.Length; index++) heights[index] = SkyLobbyHeights[index];
            heights[WorldMap.LevelIndex(1)] = MainLobbyHeight;
            return heights;
        }
    }
}

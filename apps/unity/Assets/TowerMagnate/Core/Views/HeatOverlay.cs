using System;
using System.Globalization;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The noise or dirt map drawn over the tower: buildHeatData of packages/host/src/views/heat-view.ts
    /// into one byte per cell, and the band and color ramp of apps/web/src/render/heatLayer.ts.
    /// Build runs on the simulation thread (it reads the state); the ramp is plain math.
    /// </summary>
    public static class HeatOverlay
    {
        public const byte Off = 0;
        public const byte Noise = 1;
        public const byte Dirt = 2;

        /// <summary>Cells of the grid: a row of WorldMap.Columns bytes per dense level index.</summary>
        public const int GridLength = LayoutSnapshot.LevelCount * WorldMap.Columns;

        /// <summary>HEAT_VIEW_MAX: the level of a cell that is drawn at full strength, by map.</summary>
        public const double NoiseMax = 20;
        public const double DirtMax = 5;

        /// <summary>Bytes a built cell can take above 0, which is kept for cells with no floor.</summary>
        const int Steps = 254;

        /// <summary>Steps of the color ramp (HEAT_BANDS).</summary>
        public const int Bands = 16;

        /// <summary>The alpha the web lays each band over the tower with (HEAT_ALPHA).</summary>
        public const float Alpha = 0.6f;

        /// <summary>
        /// Writes the map of kind into into (GridLength bytes, at levelIndex * Columns + column): 0 for a
        /// cell with no floor, 1 for floor with no heat, up to 255 at the map's max or more. Off clears it.
        /// </summary>
        public static void Build(TowerState state, byte kind, byte[] into)
        {
            if (into.Length != GridLength) throw new ArgumentException("The heat grid takes " + GridLength + " bytes", nameof(into));
            Array.Clear(into, 0, into.Length);
            if (kind != Noise && kind != Dirt) return;
            var max = kind == Noise ? NoiseMax : DirtMax;
            var rows = kind == Noise ? state.Heat?.Noise : state.Heat?.Dirt;
            foreach (var entry in state.Grid.Levels.Entries)
            {
                var grid = entry.Value;
                if (grid == null || grid.Structure.Count == 0) continue;
                var level = int.Parse(entry.Key, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                var index = WorldMap.LevelIndex(level);
                if (index < 0 || index >= LayoutSnapshot.LevelCount) continue;
                System.Collections.Generic.List<double>? heat = null;
                if (rows != null && rows.TryGetValue(entry.Key, out var found)) heat = found;
                var row = index * WorldMap.Columns;
                foreach (var span in grid.Structure)
                {
                    var last = Math.Min((int)span.X1, WorldMap.Columns - 1);
                    for (var column = Math.Max(0, (int)span.X0); column <= last; column++)
                    {
                        var value = heat != null && column < heat.Count ? heat[column] : 0;
                        if (double.IsNaN(value)) value = 0;
                        // 1 + Math.min(STEPS, Math.round(value / max * STEPS)), with JavaScript's rounding.
                        var scaled = Math.Min(Steps, Math.Floor(value / max * Steps + 0.5));
                        into[row + column] = (byte)Math.Max(0, Math.Min(255, 1 + scaled));
                    }
                }
            }
        }

        /// <summary>
        /// The band of a cell byte (bandOf): 0 for a cell with no floor, which is not drawn, then 1
        /// (green, no heat) to Bands (red, full) for bytes 1 to 255.
        /// </summary>
        public static int BandOf(int value) =>
            value <= 0 ? 0 : Math.Min(Bands, 1 + (int)Math.Floor((value - 1) / 255.0 * Bands));

        /// <summary>heatColor: green for little, yellow in the middle, red for a lot, as 0xRRGGBB; band runs from 1 to Bands.</summary>
        public static uint HeatColor(int band)
        {
            var t = (band - 1) / (double)(Bands - 1);
            if (t < 0.5)
            {
                var share = t / 0.5;
                return (Channel(0x7e, 0xf2, share) << 16) | (Channel(0xc8, 0xd3, share) << 8) | Channel(0x50, 0x6b, share);
            }
            var rest = (t - 0.5) / 0.5;
            return (Channel(0xf2, 0xb0, rest) << 16) | (Channel(0xd3, 0x35, rest) << 8) | Channel(0x6b, 0x3a, rest);
        }

        static uint Channel(int from, int to, double share) => (uint)Math.Floor(from + (to - from) * share + 0.5);
    }
}

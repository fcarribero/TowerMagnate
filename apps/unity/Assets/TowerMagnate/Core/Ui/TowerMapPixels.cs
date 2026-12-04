using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One RGBA pixel of four bytes, laid out as Unity's Color32 so a texture takes the array as is.</summary>
    public struct Color32Like : IEquatable<Color32Like>
    {
        public byte R;
        public byte G;
        public byte B;
        public byte A;

        public Color32Like(byte r, byte g, byte b, byte a = 255)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        /// <summary>An opaque color from 0xRRGGBB.</summary>
        public static Color32Like FromRgb(uint rgb) => new Color32Like((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        /// <summary>0xRRGGBB, without the alpha.</summary>
        public uint Rgb => ((uint)R << 16) | ((uint)G << 8) | B;

        public bool Equals(Color32Like other) => R == other.R && G == other.G && B == other.B && A == other.A;

        public override bool Equals(object? obj) => obj is Color32Like other && Equals(other);

        public override int GetHashCode() => (int)(Rgb | ((uint)A << 24));

        public override string ToString() => "#" + Rgb.ToString("x6") + (A == 255 ? "" : "/" + A);
    }

    /// <summary>A rectangle in map pixels.</summary>
    public struct MapRect
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        public override string ToString() => "(" + X + ", " + Y + ", " + Width + " x " + Height + ")";
    }

    /// <summary>
    /// The tower map of the Mapa de la torre window (the web's render/towerMap.ts): one map pixel per
    /// column and two per level, 375 x 228, row 0 at the top (level 104), in flat colors of ui.md
    /// 6.7. People are not drawn. Also the two conversions the window needs: the part of the map the
    /// camera shows (mapFrame) and the world point at a map pixel (mapPointToWorld).
    /// </summary>
    public static class TowerMapPixels
    {
        /// <summary>Map pixels per level.</summary>
        public const int RowHeight = 2;
        public const int Width = WorldMap.Columns;
        public const int Height = LayoutSnapshot.LevelCount * RowHeight;

        // MAP_COLORS of towerMap.ts.
        public const uint Sky = 0xa9cdee;
        public const uint Soil = 0x5a3a26;
        public const uint Floor = 0x6b5f55;
        public const uint Lobby = 0xbfb19c;
        public const uint Transport = 0x4f4e5c;
        public const uint OfficesAndHousing = 0xd6d4d0;
        public const uint Hotel = 0xe0875a;
        public const uint Commerce = 0x4f8a3e;
        public const uint Services = 0x2f4f9a;
        public const uint Cathedral = 0xf2d36b;
        public const uint Subway = 0x141218;
        /// <summary>The 1 px frame of the visible area.</summary>
        public const uint Frame = 0xf4f1e8;

        /// <summary>World y of the top of the highest level: the map's row 0.</summary>
        public const float WorldTop = (LayoutSnapshot.LevelCount - 10) * WorldMap.FloorHeight;

        /// <summary>World units per map pixel, down the map.</summary>
        const float WorldPerRow = WorldMap.FloorHeight / RowHeight;

        static readonly string[] ShaftTypes = { "standard-elevator", "service-elevator", "express-elevator" };

        /// <summary>Map y of the top pixel row of a level, by dense index (mapRowTop).</summary>
        public static int RowTop(int levelIndex) => (LayoutSnapshot.LevelCount - 1 - levelIndex) * RowHeight;

        /// <summary>unitMapColor: the map color of a unit type, by its catalog category.</summary>
        public static uint ColorOf(string type)
        {
            switch (type)
            {
                case "cathedral":
                    return Cathedral;
                case "subway-station":
                    return Subway;
                case "lobby":
                    return Lobby;
                case "floor":
                    return Floor;
            }
            if (!Balance.UnitCatalog.TryGetValue(type, out var definition)) return Floor;
            switch (definition.Category)
            {
                case "transport":
                    return Transport;
                case "offices-and-housing":
                    return OfficesAndHousing;
                case "hotel":
                    return Hotel;
                case "commerce-and-entertainment":
                    return Commerce;
                case "services":
                    return Services;
                default:
                    return Floor;
            }
        }

        /// <summary>
        /// paintTowerMap: the whole site into <paramref name="into"/> (Width x Height, row 0 at the
        /// top). Sky above ground and soil below, then the floor and lobby cells of the structure
        /// rows (what a ruin stands on, as the web's structure string has it), the units, the
        /// construction sites, the stairs and escalators, and the shafts from their bottom to their
        /// top level. Allocates nothing.
        /// </summary>
        public static void Paint(LayoutSnapshot layout, Color32Like[] into)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (into == null) throw new ArgumentNullException(nameof(into));
            if (into.Length < Width * Height) throw new ArgumentException("the map needs " + Width * Height + " pixels", nameof(into));

            var groundIndex = WorldMap.LevelIndex(1);
            for (var index = 0; index < LayoutSnapshot.LevelCount; index++)
            {
                Fill(into, index, 0, Width, index < groundIndex ? Soil : Sky);
            }
            for (var index = 0; index < layout.Rows.Length && index < LayoutSnapshot.LevelCount; index++)
            {
                var row = layout.Rows[index];
                if (row != null) PaintStructureRow(into, index, row);
            }
            foreach (var unit in layout.Units)
            {
                PaintBlock(into, unit.X, unit.Level, unit.Width, Math.Max(1, unit.Height), ColorOf(unit.Type));
            }
            foreach (var site in layout.Sites)
            {
                PaintBlock(into, site.X, site.Level, site.Width, Math.Max(1, site.Height), ColorOf(site.Type));
            }
            foreach (var transport in layout.Transports)
            {
                var type = transport.Type == 1 ? "escalator" : "stairs";
                if (!Balance.UnitCatalog.TryGetValue(type, out var definition)) continue;
                PaintBlock(into, transport.X, transport.Level, (int)definition.Width, DefaultFloors(definition), Transport);
            }
            foreach (var shaft in layout.Shafts)
            {
                // The engine's shaft runs from its bottom to its top level and level 0 does not exist,
                // so the dense indexes of the two ends bound it.
                var bottom = WorldMap.LevelIndex(shaft.Bottom);
                var top = WorldMap.LevelIndex(shaft.Top);
                var width = ElevatorPlan.ShaftTiles(shaft.Type);
                var color = ColorOf(ShaftTypes[Math.Min((int)shaft.Type, ShaftTypes.Length - 1)]);
                for (var index = bottom; index <= top; index++) Fill(into, index, shaft.X, width, color);
            }
        }

        /// <summary>
        /// mapFrame: the part of the map the tower view shows, in whole map pixels, kept inside the
        /// map. center and visible are the camera's middle point and visible size in world units.
        /// </summary>
        public static MapRect FrameOf(Vec2 center, Vec2 visible)
        {
            var left = Clamp((int)Math.Floor(center.X - visible.X / 2f), 0, Width);
            var right = Clamp((int)Math.Ceiling(center.X + visible.X / 2f), 0, Width);
            var top = Clamp((int)Math.Floor((WorldTop - (center.Y + visible.Y / 2f)) / WorldPerRow), 0, Height);
            var bottom = Clamp((int)Math.Ceiling((WorldTop - (center.Y - visible.Y / 2f)) / WorldPerRow), 0, Height);
            return new MapRect { X = left, Y = top, Width = right - left, Height = bottom - top };
        }

        /// <summary>mapPointToWorld: the world point at the middle of a map pixel, the pixel kept inside the map.</summary>
        public static Vec2 PointToWorld(float mapX, float mapY)
        {
            var column = Clamp((int)Math.Floor(mapX), 0, Width - 1);
            var row = Clamp((int)Math.Floor(mapY), 0, Height - 1);
            return new Vec2(column + 0.5f, WorldTop - (row + 0.5f) * WorldPerRow);
        }

        static void PaintStructureRow(Color32Like[] into, int index, StructureRow row)
        {
            var length = Math.Min(row.Cells.Length, Width);
            for (var column = 0; column < length; column++)
            {
                var cell = row.StructureAt(column);
                if (cell == 'f') Fill(into, index, column, 1, Floor);
                else if (cell == 'l') Fill(into, index, column, 1, Lobby);
            }
        }

        static void PaintBlock(Color32Like[] into, int x, int level, int width, int floors, uint color)
        {
            var bottomIndex = WorldMap.LevelIndex(level);
            for (var floor = 0; floor < floors; floor++) Fill(into, bottomIndex + floor, x, width, color);
        }

        /// <summary>defaultFloors: a fixed height, the first choice, or one floor.</summary>
        static int DefaultFloors(UnitDefinition definition)
        {
            switch (definition.Height)
            {
                case FixedHeight fixedHeight:
                    return (int)fixedHeight.Floors;
                case ChoiceHeight choice:
                    return choice.Floors.Count > 0 ? (int)choice.Floors[0] : 1;
                default:
                    return 1;
            }
        }

        static void Fill(Color32Like[] into, int index, int firstColumn, int width, uint rgb)
        {
            if (index < 0 || index >= LayoutSnapshot.LevelCount) return;
            var from = Math.Max(0, firstColumn);
            var to = Math.Min(Width, firstColumn + width);
            if (from >= to) return;
            var color = Color32Like.FromRgb(rgb);
            var top = RowTop(index);
            for (var y = top; y < top + RowHeight; y++)
            {
                var offset = y * Width;
                for (var x = from; x < to; x++) into[offset + x] = color;
            }
        }

        static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}

using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Port of apps/web/src/render/elevatorPlan.ts: where the static parts of a shaft go, how big a
    /// car is, where its door leaves and riders stand. Sizes are zoom 1 art pixels. Shaft types are
    /// ShaftVisual.Type codes: 0 standard, 1 service, 2 express. Structure rows are read by dense
    /// level index, as LayoutSnapshot.Rows holds them.
    /// </summary>
    public static class ElevatorPlan
    {
        public const byte Standard = 0;
        public const byte Service = 1;
        public const byte Express = 2;

        static readonly string[] TypeNames = { "standard", "service", "express" };
        static readonly string[] ShaftPrefixes = { "transport/standard-shaft/", "transport/service-shaft/", "transport/express-shaft/" };
        static readonly string[] CarSprites = { "transport/standard-car/open", "transport/service-car/open", "transport/express-car/open" };

        const int TopCapHeight = Metrics.FloorHeight;
        /// <summary>Rows of the car sprite above the car floor where people stand: the floor row of a level.</summary>
        const int CarFloorRow = Metrics.FloorHeight - Metrics.SlabHeight - 1;
        const int RiderHeight = 24;
        const int CarWall = 5;
        /// <summary>7, not ArtScale.ScalePx(5) = 8, so a car still holds 5 riders and an express car 8.</summary>
        const int RiderSpacing = 7;

        /// <summary>Door opening inside the car sprite, as the art tool draws it.</summary>
        const int DoorInset = 5;
        const int DoorTop = 6;
        const int DoorBottom = CarFloorRow;
        /// <summary>Width of a door leaf that is fully open, which the open car sprite already draws.</summary>
        const int OpenLeaf = 3;

        /// <summary>"standard", "service" or "express".</summary>
        public static string TypeName(byte type) => TypeNames[Math.Min((int)type, TypeNames.Length - 1)];

        /// <summary>The shaft type code of a type name; standard for an unknown one.</summary>
        public static byte TypeOf(string name) => (byte)Math.Max(0, Array.IndexOf(TypeNames, name));

        /// <summary>The open car sprite, which the web draws as the body of every car.</summary>
        public static string CarSprite(byte type) => CarSprites[Math.Min((int)type, CarSprites.Length - 1)];

        public static int ShaftTiles(byte type) => type == Express ? 6 : 4;

        /// <summary>Whether the structure row of `level` has something built behind every column of the shaft.</summary>
        public static bool IsBackedLevel(in ShaftVisual shaft, int level, StructureRow?[] rows)
        {
            var index = WorldMap.LevelIndex(level);
            if (index < 0 || index >= rows.Length) return false;
            var row = rows[index]?.Cells;
            if (row == null) return false;
            // row.slice(x, x + tiles).includes('.'): the slice stops at the row's end.
            var end = Math.Min(row.Length, shaft.X + ShaftTiles(shaft.Type));
            for (var column = Math.Max(0, shaft.X); column < end; column++)
            {
                if (row[column] == '.') return false;
            }
            return true;
        }

        /// <summary>A 'b' for each backed level and an 'o' for each open one, bottom to top: changes whenever the backdrop of any level of the shaft does.</summary>
        public static string BackdropKey(in ShaftVisual shaft, StructureRow?[] rows)
        {
            var bottom = WorldMap.LevelIndex(shaft.Bottom);
            var top = WorldMap.LevelIndex(shaft.Top);
            var key = new char[Math.Max(0, top - bottom + 1)];
            for (var index = bottom; index <= top; index++)
            {
                key[index - bottom] = IsBackedLevel(shaft, WorldMap.LevelOfIndex(index), rows) ? 'b' : 'o';
            }
            return new string(key);
        }

        public static int ShaftWidthPixels(byte type) => ShaftTiles(type) * Metrics.TileWidth;

        /// <summary>
        /// The static parts of a shaft: a body on every level from bottom to top (brick where no
        /// structure is built behind it, flat gray elsewhere, see-through on a stop with structure
        /// behind it), a hall door frame on each stop, the machine room above the top level and
        /// the pit below the bottom one.
        /// </summary>
        public static List<ShaftPiece> PlanShaft(in ShaftVisual shaft, StructureRow?[] rows)
        {
            var x = shaft.X * Metrics.TileWidth;
            var prefix = ShaftPrefixes[Math.Min((int)shaft.Type, ShaftPrefixes.Length - 1)];
            var bottom = WorldMap.LevelIndex(shaft.Bottom);
            var top = WorldMap.LevelIndex(shaft.Top);
            var stops = new HashSet<int>();
            foreach (var stop in shaft.Stops) stops.Add(WorldMap.LevelIndex(stop));
            var pieces = new List<ShaftPiece>();
            for (var index = bottom; index <= top; index++)
            {
                var backed = IsBackedLevel(shaft, WorldMap.LevelOfIndex(index), rows);
                var isStop = stops.Contains(index);
                var body = backed ? (isStop ? "body-open" : "body") : "brick";
                pieces.Add(new ShaftPiece(prefix + body, index, x, 0));
                if (isStop) pieces.Add(new ShaftPiece(prefix + "landing", index, x, 0));
            }
            pieces.Add(new ShaftPiece(prefix + "top", top, x, -TopCapHeight));
            pieces.Add(new ShaftPiece(prefix + "bottom", bottom, x, Metrics.FloorHeight));
            return pieces;
        }

        public static (int Width, int Height) CarSize(byte type) => type == Express ? (72, 48) : (48, 48);

        /// <summary>
        /// World position of a car's top-left corner in the web's zoom 1 pixels (y grows down from
        /// the top of the world), with `position` as a dense level index that may be fractional.
        /// </summary>
        public static (int X, int Y) CarOrigin(in ShaftVisual shaft, double position)
        {
            var size = CarSize(shaft.Type);
            var x = shaft.X * Metrics.TileWidth + (ShaftWidthPixels(shaft.Type) - size.Width) / 2.0;
            var y = LevelTop(0) - position * Metrics.FloorHeight + (Metrics.FloorHeight - size.Height);
            return ((int)JsRound(x), (int)JsRound(y));
        }

        /// <summary>Whether a car at `position` shows on screen when levels `lowest` to `highest` (dense indexes) do.</summary>
        public static bool CarInRange(double position, int lowest, int highest) => position > lowest - 1 && position < highest + 1;

        /// <summary>The door opening inside the car sprite, from its top-left corner.</summary>
        public static (int Left, int Top, int Width, int Height) DoorOpeningOf((int Width, int Height) size) =>
            (DoorInset, DoorTop, size.Width - 2 * DoorInset, DoorBottom - DoorTop + 1);

        /// <summary>Pixel width of each door leaf with the doors `openness` open, 0 closed to 1 open.</summary>
        public static int DoorLeafWidth(byte type, double openness)
        {
            var closed = DoorOpeningOf(CarSize(type)).Width / 2.0;
            return (int)JsRound(OpenLeaf + (closed - OpenLeaf) * (1 - openness));
        }

        /// <summary>Moves `openness` toward fully open or closed by `amount`, staying within 0 to 1.</summary>
        public static double StepOpenness(double openness, bool open, double amount) =>
            open ? Math.Min(1, openness + amount) : Math.Max(0, openness - amount);

        public static int RiderSlotCount(byte type) => (CarSize(type).Width - 2 * CarWall) / RiderSpacing;

        /// <summary>Where the n-th rider of a car stands, inside the car's own coordinates: the top-left of the rider's 12 by 24 frame.</summary>
        public static (int X, int Y) RiderPlace(byte type, int n)
        {
            var slot = n % RiderSlotCount(type);
            return (CarWall + slot * RiderSpacing, CarFloorRow - RiderHeight);
        }

        /// <summary>levelTop in levels.ts: the web's y of the top edge of a level, in zoom 1 pixels from the top of the world.</summary>
        static double LevelTop(int index) => (WorldMap.HighestLevel - WorldMap.LowestLevel - 1 - index) * (double)Metrics.FloorHeight;

        /// <summary>Math.round of JavaScript: halves go up.</summary>
        static double JsRound(double value) => Math.Floor(value + 0.5);
    }
}

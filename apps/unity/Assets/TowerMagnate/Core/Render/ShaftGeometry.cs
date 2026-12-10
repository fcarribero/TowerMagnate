using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// A shaft as the pieces ElevatorPlan.PlanShaft plans, 4 columns wide (6 for an express shaft)
    /// and z = 0 to 3: the body, brick or see-through body of each level as a flat back wall just in
    /// front of the floor wall, the hall door frame of each stop just in front of it, behind the car, the machine
    /// room above the top level and the pit below the bottom one, and a flat gray side wall at each
    /// edge from the floor of the pit to the ceiling of the top level. Pieces go to the chunk
    /// of their own y, so a shaft across a chunk edge is cut there: each chunk draws its own levels.
    /// </summary>
    public static class ShaftGeometry
    {
        public const byte ExpressType = ElevatorPlan.Express;
        public const int Width = 4;
        public const int ExpressWidth = 6;
        /// <summary>The shaft's back wall: in front of the floor wall at z = 3, which shows through the see-through body at a stop.</summary>
        public const float BackWallZ = 2.95f;
        /// <summary>
        /// The hall door frames: in front of the back wall and behind the car (z 0.5 to 2.5), as the
        /// web draws them in the shaft layer under the cars. At the tower front their inner bars would
        /// cross the car's doors and riders.
        /// </summary>
        public const float LandingZ = 2.9f;

        /// <summary>Art pixels per world unit, the inverse of WorldMap.ArtPixel.</summary>
        const float PixelsPerUnit = 12f;
        const string Landing = "/landing";

        public static readonly uint Gray = BoxInstance.Rgba(0x6f, 0x74, 0x80);
        static readonly uint White = BoxInstance.Rgba(255, 255, 255);
        static readonly uint FrontSprite = BoxInstance.SpriteOn(BoxInstance.FaceFront);

        public static int WidthOf(byte type) => type == ExpressType ? ExpressWidth : Width;

        public static void AddDetailed(ShaftVisual shaft, LayoutSnapshot layout, ChunkAccumulator into)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var atlas = catalog.Find("structure/floor/day").Atlas;
            var pieces = ElevatorPlan.PlanShaft(shaft, layout.Rows);
            foreach (var piece in pieces)
            {
                var sprite = catalog.Find(piece.Sprite);
                if (sprite.IsNone) continue;
                atlas = sprite.Atlas;
                var size = catalog.PixelsOf(sprite);
                // The piece hangs from Y art pixels below the top of its level's row. Art pixels are
                // divided by 12 rather than multiplied by WorldMap.ArtPixel: 1/12 has no exact float, and a pit
                // 48 px tall would otherwise end a hair below its floor line.
                var rowTop = WorldMap.FloorYOfIndex(piece.Index) + WorldMap.FloorHeight;
                var maxY = rowTop - piece.Y / PixelsPerUnit;
                var minY = rowTop - (piece.Y + size.H) / PixelsPerUnit;
                var minX = piece.X / PixelsPerUnit;
                var maxX = (piece.X + size.W) / PixelsPerUnit;
                if (piece.Sprite.EndsWith(Landing, StringComparison.Ordinal))
                {
                    var quad = new QuadInstance
                    {
                        Origin = new Vec3(minX, minY, LandingZ),
                        Size = new Vec2(maxX - minX, maxY - minY),
                        Sprite = sprite.Index,
                        Tint = White,
                    };
                    into.AddQuad(piece.Index, sprite.Atlas, ChunkBatch.LayerQuad, quad);
                    continue;
                }
                var wall = new BoxInstance
                {
                    Min = new Vec3(minX, minY, BackWallZ),
                    Max = new Vec3(maxX, maxY, BackWallZ),
                    BackSprite = sprite.Index,
                    NightSprite = sprite.Index,
                    SideColor = Gray,
                    Flags = BoxInstance.ClosedSolid | FrontSprite,
                };
                into.AddBox(piece.Index, sprite.Atlas, ChunkBatch.LayerBox, wall);
            }

            // The side walls reach one floor below the bottom level, around the pit, unless that is under the lowest level.
            var pitIndex = WorldMap.LevelIndex(shaft.Bottom) - 1;
            var bottomIndex = pitIndex >= 0 ? pitIndex : pitIndex + 1;
            var bottomY = WorldMap.FloorYOfIndex(bottomIndex);
            var topY = WorldMap.FloorY(shaft.Top) + WorldMap.FloorHeight;
            var right = shaft.X + WidthOf(shaft.Type);
            AddSide(shaft.X, bottomY, topY, bottomIndex, atlas, into);
            AddSide(right, bottomY, topY, bottomIndex, atlas, into);
        }

        static void AddSide(float x, float bottomY, float topY, int levelIndex, int atlas, ChunkAccumulator into)
        {
            var side = new BoxInstance
            {
                Min = new Vec3(x, bottomY, StructureGeometry.FrontZ),
                Max = new Vec3(x, topY, StructureGeometry.BackZ),
                BackSprite = BoxInstance.NoSprite,
                NightSprite = BoxInstance.NoSprite,
                SideColor = Gray,
                Flags = BoxInstance.ClosedSolid,
            };
            into.AddBox(levelIndex, atlas, ChunkBatch.LayerBox, side);
        }
    }
}

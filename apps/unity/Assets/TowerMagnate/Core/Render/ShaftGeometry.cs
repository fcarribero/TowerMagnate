using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// A shaft as the pieces ElevatorPlan.PlanShaft plans, 4 columns wide (6 for an express shaft)
    /// and outside the building, from FrontZ to the building front: the body, brick or see-through body of each level as a flat back wall just in
    /// front of the floor wall, the hall door frame of each stop just in front of it, behind the car, the machine
    /// room above the top level and the pit below the bottom one as solid boxes through the shaft's
    /// depth, and a solid gray side wall SideWallThickness thick at each
    /// edge from the floor of the bottom level to the ceiling of the top level. Pieces go to the chunk
    /// of their own y, so a shaft across a chunk edge is cut there: each chunk draws its own levels.
    /// </summary>
    public static class ShaftGeometry
    {
        public const byte ExpressType = ElevatorPlan.Express;
        public const int Width = 4;
        public const int ExpressWidth = 6;
        /// <summary>
        /// The front of a shaft. Elevators stand outside the building, in front of its front edge
        /// (StructureGeometry.BuildingFrontZ), and the corridor people walk behind them. The overlay
        /// plane (MarkerBuilder.Z, -3.5) is in front of this.
        /// </summary>
        public const float FrontZ = -3.4f;
        /// <summary>The back of a shaft: the building front.</summary>
        public const float BackZ = StructureGeometry.BuildingFrontZ;
        /// <summary>The shaft's back wall: just in front of the building front.</summary>
        public const float BackWallZ = -0.95f;
        /// <summary>
        /// The hall door frames: in front of the back wall and behind the car (Car.shader, z -3.2 to -1.2),
        /// as the web draws them in the shaft layer under the cars. At the shaft front their inner bars
        /// would cross the car's doors and riders.
        /// </summary>
        public const float LandingZ = -1.0f;

        /// <summary>Art pixels per world unit, the inverse of WorldMap.ArtPixel.</summary>
        const float PixelsPerUnit = 12f;
        const string Landing = "/landing";
        const string MachineRoom = "/top";
        const string Pit = "/bottom";
        const string Body = "/body";
        const string BodyOpen = "/body-open";

        public static readonly uint Gray = BoxInstance.Rgba(0x6f, 0x74, 0x80);

        /// <summary>The thickness of each side wall, inside the shaft's columns: 2 art pixels. The car is pulled in by it (Car.shader CAR_INSET).</summary>
        public const float SideWallThickness = 2f * WorldMap.ArtPixel;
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
                // On a level with structure behind it the shaft has no back wall: the building shows through.
                // Only a level with nothing built behind it (sky or underground) keeps its brick wall.
                if (piece.Sprite.EndsWith(Body, StringComparison.Ordinal) || piece.Sprite.EndsWith(BodyOpen, StringComparison.Ordinal)) continue;
                var sprite = catalog.Find(piece.Sprite);
                if (sprite.IsNone) continue;
                atlas = sprite.Atlas;
                var size = catalog.PixelsOf(sprite);
                // The piece hangs from Y art pixels below the top of its level's row. Art pixels are
                // divided by 12, not multiplied by WorldMap.ArtPixel: 1/12 has no exact float, and a pit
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
                // The machine room and the pit are solid boxes through the shaft's depth, their sprite on the front;
                // the body of each level is a flat wall at the back, so the car shows in front of it.
                var solid = piece.Sprite.EndsWith(MachineRoom, StringComparison.Ordinal) || piece.Sprite.EndsWith(Pit, StringComparison.Ordinal);
                var wall = new BoxInstance
                {
                    Min = new Vec3(minX, minY, solid ? FrontZ : BackWallZ),
                    Max = new Vec3(maxX, maxY, solid ? BackZ : BackWallZ),
                    BackSprite = sprite.Index,
                    NightSprite = sprite.Index,
                    SideColor = Gray,
                    Flags = BoxInstance.ClosedSolid | FrontSprite,
                };
                into.AddBox(piece.Index, sprite.Atlas, ChunkBatch.LayerBox, wall);
            }

            // The side walls run from the floor of the bottom level to the ceiling of the top one, between
            // the pit and the machine room, which are solid boxes with their own sides.
            var bottomIndex = WorldMap.LevelIndex(shaft.Bottom);
            var bottomY = WorldMap.FloorYOfIndex(bottomIndex);
            var topY = WorldMap.FloorY(shaft.Top) + WorldMap.FloorHeight;
            var right = shaft.X + WidthOf(shaft.Type);
            AddSide(shaft.X, shaft.X + SideWallThickness, bottomY, topY, bottomIndex, atlas, into);
            AddSide(right - SideWallThickness, right, bottomY, topY, bottomIndex, atlas, into);
        }

        static void AddSide(float minX, float maxX, float bottomY, float topY, int levelIndex, int atlas, ChunkAccumulator into)
        {
            var side = new BoxInstance
            {
                Min = new Vec3(minX, bottomY, FrontZ),
                Max = new Vec3(maxX, topY, BackZ),
                BackSprite = BoxInstance.NoSprite,
                NightSprite = BoxInstance.NoSprite,
                SideColor = Gray,
                Flags = BoxInstance.ClosedSolid,
            };
            into.AddBox(levelIndex, atlas, ChunkBatch.LayerBox, side);
        }
    }
}

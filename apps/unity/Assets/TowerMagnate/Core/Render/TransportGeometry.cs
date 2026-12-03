using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Stairs and escalators as quads in front of the tower, at z = -0.2, placed as planTransport in
    /// apps/web/src/render/unitPlan.ts places them. Stairs show their sprite at its own size, one
    /// column (STAIRS_MARGIN) left of the footprint and lifted by the slab height, so it runs from the
    /// floor of its level up past the floor of the level above. An escalator shows frame 1 of its
    /// sprite stretched over its footprint, 8 columns by 2 floors. The day sprite is used at every
    /// hour: a quad has one sprite, and the light by phase comes with the sky (Task 28).
    /// </summary>
    public static class TransportGeometry
    {
        public const float Z = -0.2f;

        /// <summary>Art pixels of STAIRS_MARGIN and STAIRS_TOP_MARGIN in unitPlan.ts.</summary>
        const int StairsMarginPx = 8;
        const int StairsTopMarginPx = 8;
        const int EscalatorFloors = 2;
        const int EscalatorWidth = 8;

        static readonly uint White = BoxInstance.Rgba(255, 255, 255);

        public static void Add(TransportVisual transport, ChunkAccumulator into)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var index = WorldMap.LevelIndex(transport.Level);
            if (index < 0 || index >= LayoutSnapshot.LevelCount) return;
            var floorY = WorldMap.FloorY(transport.Level);
            QuadInstance quad;
            SpriteRef sprite;
            if (transport.Type == 1)
            {
                sprite = catalog.Find("transport/escalator/day_01");
                if (sprite.IsNone) return;
                quad = new QuadInstance
                {
                    Origin = new Vec3(transport.X, floorY, Z),
                    Size = new Vec2(EscalatorWidth, EscalatorFloors * WorldMap.FloorHeight),
                };
            }
            else
            {
                sprite = catalog.Find("transport/stairs/day");
                if (sprite.IsNone) return;
                var pixels = catalog.PixelsOf(sprite);
                var size = new Vec2(pixels.W * WorldMap.ArtPixel, pixels.H * WorldMap.ArtPixel);
                // The sprite's top is the top of the level's row plus the slab height and the top margin.
                var top = floorY + WorldMap.FloorHeight + (StructurePlan.SlabHeight + StairsTopMarginPx) * WorldMap.ArtPixel;
                quad = new QuadInstance
                {
                    Origin = new Vec3(transport.X - StairsMarginPx * WorldMap.ArtPixel, top - size.Y, Z),
                    Size = size,
                };
            }
            quad.Sprite = sprite.Index;
            quad.Tint = White;
            into.AddQuad(index, sprite.Atlas, ChunkBatch.LayerQuad, quad);
        }
    }
}

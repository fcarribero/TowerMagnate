using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// A shaft as a plain closed box: 4 columns wide (6 for an express shaft), from the floor of its
    /// bottom level to the ceiling of its top level, z = 0 to 3, flat gray. It is cut at the chunk
    /// edges, so each chunk it crosses draws its own piece.
    /// </summary>
    public static class ShaftGeometry
    {
        public const byte ExpressType = 2;
        public const int Width = 4;
        public const int ExpressWidth = 6;

        static readonly uint Gray = BoxInstance.Rgba(0x6f, 0x74, 0x80);

        public static void AddPlain(ShaftVisual shaft, ChunkAccumulator into)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var width = shaft.Type == ExpressType ? ExpressWidth : Width;
            var box = new BoxInstance
            {
                Min = new Vec3(shaft.X, WorldMap.FloorY(shaft.Bottom), StructureGeometry.FrontZ),
                Max = new Vec3(shaft.X + width, WorldMap.FloorY(shaft.Top) + WorldMap.FloorHeight, StructureGeometry.BackZ),
                BackSprite = BoxInstance.NoSprite,
                NightSprite = BoxInstance.NoSprite,
                SideColor = Gray,
                Flags = BoxInstance.ClosedSolid,
            };
            into.AddBox(WorldMap.LevelIndex(shaft.Bottom), catalog.Find("structure/floor/day").Atlas, ChunkBatch.LayerBox, box);
        }
    }
}

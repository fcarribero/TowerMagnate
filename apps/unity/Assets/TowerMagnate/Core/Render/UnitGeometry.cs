using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Turns a built unit into one open-front box over its footprint, from the floor of its level up
    /// its floors and from z = 0 to 3. The back wall shows the unit sprite; the side walls, floor and
    /// ceiling take the color of the sprite's edges, or the category color when there is no sprite.
    /// The box goes whole into the chunk of its lowest level: a room cut at a chunk edge would show
    /// the cut as a ceiling inside it. Its sides and top are pulled in by Inset, so its walls never
    /// share a plane with a shaft or a neighbor, nor its ceiling with the slab above. A furnished room
    /// shows its bare room and takes the room's shade (Interior.ShadeOf) over all its inner faces; its
    /// furniture is added by PropGeometry.
    /// </summary>
    public static class UnitGeometry
    {
        /// <summary>World units the side walls and the ceiling are pulled in from the footprint.</summary>
        public const float Inset = 0.01f;

        static readonly uint OpenRoom = BoxInstance.OpenFront | BoxInstance.SpriteOn(BoxInstance.FaceBack);

        /// <summary>The box of a unit; a bare room takes the shade of its furnished room (PropGeometry.RoomOf).</summary>
        public static void Add(UnitVisual unit, UnitSprites sprites, ChunkAccumulator into)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            Add(unit, sprites, into, PropGeometry.RoomOf(unit, sprites, catalog)?.Shade ?? 0u);
        }

        /// <summary>The box of a unit, with the room shade already found (BoxInstance.Shade, used for a bare room only).</summary>
        public static void Add(UnitVisual unit, UnitSprites sprites, ChunkAccumulator into, uint roomShade)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var floorY = WorldMap.FloorY(unit.Level);
            var box = new BoxInstance
            {
                Min = new Vec3(unit.X + Inset, floorY, StructureGeometry.FrontZ),
                Max = new Vec3(unit.X + unit.Width - Inset, floorY + WorldMap.FloorHeight * unit.Height - Inset, StructureGeometry.BackZ),
            };
            int atlas;
            if (sprites.Day.IsNone)
            {
                // A flat box batches with the structure, whose atlas is always loaded.
                atlas = catalog.Find("structure/floor/day").Atlas;
                box.BackSprite = BoxInstance.NoSprite;
                box.NightSprite = BoxInstance.NoSprite;
                box.SideColor = sprites.FlatColor;
                box.Flags = BoxInstance.OpenFront;
            }
            else
            {
                atlas = sprites.Day.Atlas;
                box.BackSprite = sprites.Day.Index;
                box.NightSprite = sprites.Night.IsNone || sprites.Night.Atlas != sprites.Day.Atlas ? sprites.Day.Index : sprites.Night.Index;
                box.SideColor = catalog.EdgeColor(sprites.Day);
                box.Flags = OpenRoom;
                if (sprites.BareRoom) box.Shade = roomShade;
            }
            into.AddWhole(WorldMap.LevelIndex(unit.Level), atlas, ChunkBatch.LayerBox, box);
        }
    }
}

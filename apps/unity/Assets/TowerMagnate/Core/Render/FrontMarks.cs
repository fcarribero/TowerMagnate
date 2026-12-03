using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The marks on a unit's front, as unitLayer.ts draws them over the unit sprite: the no-access
    /// sign, which wins over the for rent or for sale tape, the pile of garbage bags and, while the
    /// dev checker overlay is on, the overlay checker. Each is a quad in the chunk of the unit's
    /// lowest level. Signs, tapes and bags stand on the tower front; the checker is in the overlay
    /// plane in front of it. The sprites carry no people.
    /// </summary>
    public static class FrontMarks
    {
        /// <summary>
        /// The depth of signs, tapes, bags and scaffolding: the tower front, pulled a hair towards the
        /// camera so they never share a plane with the slab and column fronts at z = 0.
        /// </summary>
        public const float Z = StructureGeometry.FrontZ - 0.01f;

        /// <summary>The overlay plane of the spec's depth table.</summary>
        public const float CheckerZ = -1f;

        const string NoAccessSticker = "effects/no-access/sticker";
        const string ForRentSticker = "effects/for-rent/sticker";
        const string ForSaleSticker = "effects/for-sale/sticker";

        /// <summary>Piles are drawn for 1 to 10 bags; a bigger count shows the biggest pile.</summary>
        static readonly string[] PileSprites =
        {
            "effects/garbage/pile_1", "effects/garbage/pile_2", "effects/garbage/pile_3", "effects/garbage/pile_4", "effects/garbage/pile_5",
            "effects/garbage/pile_6", "effects/garbage/pile_7", "effects/garbage/pile_8", "effects/garbage/pile_9", "effects/garbage/pile_10",
        };

        /// <summary>The signs are drawn at twice the unit pixel density and shown at half size.</summary>
        const float StickerScale = 0.5f;

        /// <summary>GARBAGE_PILE_POSITION: the pile's middle, as a share of the unit's width.</summary>
        const double PilePosition = 0.75;

        const int FloorPixels = Metrics.FloorHeight;
        const int SlabPixels = Metrics.SlabHeight;
        const float Px = WorldMap.ArtPixel;
        const uint White = 0xFFFFFFFF;

        // OVERLAY_HEX, as RGBA8.
        static readonly uint SkyDeep = BoxInstance.Rgba(0x3d, 0x6f, 0xb6);
        static readonly uint ClothRed = BoxInstance.Rgba(0xb0, 0x35, 0x3a);
        static readonly uint Leaf = BoxInstance.Rgba(0x4f, 0x8a, 0x3e);
        static readonly uint Dusk = BoxInstance.Rgba(0xe0, 0x87, 0x5a);
        static readonly uint Charcoal = BoxInstance.Rgba(0x2e, 0x2c, 0x36);

        /// <summary>The marks of a built unit; ForRent, ForSale and Garbage come from LayoutBuilder (UnitPlan.WithMarks).</summary>
        public static void Add(UnitVisual unit, ChunkAccumulator into, bool checker)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var sticker = unit.Disconnected ? NoAccessSticker : unit.ForRent ? ForRentSticker : unit.ForSale ? ForSaleSticker : null;
            if (sticker != null) AddSticker(catalog.Find(sticker), unit.X, unit.Level, unit.Width, unit.Height, into);
            if (unit.Garbage >= 1) AddPile(catalog.Find(PileSprites[Math.Min(unit.Garbage, PileSprites.Length) - 1]), unit, into);
            if (checker) AddChecker(CheckerColor(unit.Type, unit.Variant, unit.Occupied), unit.X, unit.Level, unit.Width, unit.Height, catalog, into);
        }

        /// <summary>The marks of a construction site: the no-access sign and the checker; a site has no tape and no garbage.</summary>
        public static void AddSite(SiteVisual site, ChunkAccumulator into, bool checker)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            if (site.Variant == UnitVariant.Disconnected) AddSticker(catalog.Find(NoAccessSticker), site.X, site.Level, site.Width, site.Height, into);
            if (checker) AddChecker(CheckerColor(site.Type, UnitVariant.Empty, false), site.X, site.Level, site.Width, site.Height, catalog, into);
        }

        /// <summary>
        /// The checker color of a unit under the hotel overlay (overlayColors.ts with overlay "hotel"):
        /// a hotel room by its state, clean, occupied, dirty or infested; every other unit charcoal.
        /// </summary>
        public static uint CheckerColor(string type, UnitVariant variant, bool occupied)
        {
            if (type != "single-room" && type != "double-room" && type != "suite") return Charcoal;
            if (variant == UnitVariant.Dirty) return Dusk;
            if (variant == UnitVariant.Infested) return ClothRed;
            return occupied ? SkyDeep : Leaf;
        }

        /// <summary>A flat quad of the effects atlas: the sprite a flat, checker or scaffold quad binds, which it never reads.</summary>
        internal static SpriteRef FlatSprite(AtlasCatalog catalog) => catalog.Find(NoAccessSticker);

        /// <summary>The world y of a row of art pixels counted down from the top of a footprint height floors tall.</summary>
        static float YOf(int level, int height, float pixelsDown) =>
            WorldMap.FloorY(level) + height * WorldMap.FloorHeight - pixelsDown * Px;

        /// <summary>showSticker of unitLayer.ts: half size, centred over the footprint above the slab.</summary>
        static void AddSticker(SpriteRef sprite, int x, int level, int width, int height, ChunkAccumulator into)
        {
            if (sprite.IsNone) return;
            var pixels = into.Catalog.PixelsOf(sprite);
            var w = pixels.W * StickerScale;
            var h = pixels.H * StickerScale;
            var left = x * Metrics.TileWidth + Round((width * Metrics.TileWidth - w) / 2.0);
            var top = Round((height * FloorPixels - SlabPixels - h) / 2.0);
            Add(sprite, new Vec3(left * Px, YOf(level, height, top + h), Z), new Vec2(w * Px, h * Px), WorldMap.LevelIndex(level), into);
        }

        /// <summary>showGarbage of unitLayer.ts: the pile stands on the floor of the lowest level, its middle at PilePosition of the width.</summary>
        static void AddPile(SpriteRef sprite, UnitVisual unit, ChunkAccumulator into)
        {
            if (sprite.IsNone) return;
            var pixels = into.Catalog.PixelsOf(sprite);
            var left = unit.X * Metrics.TileWidth + Round(unit.Width * Metrics.TileWidth * PilePosition - pixels.W / 2.0);
            var bottom = WorldMap.FloorY(unit.Level) + SlabPixels * Px;
            Add(sprite, new Vec3(left * Px, bottom, Z), new Vec2(pixels.W * Px, pixels.H * Px), WorldMap.LevelIndex(unit.Level), into);
        }

        static void AddChecker(uint color, int x, int level, int width, int height, AtlasCatalog catalog, ChunkAccumulator into)
        {
            var sprite = FlatSprite(catalog);
            if (sprite.IsNone) return;
            into.AddQuad(WorldMap.LevelIndex(level), sprite.Atlas, ChunkBatch.LayerQuad, new QuadInstance
            {
                Origin = new Vec3(x, WorldMap.FloorY(level), CheckerZ),
                Size = new Vec2(width, height * WorldMap.FloorHeight),
                Sprite = sprite.Index,
                Tint = color,
                Flags = QuadInstance.Checker,
            });
        }

        static void Add(SpriteRef sprite, Vec3 origin, Vec2 size, int levelIndex, ChunkAccumulator into) =>
            into.AddQuad(levelIndex, sprite.Atlas, ChunkBatch.LayerQuad, new QuadInstance
            {
                Origin = origin,
                Size = size,
                Sprite = sprite.Index,
                Tint = White,
            });

        /// <summary>Math.round of JavaScript: halves round up.</summary>
        static int Round(double value) => (int)Math.Floor(value + 0.5);
    }
}

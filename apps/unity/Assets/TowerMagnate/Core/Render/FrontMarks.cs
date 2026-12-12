using System;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The marks on a unit's front, as unitLayer.ts draws them over the unit sprite: the no-access
    /// sign, which wins over the for rent or for sale tape, the pile of garbage bags and, while
    /// Evaluación, Precios or Hotel is on, the overlay checker (overlayColors.ts). Each is a quad in the chunk of the unit's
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
        public const float CheckerZ = -3.5f;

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

        /// <summary>The marks of a built unit; ForRent, ForSale and Garbage come from LayoutBuilder (UnitPlan.WithMarks).</summary>
        public static void Add(UnitVisual unit, ChunkAccumulator into, OverlayKind overlay)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var sticker = unit.Disconnected ? NoAccessSticker : unit.ForRent ? ForRentSticker : unit.ForSale ? ForSaleSticker : null;
            if (sticker != null) AddSticker(catalog.Find(sticker), unit.X, unit.Level, unit.Width, unit.Height, into);
            if (unit.Garbage >= 1) AddPile(catalog.Find(PileSprites[Math.Min(unit.Garbage, PileSprites.Length) - 1]), unit, into);
            if (OverlayModel.DrawsChecker(overlay))
            {
                AddChecker(CheckerColor(overlay, unit), unit.X, WorldMap.FloorY(unit.Level), unit.Level, unit.Width, unit.Height, catalog, into);
            }
        }

        /// <summary>The marks of a construction site: the no-access sign and the checker; a site has no tape and no garbage.</summary>
        public static void AddSite(SiteVisual site, ChunkAccumulator into, OverlayKind overlay)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            if (site.Variant == UnitVariant.Disconnected) AddSticker(catalog.Find(NoAccessSticker), site.X, site.Level, site.Width, site.Height, into);
            if (OverlayModel.DrawsChecker(overlay))
            {
                AddChecker(CheckerColor(overlay, site), site.X, WorldMap.FloorY(site.Level), site.Level, site.Width, site.Height, catalog, into);
            }
        }

        /// <summary>
        /// The charcoal checker of a stair or escalator under Evaluación, Precios or Hotel
        /// (transportOverlayColor of overlayColors.ts), over its footprint: the catalog's width and
        /// floors, lifted by the slab height for stairs as planTransport lifts their drawing.
        /// </summary>
        public static void AddTransport(TransportVisual transport, ChunkAccumulator into, OverlayKind overlay)
        {
            if (!OverlayModel.DrawsChecker(overlay)) return;
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var escalator = transport.Type == 1;
            var definition = Balance.UnitCatalog[escalator ? "escalator" : "stairs"];
            var floors = definition.Height is FixedHeight fixedHeight ? (int)fixedHeight.Floors : 1;
            var bottom = WorldMap.FloorY(transport.Level) + (escalator ? 0f : SlabPixels * Px);
            AddChecker(OverlayPalette.Charcoal, transport.X, bottom, transport.Level, (int)definition.Width, floors, catalog, into);
        }

        /// <summary>
        /// valueColor of overlayColors.ts: the checker color of a unit under Evaluación, Precios or
        /// Hotel. Evaluación and Precios cover offices, shops, condos and hotel rooms, Hotel covers
        /// hotel rooms; every other unit is charcoal. Normal, Ruido and Suciedad draw no checker and
        /// give charcoal, which nothing draws.
        /// </summary>
        public static uint CheckerColor(OverlayKind kind, UnitVisual unit)
        {
            if (!Covers(kind, unit.Type)) return OverlayPalette.Charcoal;
            switch (kind)
            {
                case OverlayKind.Evaluation:
                    return GradeColor(unit.Grade);
                case OverlayKind.Price:
                    return PriceColor(unit.PriceLevel);
                default:
                    return RoomColor(unit.RoomState, unit.Occupied);
            }
        }

        /// <summary>The checker color of a site: not evaluated yet (gray), its price band, or a clean free room.</summary>
        public static uint CheckerColor(OverlayKind kind, SiteVisual site)
        {
            if (!Covers(kind, site.Type)) return OverlayPalette.Charcoal;
            switch (kind)
            {
                case OverlayKind.Evaluation:
                    return GradeColor(UnitGrade.None);
                case OverlayKind.Price:
                    return PriceColor(site.PriceLevel);
                default:
                    return RoomColor(RoomState.None, false);
            }
        }

        static bool Covers(OverlayKind kind, string type)
        {
            var hotelRoom = type == "single-room" || type == "double-room" || type == "suite";
            switch (kind)
            {
                case OverlayKind.Evaluation:
                case OverlayKind.Price:
                    return hotelRoom || type == "office" || type == "retail-shop" || type == "condo";
                case OverlayKind.Hotel:
                    return hotelRoom;
                default:
                    return false;
            }
        }

        static uint GradeColor(UnitGrade grade)
        {
            switch (grade)
            {
                case UnitGrade.Good: return OverlayPalette.SkyDeep;
                case UnitGrade.Fair: return OverlayPalette.Lamp;
                case UnitGrade.Poor: return OverlayPalette.ClothRed;
                default: return OverlayPalette.Gray;
            }
        }

        /// <summary>A unit with no band reads as normal, as the web's fallback does.</summary>
        static uint PriceColor(PriceLevel level)
        {
            switch (level)
            {
                case PriceLevel.High: return OverlayPalette.ClothRed;
                case PriceLevel.Low: return OverlayPalette.SkyDeep;
                case PriceLevel.Minimum: return OverlayPalette.Lamp;
                default: return OverlayPalette.Leaf;
            }
        }

        /// <summary>A room with no state reads as occupied or clean by the occupied flag, as the web's fallback does.</summary>
        static uint RoomColor(RoomState state, bool occupied)
        {
            switch (state)
            {
                case RoomState.Clean: return OverlayPalette.Leaf;
                case RoomState.Occupied: return OverlayPalette.SkyDeep;
                case RoomState.Dirty: return OverlayPalette.Dusk;
                case RoomState.Infested: return OverlayPalette.ClothRed;
                default: return occupied ? OverlayPalette.SkyDeep : OverlayPalette.Leaf;
            }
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

        static void AddChecker(uint color, int x, float bottom, int level, int width, int height, AtlasCatalog catalog, ChunkAccumulator into)
        {
            var sprite = FlatSprite(catalog);
            if (sprite.IsNone) return;
            into.AddQuad(WorldMap.LevelIndex(level), sprite.Atlas, ChunkBatch.LayerQuad, new QuadInstance
            {
                Origin = new Vec3(x, bottom, CheckerZ),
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

using System;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Turns what a tool shows at the pointer into marker quads for MarkerRenderer, in the overlay
    /// plane at z = -1 (the shapes of the web's ghostLayer.ts and placementPreview.ts). The build ghost
    /// and the Topadora's frames are a translucent fill and a 1 art pixel outline: leaf when the
    /// placement check passes, cloth-red when it fails or for what would be removed. The hover cell
    /// frame and the Lupa's frame are outlines in the tower's white, as the web's hover frame.
    /// Each method writes from `start` on and returns how many quads it wrote; it stops at the end of
    /// `into` and sets `truncated` then. Nothing allocates.
    /// </summary>
    public static class MarkerBuilder
    {
        /// <summary>The overlay plane of the spec's depth table, in front of the tower front.</summary>
        public const float Z = -1f;

        /// <summary>The outline's width in art pixels.</summary>
        public const float OutlinePixels = 1f;

        /// <summary>The tower palette's leaf (--tm-leaf, #4f8a3e), opaque.</summary>
        public const uint Leaf = 0x4fu | 0x8au << 8 | 0x3eu << 16 | 0xffu << 24;

        /// <summary>The tower palette's cloth-red (--tm-cloth-red, #b0353a), opaque.</summary>
        public const uint ClothRed = 0xb0u | 0x35u << 8 | 0x3au << 16 | 0xffu << 24;

        /// <summary>The tower palette's white (--tm-white, #f4f1e8), opaque: the web's HOVER_COLOR.</summary>
        public const uint White = 0xf4u | 0xf1u << 8 | 0xe8u << 16 | 0xffu << 24;

        /// <summary>The ghost's fill alpha, GHOST_ALPHA of ghostLayer.ts (0.65).</summary>
        public const byte GhostFillAlpha = 166;

        /// <summary>The fill alpha of the Topadora's frames, HIGHLIGHT_FILL_ALPHA of ghostLayer.ts (0.3).</summary>
        public const byte DemolishFillAlpha = 77;

        /// <summary>The ghost frame of stairs spans this many levels, though stairs take one (STAIRS_FRAME_FLOORS).</summary>
        public const int StairsFrameFloors = 2;

        /// <summary>The hover cell frame: an outline over `width` columns of the pointer's level.</summary>
        public static int Hover(CellPoint at, int width, MarkerQuad[] into, int start, out bool truncated)
        {
            var index = start;
            truncated = false;
            Outline(new CellRect(at.Column, at.Level, Math.Max(1, width), 1), White, into, ref index, ref truncated);
            return index - start;
        }

        /// <summary>The build ghost: the footprint (stairs two levels tall), leaf when Ok, else cloth-red. Nothing while hidden.</summary>
        public static int Ghost(BuildPreview preview, MarkerQuad[] into, int start, out bool truncated)
        {
            if (preview == null) throw new ArgumentNullException(nameof(preview));
            var index = start;
            truncated = false;
            if (!preview.Visible) return 0;
            var footprint = preview.Footprint;
            if (preview.TwoLevels && footprint.Floors < StairsFrameFloors)
            {
                footprint = new CellRect(footprint.X, footprint.Level, footprint.Width, StairsFrameFloors);
            }
            var color = preview.Ok ? Leaf : ClothRed;
            Fill(footprint, WithAlpha(color, GhostFillAlpha), into, ref index, ref truncated);
            Outline(footprint, color, into, ref index, ref truncated);
            return index - start;
        }

        /// <summary>
        /// The Topadora's frames in cloth-red: each unit or object with a fill and an outline; a run on
        /// floor, lobby or ruins with one fill and an outline around each cell, since each cell goes.
        /// </summary>
        public static int Demolish(DemolishPreview preview, MarkerQuad[] into, int start, out bool truncated)
        {
            if (preview == null) throw new ArgumentNullException(nameof(preview));
            var index = start;
            truncated = false;
            var cells = preview.Cells;
            var fill = WithAlpha(ClothRed, DemolishFillAlpha);
            for (var item = 0; item < cells.Count && !truncated; item++)
            {
                var rect = cells[item];
                Fill(rect, fill, into, ref index, ref truncated);
                if (preview.Run == RunKind.None)
                {
                    Outline(rect, ClothRed, into, ref index, ref truncated);
                    continue;
                }
                for (var column = 0; column < rect.Width && !truncated; column++)
                {
                    Outline(new CellRect(rect.X + column, rect.Level, 1, rect.Floors), ClothRed, into, ref index, ref truncated);
                }
            }
            return index - start;
        }

        /// <summary>The Lupa's frame around the unit under the pointer: an outline of its cells.</summary>
        public static int InspectHover(CellRect cells, MarkerQuad[] into, int start, out bool truncated)
        {
            var index = start;
            truncated = false;
            Outline(cells, White, into, ref index, ref truncated);
            return index - start;
        }

        /// <summary>The color with its alpha byte replaced.</summary>
        public static uint WithAlpha(uint color, byte alpha) => (color & 0x00FFFFFFu) | (uint)alpha << 24;

        static void Fill(CellRect rect, uint color, MarkerQuad[] into, ref int index, ref bool truncated) =>
            Put(rect, color, 0f, into, ref index, ref truncated);

        static void Outline(CellRect rect, uint color, MarkerQuad[] into, ref int index, ref bool truncated) =>
            Put(rect, color, OutlinePixels, into, ref index, ref truncated);

        /// <summary>
        /// The rect's world corners: columns are world x, and the levels run over dense rows (level 0
        /// does not exist), so the top is the bottom row plus the rect's floors.
        /// </summary>
        static void Put(CellRect rect, uint color, float outline, MarkerQuad[] into, ref int index, ref bool truncated)
        {
            if (truncated) return;
            if (index >= into.Length)
            {
                truncated = true;
                return;
            }
            var row = WorldMap.LevelIndex(rect.Level);
            var min = new Vec3(rect.X, WorldMap.FloorYOfIndex(row), Z);
            var max = new Vec3(rect.X + rect.Width, WorldMap.FloorYOfIndex(row + rect.Floors), Z);
            into[index++] = new MarkerQuad(min, max, color, outline);
        }
    }
}

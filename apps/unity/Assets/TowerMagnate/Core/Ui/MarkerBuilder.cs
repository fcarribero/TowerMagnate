using System;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Turns what a tool shows at the pointer into marker quads for MarkerRenderer, in the overlay
    /// plane at z = -3.5 (the shapes of the web's ghostLayer.ts and placementPreview.ts). The build ghost
    /// and the Topadora's frames are a translucent fill and a 2 art pixel outline: leaf when the
    /// placement check passes, cloth-red when it fails or for what would be removed. The hover cell
    /// frame and the Lupa's frame are outlines in the tower's white, as the web's hover frame. The
    /// selection is the green arrow over the selected person and the yellow line of their trip.
    /// Each method writes from `start` on and returns how many quads it wrote; it stops at the end of
    /// `into` and sets `truncated` then. Nothing allocates.
    /// </summary>
    public static class MarkerBuilder
    {
        /// <summary>The overlay plane of the spec's depth table, in front of the tower front.</summary>
        public const float Z = -3.5f;

        /// <summary>
        /// The selection arrow's plane, a hair in front of the overlay plane, so its depth hides the
        /// person marks (PersonMark.shader, drawn later at Z) where they meet: the arrow shows over
        /// the stress icon and the request balloon.
        /// </summary>
        public const float ArrowZ = Z - 0.01f;

        /// <summary>The outline's width in art pixels.</summary>
        public const float OutlinePixels = 2f;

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

        /// <summary>
        /// The build ghost: the footprint (stairs two levels tall), leaf when Ok, else cloth-red; for a
        /// zone drag, each of its slots in its own color. Nothing while hidden.
        /// </summary>
        public static int Ghost(BuildPreview preview, MarkerQuad[] into, int start, out bool truncated)
        {
            if (preview == null) throw new ArgumentNullException(nameof(preview));
            var index = start;
            truncated = false;
            if (!preview.Visible) return 0;
            var slots = preview.Slots;
            if (slots.Count > 0)
            {
                // A zone drag: each slot with its own fill and outline, leaf or cloth-red.
                for (var i = 0; i < slots.Count && !truncated; i++)
                {
                    var slotColor = slots[i].Ok ? Leaf : ClothRed;
                    Fill(slots[i].Rect, WithAlpha(slotColor, GhostFillAlpha), into, ref index, ref truncated);
                    Outline(slots[i].Rect, slotColor, into, ref index, ref truncated);
                }
                return index - start;
            }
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

        /// <summary>ARROW_COLOR of selectionMarker.ts (#3ddc5a), opaque.</summary>
        public const uint ArrowGreen = 0x3du | 0xdcu << 8 | 0x5au << 16 | 0xffu << 24;

        /// <summary>ARROW_EDGE of selectionMarker.ts (#13471f), opaque.</summary>
        public const uint ArrowEdge = 0x13u | 0x47u << 8 | 0x1fu << 16 | 0xffu << 24;

        /// <summary>PATH_COLOR of selectionMarker.ts (#ffd23f) at PATH_ALPHA 0.9.</summary>
        public const uint PathYellow = 0xffu | 0xd2u << 8 | 0x3fu << 16 | 230u << 24;

        /// <summary>ARROW_GAP: art pixels from the top of the head to the arrow's tip at the bottom of its bob.</summary>
        public const float ArrowGapPixels = 3f;

        /// <summary>BOB_HEIGHT: art pixels the arrow moves up and down.</summary>
        public const int BobPixels = 3;

        /// <summary>BOB_PERIOD_MS: one full bob.</summary>
        public const double BobPeriodMs = 900;

        /// <summary>The path's width in art pixels (the web's stroke width 1 at 8 art pixels per tile).</summary>
        public const float PathLinePixels = 2f;

        /// <summary>PATH_ROW of selectionMarker.ts: the path runs 30 art pixels under a level's top, a quarter floor over the feet.</summary>
        public const float PathRowPixels = 30f;

        /// <summary>The quads of the arrow: five rows of its dark edge, then three of its green body.</summary>
        public const int ArrowQuads = 8;

        /// <summary>
        /// The arrow of drawArrow in selectionMarker.ts as art pixel rows, tip at (0, 0), rows counted
        /// downward as in the web (row -14 is the top): first row, last row (inclusive), left column,
        /// right column (exclusive), and whether the row is the green body. The edge comes first, so
        /// the body is drawn over it. The web's rows at 8 art pixels per tile, with every row and
        /// column edge scaled by ArtScale.ScalePx.
        /// </summary>
        static readonly (int Top, int Bottom, int Left, int Right, bool Body)[] ArrowRows =
        {
            (-14, -9, -3, 3, false),
            (-8, -7, -6, 6, false),
            (-6, -6, -5, 5, false),
            (-5, -4, -3, 3, false),
            (-3, -3, -2, 2, false),
            (-12, -7, -2, 2, true),
            (-6, -6, -3, 3, true),
            (-5, -4, -2, 2, true),
        };

        /// <summary>bobOffset of selectionMarker.ts: art pixels the arrow is lifted by at timeMs, 0 to BobPixels.</summary>
        public static int BobOffset(double timeMs)
        {
            var phase = (timeMs % BobPeriodMs) / BobPeriodMs;
            if (phase < 0) phase += 1;
            return (int)Math.Floor((1 - Math.Cos(phase * Math.PI * 2)) / 2 * BobPixels + 0.5);
        }

        /// <summary>
        /// The selected person's markers, as SelectionMarker draws them: the yellow line of the trip
        /// (view.Path) and the green arrow over the head. `head` is the top middle of the person's
        /// frame (PersonPlace.TryHead). The arrow's tip is ArrowGapPixels over the head plus the bob,
        /// snapped to art pixels. The path's first cell is where the person stood when the trip was
        /// planned: the line starts at the head's x instead, on that level's path row. Straight legs
        /// are 1 pixel fills; a flight is a line quad (Outline -PathLinePixels from Min to Max). The
        /// path comes first, so the arrow is drawn over it. Nothing allocates.
        /// </summary>
        public static int Selection(PersonInspection view, Vec3 head, double timeMs, MarkerQuad[] into, int start, out bool truncated)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (into == null) throw new ArgumentNullException(nameof(into));
            var index = start;
            truncated = false;
            var path = view.Path;
            if (path.Count > 1)
            {
                var fromX = head.X;
                var fromY = PathY(path[0].Level);
                for (var point = 1; point < path.Count && !truncated; point++)
                {
                    var toX = path[point].X + 0.5f;
                    var toY = PathY(path[point].Level);
                    Leg(fromX, fromY, toX, toY, into, ref index, ref truncated);
                    fromX = toX;
                    fromY = toY;
                }
            }

            const float pixel = WorldMap.ArtPixel;
            var tipX = (float)Math.Floor(head.X / pixel + 0.5f) * pixel;
            var tipY = ((float)Math.Floor(head.Y / pixel + 0.5f) + ArrowGapPixels + BobOffset(timeMs)) * pixel;
            foreach (var row in ArrowRows)
            {
                if (truncated) break;
                if (index >= into.Length)
                {
                    truncated = true;
                    break;
                }
                // Web rows grow downward; world y grows upward.
                var min = new Vec3(tipX + row.Left * pixel, tipY - (row.Bottom + 1) * pixel, ArrowZ);
                var max = new Vec3(tipX + row.Right * pixel, tipY - row.Top * pixel, ArrowZ);
                into[index++] = new MarkerQuad(min, max, row.Body ? ArrowGreen : ArrowEdge, 0f);
            }
            return index - start;
        }

        /// <summary>The y of a level's path row: PATH_ROW under the level's top.</summary>
        static float PathY(int level) => WorldMap.FloorY(level) + WorldMap.FloorHeight - PathRowPixels * WorldMap.ArtPixel;

        /// <summary>
        /// One leg of the path: a fill PathLinePixels thick, half a pixel past each end so the corners
        /// meet, along a straight leg; a line quad along a slanted one (a flight).
        /// </summary>
        static void Leg(float fromX, float fromY, float toX, float toY, MarkerQuad[] into, ref int index, ref bool truncated)
        {
            if (index >= into.Length)
            {
                truncated = true;
                return;
            }
            const float half = PathLinePixels * WorldMap.ArtPixel / 2;
            if (fromX == toX || fromY == toY)
            {
                var min = new Vec3(Math.Min(fromX, toX) - half, Math.Min(fromY, toY) - half, Z);
                var max = new Vec3(Math.Max(fromX, toX) + half, Math.Max(fromY, toY) + half, Z);
                into[index++] = new MarkerQuad(min, max, PathYellow, 0f);
                return;
            }
            into[index++] = new MarkerQuad(new Vec3(fromX, fromY, Z), new Vec3(toX, toY, Z), PathYellow, -PathLinePixels);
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

using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Turns the structure pieces of one level row (StructurePlan.PlanRow) into boxes and quads.
    /// Back walls (floor, basement, ruins, lobby walls, the subway tunnel) are flat boxes at z = 3 with
    /// their sprite facing the camera. Each built run gets a closed slab box 5 art pixels thick from
    /// z = 0 to 3, and its edge walls, roof and parapets are closed boxes over the same depth with their
    /// sprite on the front face. Lobby doors are quads at the tower front (z = 0). Below ground the
    /// soil is a flat face at z = 0 around the basement runs, so they show as a cut-away, and bedrock
    /// lies under the lowest level. Lobby and rooftop props are quads (PropGeometry); a lobby prop over a
    /// shaft's columns is left out, as a door is.
    /// </summary>
    public static class StructureGeometry
    {
        /// <summary>The front of the units, the shafts and the doors.</summary>
        public const float FrontZ = 0f;
        /// <summary>
        /// The front edge of the building: slabs, side edges, soil and bedrock reach this far towards the
        /// camera, past the units, so people walk on the slab in the gap (PeopleCommon.hlsl, Z_CORRIDOR_*).
        /// Elevator shafts stand in front of it (ShaftGeometry.FrontZ).
        /// </summary>
        public const float BuildingFrontZ = -0.9f;
        public const float BackZ = 3f;
        /// <summary>The wall props layer, just in front of the back wall.</summary>
        public const float WallPropZ = 2.9f;
        /// <summary>How far soil and bedrock reach past each side of the site: past the camera's side limit of 40 columns.</summary>
        public const float SideReach = 48f;

        const float Px = WorldMap.ArtPixel;
        /// <summary>The slab's thickness: its top is the floor people stand on, and the ground's level (GroundRenderer).</summary>
        public const float SlabThickness = StructurePlan.SlabHeight * Px;
        /// <summary>The frame over a lobby door's opening, in art pixels (lobbyDoor in tools/art/src/groups/structure.mjs).</summary>
        const int DoorFrame = 3;
        const string Prefix = "structure/";

        // Side colors from the structure art: the slab's top band, the walls' middle tone and bedrock.
        static readonly uint SlabSide = BoxInstance.Rgba(0xbf, 0xb1, 0x9c);
        /// <summary>The walls' middle tone: building edges, and the walls between units (UnitGeometry).</summary>
        public static readonly uint WallSide = BoxInstance.Rgba(0x94, 0x85, 0x76);
        static readonly uint BedrockSide = BoxInstance.Rgba(0x2e, 0x2c, 0x36);
        static readonly uint White = BoxInstance.Rgba(255, 255, 255);

        static readonly uint FrontSprite = BoxInstance.SpriteOn(BoxInstance.FaceFront);

        enum Kind
        {
            BackWall,
            Door,
            WallOverlay,
            Solid,
            LeftEdge,
            RightEdge,
            Soil,
            LobbyProp,
            RooftopProp,
        }

        /// <summary>
        /// Adds the pieces of one level row. slabGaps are column spans, sorted by start, where something
        /// taller than the floor stands across it (a unit of several floors above its lowest level, or
        /// a shaft): the slabs leave them out, so they do not cut through it. shafts are the column
        /// spans of the shafts on this level, pit and machine room included: a lobby door over a
        /// shaft's columns is left out, so the car in the shaft is not drawn behind the door at the
        /// tower front, and so are lobby and rooftop props, which the shaft would cover in the web.
        /// </summary>
        public static void AddRow(int level, IReadOnlyList<StructurePiece> pieces, ChunkAccumulator into, IReadOnlyList<(int from, int to)>? slabGaps = null,
            IReadOnlyList<(int from, int to)>? shafts = null)
        {
            if (level == 0 || level < WorldMap.LowestLevel || level > WorldMap.HighestLevel) return;
            var row = new Row(level, into, slabGaps);
            float? leftEdge = null;
            string? soil = null;
            var openings = level < 0 ? new List<(float from, float to)>() : null;
            for (var i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                switch (KindOf(piece.Subject))
                {
                    case Kind.BackWall:
                        row.Flat(piece, BackZ);
                        break;
                    case Kind.Door:
                        // No sprite: the door is a doorway cut through the edge wall beside it (DoorBeside).
                        break;
                    case Kind.WallOverlay:
                        row.Quad(piece, WallPropZ);
                        break;
                    case Kind.Solid:
                        row.Solid(piece, WallSide);
                        break;
                    case Kind.LeftEdge:
                        EdgeWall(row, piece, pieces);
                        leftEdge = piece.X * Px;
                        break;
                    case Kind.RightEdge:
                        EdgeWall(row, piece, pieces);
                        if (leftEdge.HasValue)
                        {
                            var width = row.SpriteWidth(piece);
                            var runFrom = leftEdge.Value + StructurePlan.EdgeWidth * Px;
                            row.Slab(runFrom, piece.X * Px, level < 0 ? "basement" : "floor");
                            openings?.Add((leftEdge.Value, (piece.X + width) * Px));
                            leftEdge = null;
                        }
                        break;
                    case Kind.Soil:
                        soil = piece.Subject;
                        break;
                    case Kind.LobbyProp:
                        // Left out over a shaft, as the doors are: the car would show behind it.
                        if (shafts == null || !Overlaps(piece.X * Px, (piece.X + row.PropWidth(piece)) * Px, shafts)) PropGeometry.AddStructureProp(level, piece, into);
                        break;
                    case Kind.RooftopProp:
                        // Left out where a shaft's machine room rises through the roof.
                        if (shafts == null || !Overlaps(piece.X * Px, (piece.X + row.PropWidth(piece)) * Px, shafts)) PropGeometry.AddStructureProp(level, piece, into);
                        break;
                }
            }

            if (level == StructurePlan.SubwayLevel)
            {
                // The tunnel spans the site: a slab under it, soil past its ends and bedrock below.
                row.Slab(0f, WorldMap.Columns, "subway-tunnel");
                openings!.Add((0f, WorldMap.Columns));
                soil = StructurePlan.SoilSubject(level);
                row.Bedrock();
            }
            if (soil != null)
            {
                // A shaft's pit sits in the row under its bottom level: the soil leaves its columns open.
                if (shafts != null) foreach (var (from, to) in shafts) openings!.Add((from, to));
                row.Soil(soil, openings!);
            }
        }

        /// <summary>An edge wall, with a doorway through its front part when a lobby door stands against it.</summary>
        static void EdgeWall(Row row, StructurePiece edge, IReadOnlyList<StructurePiece> pieces)
        {
            var door = DoorBeside(row, edge, pieces);
            if (door.HasValue) row.Doorway(edge, door.Value);
            else row.Solid(edge, WallSide);
        }

        /// <summary>The lobby door against an edge piece: just inside the left edge or just inside the right one.</summary>
        static StructurePiece? DoorBeside(Row row, StructurePiece edge, IReadOnlyList<StructurePiece> pieces)
        {
            var edgeWidth = row.SpriteWidth(edge);
            for (var i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                if (KindOf(piece.Subject) != Kind.Door) continue;
                if (piece.X == edge.X + edgeWidth || piece.X + row.SpriteWidth(piece) == edge.X) return piece;
            }
            return null;
        }

        /// <summary>Whether the world x range from to to overlaps any of the column spans.</summary>
        static bool Overlaps(float from, float to, IReadOnlyList<(int from, int to)>? spans)
        {
            if (spans == null) return false;
            for (var i = 0; i < spans.Count; i++)
            {
                if (from < spans[i].to && to > spans[i].from) return true;
            }
            return false;
        }

        static Kind KindOf(string subject)
        {
            if (subject.StartsWith(StructurePlan.LobbySubjectPrefix, StringComparison.Ordinal)) return Kind.LobbyProp;
            if (subject.StartsWith(StructurePlan.RooftopSubjectPrefix, StringComparison.Ordinal)) return Kind.RooftopProp;
            if (subject.StartsWith("soil-", StringComparison.Ordinal)) return Kind.Soil;
            switch (subject)
            {
                case "edge-left":
                case "basement-edge-left":
                    return Kind.LeftEdge;
                case "edge-right":
                case "basement-edge-right":
                    return Kind.RightEdge;
                case "roof":
                case "roof-left":
                case "roof-right":
                case "parapet-left":
                case "parapet-right":
                    return Kind.Solid;
                case "lobby-door-left":
                case "lobby-door-right":
                    return Kind.Door;
                case "subway-tunnel-lamp":
                case "subway-tunnel-edge-left":
                case "subway-tunnel-edge-right":
                    return Kind.WallOverlay;
                default:
                    // floor, basement, ruins, sky-lobby, subway-tunnel and the lobby-N-wall sprites.
                    return Kind.BackWall;
            }
        }

        /// <summary>One row being added: its level, its floor and top y, and where its sprites live.</summary>
        readonly struct Row
        {
            readonly int index;
            readonly float floorY;
            readonly float topY;
            readonly ChunkAccumulator into;
            readonly AtlasCatalog catalog;
            readonly int atlas;
            readonly IReadOnlyList<(int from, int to)>? slabGaps;

            public Row(int level, ChunkAccumulator into, IReadOnlyList<(int from, int to)>? slabGaps)
            {
                this.slabGaps = slabGaps;
                index = WorldMap.LevelIndex(level);
                floorY = WorldMap.FloorY(level);
                topY = floorY + WorldMap.FloorHeight;
                this.into = into;
                catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
                atlas = catalog.Find(Prefix + "floor/day").Atlas;
            }

            /// <summary>The width in art pixels of a lobby or rooftop piece, whose sprite is subject/day in its own atlas (cached by PropGeometry).</summary>
            public int PropWidth(StructurePiece piece) => PropGeometry.StructurePropWidth(piece.Subject, catalog);

            public int SpriteWidth(StructurePiece piece)
            {
                var sprite = catalog.Find(Prefix + piece.Subject + "/day");
                return sprite.IsNone ? 0 : catalog.PixelsOf(sprite).W;
            }

            /// <summary>A flat box at z with the piece's sprite facing the camera.</summary>
            public void Flat(StructurePiece piece, float z)
            {
                var (day, night, minX, maxX, minY, maxY) = Place(piece);
                Add(new Vec3(minX, minY, z), new Vec3(maxX, maxY, z), day, night, WallSide);
            }

            /// <summary>A closed box from the building front to z = 3 with the piece's sprite on its front.</summary>
            public void Solid(StructurePiece piece, uint side)
            {
                var (day, night, minX, maxX, minY, maxY) = Place(piece);
                Add(new Vec3(minX, minY, BuildingFrontZ), new Vec3(maxX, maxY, BackZ), day, night, side);
            }

            /// <summary>
            /// An edge wall with a doorway through the corridor in front of the units (BuildingFrontZ to
            /// FrontZ), from the slab's top to the top of the door's opening: people walk through it
            /// between the lobby and the street. The wall behind the corridor stays whole.
            /// </summary>
            public void Doorway(StructurePiece edge, StructurePiece door)
            {
                var (day, night, minX, maxX, minY, maxY) = Place(edge);
                var doorTop = Place(door).maxY;
                var openingTop = Math.Min(maxY, doorTop - DoorFrame * Px);
                var openingBottom = floorY + SlabThickness;
                Add(new Vec3(minX, minY, FrontZ), new Vec3(maxX, maxY, BackZ), day, night, WallSide);
                Add(new Vec3(minX, openingTop, BuildingFrontZ), new Vec3(maxX, maxY, FrontZ), BoxInstance.NoSprite, BoxInstance.NoSprite, WallSide);
                Add(new Vec3(minX, minY, BuildingFrontZ), new Vec3(maxX, openingBottom, FrontZ), BoxInstance.NoSprite, BoxInstance.NoSprite, SlabSide);
            }

            /// <summary>The slab under a built run: the bottom 5 art pixels of the row, showing the bottom of the sprite.</summary>
            public void Slab(float fromX, float toX, string subject)
            {
                var (day, night) = Sprites(subject);
                if (slabGaps != null)
                {
                    // An index loop: foreach over the interface would box the enumerator for every slab.
                    for (var i = 0; i < slabGaps.Count; i++)
                    {
                        var (gapFrom, gapTo) = slabGaps[i];
                        if (gapTo <= fromX || gapFrom >= toX) continue;
                        if (gapFrom > fromX) Add(new Vec3(fromX, floorY, BuildingFrontZ), new Vec3(gapFrom, floorY + SlabThickness, BackZ), day, night, SlabSide);
                        fromX = Math.Max(fromX, gapTo);
                    }
                    if (toX <= fromX) return;
                }
                Add(new Vec3(fromX, floorY, BuildingFrontZ), new Vec3(toX, floorY + SlabThickness, BackZ), day, night, SlabSide);
            }

            public void Quad(StructurePiece piece, float z)
            {
                var sprite = catalog.Find(Prefix + piece.Subject + "/day");
                if (sprite.IsNone) return;
                var (_, _, minX, maxX, minY, maxY) = Place(piece);
                var quad = new QuadInstance
                {
                    Origin = new Vec3(minX, minY, z),
                    Size = new Vec2(maxX - minX, maxY - minY),
                    Sprite = sprite.Index,
                    Tint = White,
                };
                into.AddQuad(index, sprite.Atlas, ChunkBatch.LayerQuad, quad);
            }

            /// <summary>The soil as a face at the building front over the row, beside the openings; it reaches past the site and splits at its edges so the tiles line up with the web.</summary>
            public void Soil(string subject, List<(float from, float to)> openings)
            {
                var (day, night) = Sprites(subject);
                openings.Sort((a, b) => a.from.CompareTo(b.from));
                var x = -SideReach;
                foreach (var (from, to) in openings)
                {
                    SoilSpan(x, from, day, night);
                    x = Math.Max(x, to);
                }
                SoilSpan(x, WorldMap.Columns + SideReach, day, night);
            }

            void SoilSpan(float from, float to, uint day, uint night)
            {
                // Split at 0 and at the site's right edge.
                SoilPart(from, Math.Min(to, 0f), day, night);
                SoilPart(Math.Max(from, 0f), Math.Min(to, WorldMap.Columns), day, night);
                SoilPart(Math.Max(from, WorldMap.Columns), to, day, night);
            }

            void SoilPart(float from, float to, uint day, uint night)
            {
                if (to - from < 1e-4f) return;
                Add(new Vec3(from, floorY, BuildingFrontZ), new Vec3(to, topY, BuildingFrontZ), day, night, WallSide);
            }

            /// <summary>Bedrock under the lowest level, down to the camera's bottom limit.</summary>
            public void Bedrock()
            {
                var (day, night) = Sprites("bedrock");
                var parts = new[] { (-SideReach, 0f), (0f, (float)WorldMap.Columns), ((float)WorldMap.Columns, WorldMap.Columns + SideReach) };
                foreach (var (from, to) in parts)
                {
                    Add(new Vec3(from, WorldMap.BedrockY, BuildingFrontZ), new Vec3(to, floorY, BackZ), day, night, BedrockSide);
                }
            }

            void Add(Vec3 min, Vec3 max, uint day, uint night, uint side)
            {
                var box = new BoxInstance
                {
                    Min = min,
                    Max = max,
                    BackSprite = day,
                    NightSprite = night,
                    SideColor = side,
                    Flags = BoxInstance.ClosedSolid | (day == BoxInstance.NoSprite ? 0u : FrontSprite),
                };
                into.AddBox(index, atlas, ChunkBatch.LayerBox, box);
            }

            (uint day, uint night) Sprites(string subject)
            {
                var day = catalog.Find(Prefix + subject + "/day");
                var night = catalog.Find(Prefix + subject + "/night");
                if (day.IsNone) return (BoxInstance.NoSprite, BoxInstance.NoSprite);
                return (day.Index, night.IsNone ? day.Index : night.Index);
            }

            /// <summary>The piece's sprites and world rectangle: Width or the sprite width wide, the sprite height tall, hanging from Y or standing on it.</summary>
            (uint day, uint night, float minX, float maxX, float minY, float maxY) Place(StructurePiece piece)
            {
                var (day, night) = Sprites(piece.Subject);
                var size = day == BoxInstance.NoSprite ? new PixelRect(0, 0, Metrics.TileWidth, Metrics.FloorHeight) : catalog.PixelsOf(catalog.Find(Prefix + piece.Subject + "/day"));
                var width = piece.Width ?? size.W;
                var topPx = piece.AnchorBottom ? piece.Y - size.H : piece.Y;
                var maxY = topY - topPx * Px;
                return (day, night, piece.X * Px, (piece.X + width) * Px, maxY - size.H * Px, maxY);
            }
        }
    }
}

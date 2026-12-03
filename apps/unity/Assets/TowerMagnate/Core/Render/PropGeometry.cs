using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Props as quads: the furniture, overlays and curtains of a furnished room (Interior.Place), and
    /// the lobby and rooftop props of the structure plan. Each prop is one QuadInstance at the depth
    /// of its class, between the open front of the room (z = 0) and its back wall (z = 3), so the
    /// furniture moves against the back wall as the camera pans. The props of a room take the room's
    /// shade. Simulation thread; each thread keeps its own caches, so a rebuild of known rooms makes
    /// no new placements or sprite ids. A room's quads are kept for every state it has been drawn in,
    /// so a room going from open to closed and back finds both.
    /// </summary>
    public static class PropGeometry
    {
        const float Px = WorldMap.ArtPixel;
        /// <summary>Shutters and grime cover the whole room from just behind its open front.</summary>
        const float OverlayZ = 0.1f;

        static readonly uint White = BoxInstance.Rgba(255, 255, 255);

        /// <summary>Rooftop props by kind: the big penthouse and tanks stand back, vents and dishes near the roof edge.</summary>
        static readonly Dictionary<string, float> RooftopDepths = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            { "vent", 1.5f },
            { "dish", 1.7f },
            { "air-conditioner", 1.8f },
            { "air-conditioner-bank", 2.0f },
            { "stack", 2.1f },
            { "water-tank", 2.2f },
            { "antenna", 2.3f },
            { "penthouse", 2.5f },
        };

        sealed class Caches
        {
            public AtlasCatalog? Catalog;
            /// <summary>Each furnished room by spec and seed, with its quads in every state drawn so far.</summary>
            public readonly Dictionary<(InteriorSpec spec, uint seed), Dictionary<string, FurnishedRoom>> Rooms =
                new Dictionary<(InteriorSpec, uint), Dictionary<string, FurnishedRoom>>();
            /// <summary>The day sprite, size and depth of each lobby and rooftop subject, such as "lobby/sofa".</summary>
            public readonly Dictionary<string, Subject> Subjects = new Dictionary<string, Subject>(StringComparer.Ordinal);
        }

        readonly struct Subject
        {
            public readonly SpriteRef Sprite;
            public readonly int Width, Height;
            public readonly float Z;

            public Subject(SpriteRef sprite, int width, int height, float z)
            {
                Sprite = sprite;
                Width = width;
                Height = height;
                Z = z;
            }
        }

        /// <summary>The quads of one atlas of a furnished room in a state, relative to the room's bottom-left corner.</summary>
        internal sealed class RoomQuads
        {
            public int Atlas;
            public QuadInstance[] Quads = Array.Empty<QuadInstance>();
            public Vec3 Min, Max;
        }

        /// <summary>
        /// A furnished room in one state: the shade over its box and props (Interior.ShadeOf) and its
        /// props as quads. Made once per room and state and kept, so a rebuild reuses it.
        /// </summary>
        public sealed class FurnishedRoom
        {
            internal FurnishedRoom(uint shade, RoomQuads[] quads)
            {
                Shade = shade;
                Quads = quads;
            }

            /// <summary>Packed as BoxInstance.Shade; 0 for none.</summary>
            public uint Shade { get; }

            internal RoomQuads[] Quads { get; }
        }

        [ThreadStatic] static Caches? caches;

        /// <summary>
        /// Rooms kept per thread before the cache starts over: more than the furnished rooms of the
        /// 15k-unit save, so no tower refills it on every rebuild.
        /// </summary>
        public const int RoomCacheLimit = 32768;

        public static float DepthOf(PropDepth depth)
        {
            switch (depth)
            {
                case PropDepth.FloorFurniture: return 2.2f;
                case PropDepth.TallFurniture: return 1.8f;
                case PropDepth.FrontFurniture: return 1.5f;
                case PropDepth.WallProp: return 2.9f;
                case PropDepth.Curtain: return 2.9f;
                default: return OverlayZ;
            }
        }

        /// <summary>Lobby pictures hang on the wall; the reception desk stands in front, lamps and tall plants in the middle, the rest against the wall.</summary>
        public static float LobbyDepth(string kind)
        {
            if (kind.StartsWith("picture-", StringComparison.Ordinal)) return DepthOf(PropDepth.WallProp);
            switch (kind)
            {
                case "reception-desk": return DepthOf(PropDepth.FrontFurniture);
                case "plant-tall":
                case "floor-lamp": return DepthOf(PropDepth.TallFurniture);
                default: return DepthOf(PropDepth.FloorFurniture);
            }
        }

        /// <summary>The depth of a rooftop prop, 1.5 to 2.5 by kind.</summary>
        public static float RooftopDepth(string kind) => RooftopDepths.TryGetValue(kind, out var z) ? z : 2.0f;

        static Caches CachesFor(AtlasCatalog catalog)
        {
            var found = caches ??= new Caches();
            if (!ReferenceEquals(found.Catalog, catalog))
            {
                found.Catalog = catalog;
                found.Rooms.Clear();
                found.Subjects.Clear();
            }
            return found;
        }

        /// <summary>
        /// The furnished room of a unit drawn as a bare room (UnitSprites.BareRoom) in the state it is
        /// in, from the cache when it was drawn before; null for a unit drawn from fixed sprites.
        /// </summary>
        public static FurnishedRoom? RoomOf(UnitVisual unit, UnitSprites sprites, AtlasCatalog catalog)
        {
            if (!sprites.BareRoom) return null;
            var typeSpec = Interior.SpecOf(unit.Type, unit.InteriorSeed);
            if (typeSpec == null) return null;
            var spec = sprites.Buried ? Interior.Underground(typeSpec) : typeSpec;
            var state = UnitPlan.InteriorState(unit);
            var rooms = CachesFor(catalog).Rooms;
            var key = (spec, (uint)unit.InteriorSeed);
            if (!rooms.TryGetValue(key, out var states))
            {
                if (rooms.Count >= RoomCacheLimit) rooms.Clear();
                states = new Dictionary<string, FurnishedRoom>(StringComparer.Ordinal);
                rooms.Add(key, states);
            }
            if (!states.TryGetValue(state, out var room))
            {
                var placements = Interior.PlaceInState(spec, Interior.LayoutFor(spec, unit.InteriorSeed), state, catalog).ToArray();
                var shade = Interior.ShadeOf(spec, state);
                room = new FurnishedRoom(shade, QuadsOf(placements, shade));
                states.Add(state, room);
            }
            return room;
        }

        /// <summary>
        /// The furniture of a unit drawn as a bare room (UnitSprites.BareRoom), in the chunk of its
        /// lowest level, beside its box. Nothing for a unit drawn from fixed sprites.
        /// </summary>
        public static void Add(UnitVisual unit, UnitSprites sprites, ChunkAccumulator into)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            Add(unit, RoomOf(unit, sprites, catalog), into);
        }

        /// <summary>The furniture of a room found by RoomOf, at the unit's place; nothing for null.</summary>
        public static void Add(UnitVisual unit, FurnishedRoom? room, ChunkAccumulator into)
        {
            if (room == null) return;
            var index = WorldMap.LevelIndex(unit.Level);
            var floorY = WorldMap.FloorY(unit.Level);
            var quads = room.Quads;
            for (var i = 0; i < quads.Length; i++)
            {
                var atlas = quads[i];
                into.AddQuads(index, atlas.Atlas, ChunkBatch.LayerQuad, atlas.Quads, unit.X, floorY, atlas.Min, atlas.Max);
            }
        }

        /// <summary>The quads of a room's placements, by atlas, at their depths and with the room's shade.</summary>
        static RoomQuads[] QuadsOf(PropPlacement[] placements, uint shade)
        {
            var byAtlas = new List<RoomQuads>(1);
            var quads = new List<QuadInstance>();
            foreach (var group in AtlasesOf(placements))
            {
                quads.Clear();
                var min = Bounds3.Empty.Min;
                var max = Bounds3.Empty.Max;
                foreach (var placement in placements)
                {
                    if (placement.Sprite.Atlas != group) continue;
                    var quad = new QuadInstance
                    {
                        Origin = new Vec3(placement.X * Px, placement.Y * Px, DepthOf(placement.DepthClass)),
                        Size = new Vec2(placement.Width * Px, placement.Height * Px),
                        Sprite = placement.Sprite.Index,
                        Tint = shade == 0 ? White : shade,
                        Flags = (placement.FlipX ? QuadInstance.FlipX : 0u) | (shade == 0 ? 0u : QuadInstance.Shaded),
                    };
                    quads.Add(quad);
                    var top = new Vec3(quad.Origin.X + quad.Size.X, quad.Origin.Y + quad.Size.Y, quad.Origin.Z);
                    min = new Vec3(Math.Min(min.X, quad.Origin.X), Math.Min(min.Y, quad.Origin.Y), Math.Min(min.Z, quad.Origin.Z));
                    max = new Vec3(Math.Max(max.X, top.X), Math.Max(max.Y, top.Y), Math.Max(max.Z, top.Z));
                }
                byAtlas.Add(new RoomQuads { Atlas = group, Quads = quads.ToArray(), Min = min, Max = max });
            }
            return byAtlas.ToArray();
        }

        static List<int> AtlasesOf(PropPlacement[] placements)
        {
            var atlases = new List<int>(1);
            foreach (var placement in placements)
            {
                if (!atlases.Contains(placement.Sprite.Atlas)) atlases.Add(placement.Sprite.Atlas);
            }
            return atlases;
        }

        static Subject SubjectOf(string subject, AtlasCatalog catalog)
        {
            var subjects = CachesFor(catalog).Subjects;
            if (subjects.TryGetValue(subject, out var found)) return found;
            var depth = subject.StartsWith(StructurePlan.LobbySubjectPrefix, StringComparison.Ordinal)
                ? LobbyDepth(subject.Substring(StructurePlan.LobbySubjectPrefix.Length))
                : RooftopDepth(subject.Substring(StructurePlan.RooftopSubjectPrefix.Length));
            var sprite = catalog.Find(subject + "/day");
            var width = 0;
            var height = 0;
            if (!sprite.IsNone)
            {
                var size = catalog.PixelsOf(sprite);
                width = size.W;
                height = size.H;
            }
            found = new Subject(sprite, width, height, depth);
            subjects.Add(subject, found);
            return found;
        }

        /// <summary>The width in art pixels of a lobby or rooftop subject's day sprite, 0 when it has none; cached per subject.</summary>
        public static int StructurePropWidth(string subject, AtlasCatalog catalog) => SubjectOf(subject, catalog).Width;

        /// <summary>
        /// A lobby or rooftop piece of the structure plan ("lobby/sofa", "rooftop/vent") as a quad in
        /// the chunk of its row, at its depth. The piece stands on Y or hangs from it, in art pixels
        /// from the row's top; its day sprite is drawn.
        /// </summary>
        public static void AddStructureProp(int level, StructurePiece piece, ChunkAccumulator into)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var found = SubjectOf(piece.Subject, catalog);
            if (found.Sprite.IsNone) return;
            var topY = WorldMap.FloorY(level) + WorldMap.FloorHeight;
            var topPx = piece.AnchorBottom ? piece.Y - found.Height : piece.Y;
            var maxY = topY - topPx * Px;
            var quad = new QuadInstance
            {
                Origin = new Vec3(piece.X * Px, maxY - found.Height * Px, found.Z),
                Size = new Vec2(found.Width * Px, found.Height * Px),
                Sprite = found.Sprite.Index,
                Tint = White,
            };
            into.AddQuad(WorldMap.LevelIndex(level), found.Sprite.Atlas, ChunkBatch.LayerQuad, quad);
        }
    }
}

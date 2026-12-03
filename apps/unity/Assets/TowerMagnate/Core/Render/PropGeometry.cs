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
    /// no new placements or sprite ids.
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
            public readonly Dictionary<(InteriorSpec spec, uint seed, string state), RoomQuads[]> Rooms =
                new Dictionary<(InteriorSpec, uint, string), RoomQuads[]>();
            /// <summary>The day sprite and depth of each lobby and rooftop subject, such as "lobby/sofa".</summary>
            public readonly Dictionary<string, (SpriteRef sprite, float z)> Subjects = new Dictionary<string, (SpriteRef, float)>(StringComparer.Ordinal);
        }

        /// <summary>The quads of one atlas of a furnished room in a state, relative to the room's bottom-left corner.</summary>
        sealed class RoomQuads
        {
            public int Atlas;
            public QuadInstance[] Quads = Array.Empty<QuadInstance>();
            public Vec3 Min, Max;
        }

        [ThreadStatic] static Caches? caches;

        /// <summary>Rooms kept per thread before the cache starts over.</summary>
        const int RoomCacheLimit = 8192;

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
        /// The furniture of a unit drawn as a bare room (UnitSprites.BareRoom), in the chunk of its
        /// lowest level, beside its box. Nothing for a unit drawn from fixed sprites.
        /// </summary>
        public static void Add(UnitVisual unit, UnitSprites sprites, ChunkAccumulator into)
        {
            if (!sprites.BareRoom) return;
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var typeSpec = Interior.SpecOf(unit.Type, unit.InteriorSeed);
            if (typeSpec == null) return;
            var spec = sprites.Buried ? Interior.Underground(typeSpec) : typeSpec;
            var state = UnitPlan.InteriorState(unit);
            var rooms = CachesFor(catalog).Rooms;
            var key = (spec, (uint)unit.InteriorSeed, state);
            if (!rooms.TryGetValue(key, out var quads))
            {
                if (rooms.Count >= RoomCacheLimit) rooms.Clear();
                var placements = Interior.PlaceInState(spec, Interior.LayoutFor(spec, unit.InteriorSeed), state, catalog).ToArray();
                quads = QuadsOf(placements, Interior.ShadeOf(spec, state));
                rooms.Add(key, quads);
            }

            var index = WorldMap.LevelIndex(unit.Level);
            var floorY = WorldMap.FloorY(unit.Level);
            for (var i = 0; i < quads.Length; i++)
            {
                var room = quads[i];
                into.AddQuads(index, room.Atlas, ChunkBatch.LayerQuad, room.Quads, unit.X, floorY, room.Min, room.Max);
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

        /// <summary>
        /// A lobby or rooftop piece of the structure plan ("lobby/sofa", "rooftop/vent") as a quad in
        /// the chunk of its row, at its depth. The piece stands on Y or hangs from it, in art pixels
        /// from the row's top; its day sprite is drawn.
        /// </summary>
        public static void AddStructureProp(int level, StructurePiece piece, ChunkAccumulator into)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var subjects = CachesFor(catalog).Subjects;
            if (!subjects.TryGetValue(piece.Subject, out var found))
            {
                var depth = piece.Subject.StartsWith(StructurePlan.LobbySubjectPrefix, StringComparison.Ordinal)
                    ? LobbyDepth(piece.Subject.Substring(StructurePlan.LobbySubjectPrefix.Length))
                    : RooftopDepth(piece.Subject.Substring(StructurePlan.RooftopSubjectPrefix.Length));
                found = (catalog.Find(piece.Subject + "/day"), depth);
                subjects.Add(piece.Subject, found);
            }
            var (sprite, z) = found;
            if (sprite.IsNone) return;
            var size = catalog.PixelsOf(sprite);
            var topY = WorldMap.FloorY(level) + WorldMap.FloorHeight;
            var topPx = piece.AnchorBottom ? piece.Y - size.H : piece.Y;
            var maxY = topY - topPx * Px;
            var quad = new QuadInstance
            {
                Origin = new Vec3(piece.X * Px, maxY - size.H * Px, z),
                Size = new Vec2(size.W * Px, size.H * Px),
                Sprite = sprite.Index,
                Tint = White,
            };
            into.AddQuad(WorldMap.LevelIndex(level), sprite.Atlas, ChunkBatch.LayerQuad, quad);
        }
    }
}

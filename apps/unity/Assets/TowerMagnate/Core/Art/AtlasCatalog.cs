using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Every sprite id of every atlas with its frame rectangle. Immutable after Parse, so any thread may read it.
    /// </summary>
    public sealed class AtlasCatalog
    {
        const string PeopleAtlas = "people";

        /// <summary>
        /// The order of a people subject's five frames. The JSON lists them alphabetically; the people
        /// shaders and PersonLookGpu index them as the subject's stand frame plus 0 to 4.
        /// </summary>
        static readonly string[] PeopleFrameOrder = { "stand", "walk_01", "walk_02", "idle_01", "idle_02" };

        readonly AtlasFrames[] atlases;
        readonly Dictionary<string, SpriteRef> byId;
        readonly uint[][]? edgeColors;

        /// <summary>The edge color of a sprite with no opaque pixel, or of any sprite before edge colors are read: mid gray.</summary>
        public static readonly uint NoEdgeColor = BoxInstance.Rgba(0x80, 0x80, 0x80);

        AtlasCatalog(AtlasFrames[] atlases, Dictionary<string, SpriteRef> byId, uint[][]? edgeColors = null)
        {
            this.atlases = atlases;
            this.byId = byId;
            this.edgeColors = edgeColors;
        }

        public int AtlasCount => atlases.Length;

        public string AtlasName(int atlas) => atlases[atlas].Name;

        /// <summary>How many frames an atlas has, which is the length of its UV buffer.</summary>
        public int FrameCount(int atlas) => atlases[atlas].Ids.Length;

        /// <summary>The part of a sprite id before the first slash, which is its atlas name.</summary>
        public static string AtlasOf(string spriteId)
        {
            var slash = spriteId.IndexOf('/');
            return slash < 0 ? spriteId : spriteId.Substring(0, slash);
        }

        public static AtlasCatalog Parse(IReadOnlyList<(string name, string json, int width, int height)> atlases)
        {
            var frames = new AtlasFrames[atlases.Count];
            var byId = new Dictionary<string, SpriteRef>();
            for (var a = 0; a < atlases.Count; a++)
            {
                var (name, json, width, height) = atlases[a];
                var ids = new List<string>();
                var rects = new List<PixelRect>();
                var framesJson = (JObject)JObject.Parse(json)["frames"]!;
                foreach (var property in framesJson.Properties())
                {
                    var frame = property.Value["frame"]!;
                    ids.Add(property.Name);
                    rects.Add(new PixelRect((int)frame["x"]!, (int)frame["y"]!, (int)frame["w"]!, (int)frame["h"]!));
                }
                if (name == PeopleAtlas) ReorderPeople(name, ids, rects);

                var atlas = new AtlasFrames { Name = name, Width = width, Height = height, Ids = ids.ToArray(), Pixels = rects.ToArray() };
                frames[a] = atlas;
                for (var i = 0; i < atlas.Ids.Length; i++)
                {
                    if (byId.ContainsKey(atlas.Ids[i])) throw new FormatException("Duplicate sprite id " + atlas.Ids[i]);
                    byId.Add(atlas.Ids[i], new SpriteRef((ushort)a, (ushort)i));
                }
            }
            return new AtlasCatalog(frames, byId);
        }

        /// <summary>Regroups the people frames subject-major in PeopleFrameOrder; subjects keep their JSON order.</summary>
        static void ReorderPeople(string atlasName, List<string> ids, List<PixelRect> rects)
        {
            var subjects = new List<string>();
            var rectOf = new Dictionary<string, PixelRect>();
            for (var i = 0; i < ids.Count; i++)
            {
                var slash = ids[i].LastIndexOf('/');
                var subject = ids[i].Substring(0, slash);
                var frame = ids[i].Substring(slash + 1);
                if (Array.IndexOf(PeopleFrameOrder, frame) < 0) throw new FormatException("Unknown people frame " + ids[i]);
                if (!subjects.Contains(subject)) subjects.Add(subject);
                rectOf.Add(ids[i], rects[i]);
            }
            ids.Clear();
            rects.Clear();
            foreach (var subject in subjects)
            {
                foreach (var frame in PeopleFrameOrder)
                {
                    var id = subject + "/" + frame;
                    if (!rectOf.TryGetValue(id, out var rect)) throw new FormatException(atlasName + " atlas lacks " + id);
                    ids.Add(id);
                    rects.Add(rect);
                }
            }
        }

        public bool TryFind(string spriteId, out SpriteRef sprite) => byId.TryGetValue(spriteId, out sprite);

        /// <summary>The sprite, or SpriteRef.None when the id is unknown.</summary>
        public SpriteRef Find(string spriteId) => byId.TryGetValue(spriteId, out var sprite) ? sprite : SpriteRef.None;

        /// <summary>
        /// The stand frame of a people subject such as "people/shirt-man". The next four indices are
        /// walk_01, walk_02, idle_01 and idle_02.
        /// </summary>
        public SpriteRef PeopleFrames(string subject) => Find(subject + "/stand");

        /// <summary>
        /// The edge color of every frame of an atlas, by frame index, from the atlas pixels as RGBA8
        /// (red in the low byte, sRGB) in rows from the bottom up, as Texture2D.GetPixels32 gives them.
        /// A frame's edge color is the average of the opaque pixels (alpha at least 128) in its leftmost
        /// and rightmost columns that hold any; NoEdgeColor for a frame with none.
        /// </summary>
        public uint[] EdgeColorsOf(int atlas, ReadOnlySpan<uint> pixels)
        {
            var frames = atlases[atlas];
            if (pixels.Length < frames.Width * frames.Height) throw new ArgumentException("Atlas " + frames.Name + " needs " + frames.Width * frames.Height + " pixels", nameof(pixels));
            var colors = new uint[frames.Pixels.Length];
            for (var i = 0; i < colors.Length; i++)
            {
                var frame = frames.Pixels[i];
                long r = 0, g = 0, b = 0, count = 0;
                var left = -1;
                for (var column = 0; column < frame.W && left < 0; column++)
                {
                    if (SumColumn(pixels, frames, frame, column, ref r, ref g, ref b, ref count)) left = column;
                }
                for (var column = frame.W - 1; column > left && left >= 0; column--)
                {
                    if (SumColumn(pixels, frames, frame, column, ref r, ref g, ref b, ref count)) break;
                }
                colors[i] = count == 0
                    ? NoEdgeColor
                    : BoxInstance.Rgba((byte)((r + count / 2) / count), (byte)((g + count / 2) / count), (byte)((b + count / 2) / count));
            }
            return colors;
        }

        /// <summary>Adds the opaque pixels of one frame column to the sums; whether it had any.</summary>
        static bool SumColumn(ReadOnlySpan<uint> pixels, AtlasFrames atlas, PixelRect frame, int column, ref long r, ref long g, ref long b, ref long count)
        {
            var found = false;
            var x = frame.X + column;
            for (var row = 0; row < frame.H; row++)
            {
                // Frame rows count down from the top; the pixel rows count up from the bottom.
                var pixel = pixels[(atlas.Height - 1 - (frame.Y + row)) * atlas.Width + x];
                if ((pixel >> 24) < 128) continue;
                r += pixel & 0xFF;
                g += (pixel >> 8) & 0xFF;
                b += (pixel >> 16) & 0xFF;
                count++;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// The same catalog with the edge colors of each atlas (EdgeColorsOf), by atlas then frame
        /// index. Made once at load, before the host starts, so the catalog stays immutable.
        /// </summary>
        public AtlasCatalog WithEdgeColors(uint[][] perAtlas)
        {
            if (perAtlas == null) throw new ArgumentNullException(nameof(perAtlas));
            if (perAtlas.Length != atlases.Length) throw new ArgumentException("Need edge colors for " + atlases.Length + " atlases", nameof(perAtlas));
            for (var a = 0; a < perAtlas.Length; a++)
            {
                if (perAtlas[a].Length != atlases[a].Ids.Length) throw new ArgumentException("Atlas " + atlases[a].Name + " needs " + atlases[a].Ids.Length + " edge colors", nameof(perAtlas));
            }
            return new AtlasCatalog(atlases, byId, perAtlas);
        }

        /// <summary>The color of a sprite's edge columns (EdgeColorsOf); NoEdgeColor without edge colors or for SpriteRef.None.</summary>
        public uint EdgeColor(SpriteRef sprite) =>
            edgeColors == null || sprite.IsNone ? NoEdgeColor : edgeColors[sprite.Atlas][sprite.Index];

        public PixelRect PixelsOf(SpriteRef sprite) => atlases[sprite.Atlas].Pixels[sprite.Index];

        public string IdOf(SpriteRef sprite) => atlases[sprite.Atlas].Ids[sprite.Index];

        /// <summary>
        /// The frame as UVs for a bottom-left texture origin (v flipped from the packer's top-left y), pulled half a
        /// texel inside every edge so bilinear taps never reach a neighbor frame.
        /// </summary>
        public (float U0, float V0, float U1, float V1) UvRect(SpriteRef sprite)
        {
            var atlas = atlases[sprite.Atlas];
            var p = atlas.Pixels[sprite.Index];
            var u0 = (p.X + 0.5f) / atlas.Width;
            var u1 = (p.X + p.W - 0.5f) / atlas.Width;
            var v0 = 1f - (p.Y + p.H - 0.5f) / atlas.Height;
            var v1 = 1f - (p.Y + 0.5f) / atlas.Height;
            return (u0, v0, u1, v1);
        }
    }
}

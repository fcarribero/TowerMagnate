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

        AtlasCatalog(AtlasFrames[] atlases, Dictionary<string, SpriteRef> byId)
        {
            this.atlases = atlases;
            this.byId = byId;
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

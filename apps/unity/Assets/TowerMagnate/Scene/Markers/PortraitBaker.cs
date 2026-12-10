using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Bakes the pixel art the UI shows: a person standing (the idle_01 frame of their five tinted
    /// layers, as the web's drawPortrait) and the vehicle parked in a space (one sprite), each into a
    /// small point-filtered RenderTexture, a whole number of pixels per art pixel. The bake is one
    /// draw of PortraitBlit.shader, which shares the people shader's layer code, so a portrait has
    /// the colors the tower draws the person with (without the tower's light and the stress tint).
    /// Bakes are cached by person (or sprite) and size, with the look they were baked from, and the
    /// 64 most recently used are kept. A portrait on screen pins its texture, and the cache never
    /// lets a pinned texture go: past 64 pinned portraits (a full cinema's audience) it holds more
    /// for as long as they show, so no portrait on screen is baked twice. Main thread only, and only
    /// when a portrait shows or its look or size changed, never per frame. The UI calls Clear when
    /// the UI scale changes; Clear moves Generation, and so does a new bake of a person at another
    /// size or look, so a portrait on screen knows to ask again.
    /// </summary>
    public sealed class PortraitBaker : MonoBehaviour
    {
        public const int Capacity = 64;

        /// <summary>The stand frame of a look plus 3 is idle_01, the web's portrait pose.</summary>
        public const int PortraitFrame = 3;

        const string ShaderName = "Hidden/TowerMagnate/PortraitBlit";
        const string PeopleAtlas = "people";

        static readonly int PortraitLookId = Shader.PropertyToID("_PortraitLook");
        static readonly int PortraitArtId = Shader.PropertyToID("_PortraitArt");
        static readonly int PortraitModeId = Shader.PropertyToID("_PortraitMode");
        static readonly int PortraitFrameId = Shader.PropertyToID("_PortraitFrame");
        static readonly int PortraitSpriteId = Shader.PropertyToID("_PortraitSprite");
        static readonly int PortraitFlipId = Shader.PropertyToID("_PortraitFlip");
        static readonly int UvRectsId = Shader.PropertyToID("_UvRects");
        static readonly int AtlasId = Shader.PropertyToID("_Atlas");
        static readonly int AtlasTexelId = Shader.PropertyToID("_AtlasTexel");

        readonly Dictionary<Key, LinkedListNode<Entry>> entries = new Dictionary<Key, LinkedListNode<Entry>>();
        /// <summary>Most recently used first.</summary>
        readonly LinkedList<Entry> order = new LinkedList<Entry>();
        readonly PersonLookGpu[] lookData = new PersonLookGpu[1];
        /// <summary>Textures shown on screen, with the number of portraits showing each.</summary>
        readonly Dictionary<Texture, int> pins = new Dictionary<Texture, int>();
        AtlasLibrary? atlases;
        Material? material;
        GraphicsBuffer? lookBuffer;
        MaterialPropertyBlock? block;
        int peopleAtlas = -1;

        readonly struct Key : IEquatable<Key>
        {
            /// <summary>The person id ("p12"), or null for a sprite.</summary>
            readonly string? person;
            readonly int sprite;
            readonly int factor;

            public Key(string? person, int sprite, int factor)
            {
                this.person = person;
                this.sprite = sprite;
                this.factor = factor;
            }

            public bool Equals(Key other) => person == other.person && sprite == other.sprite && factor == other.factor;

            public override bool Equals(object? other) => other is Key key && Equals(key);

            public override int GetHashCode() => ((person?.GetHashCode() ?? 0) * 397 ^ sprite) * 397 ^ factor;
        }

        sealed class Entry
        {
            public Key Key;
            public PersonLookGpu Look;
            public bool Flip;
            public RenderTexture Texture = null!;
        }

        /// <summary>Portraits in the cache.</summary>
        public int Count => entries.Count;

        /// <summary>Test hook: the GPU bakes made so far (a cache hit makes none).</summary>
        public int Bakes { get; private set; }

        /// <summary>Moves on each Clear and each new texture for a cached person: a portrait shown before may have lost its texture.</summary>
        public int Generation { get; private set; }

        /// <summary>Gives the baker the atlases. Call once, right after AddComponent.</summary>
        public void Init(AtlasLibrary atlases)
        {
            this.atlases = atlases ?? throw new ArgumentNullException(nameof(atlases));
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName };
            lookBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<PersonLookGpu>());
            block = new MaterialPropertyBlock();
            var catalog = atlases.Catalog;
            for (var index = 0; index < catalog.AtlasCount; index++)
            {
                if (catalog.AtlasName(index) == PeopleAtlas) peopleAtlas = index;
            }
            if (peopleAtlas < 0) throw new InvalidOperationException("The " + PeopleAtlas + " atlas is missing");
        }

        /// <summary>
        /// The portrait of a person with a look (PersonWindowModel.PortraitLook), pixelsPerArtPixel
        /// texture pixels per art pixel: round(12 × scaleX) by round(24 × scaleY) art pixels. From the
        /// cache when the person was baked at this size with this look.
        /// </summary>
        public Texture Bake(string personId, in PersonLookGpu look, int pixelsPerArtPixel)
        {
            if (personId == null) throw new ArgumentNullException(nameof(personId));
            var key = new Key(personId, -1, CheckedFactor(pixelsPerArtPixel));
            if (entries.TryGetValue(key, out var node) && SameLook(node.Value.Look, look))
            {
                Touch(node);
                return node.Value.Texture;
            }
            var width = (int)Math.Round(PersonLook.FrameWidth * look.scaleX, MidpointRounding.AwayFromZero);
            var height = (int)Math.Round(PersonLook.FrameHeight * look.scaleY, MidpointRounding.AwayFromZero);
            var entry = Take(key, node, Math.Max(1, width), Math.Max(1, height), pixelsPerArtPixel);
            entry.Look = look;
            lookData[0] = look;
            Draw(entry.Texture, peopleAtlas, 0f, width, height, PersonLook.FrameWidth, PersonLook.FrameHeight, 0, false, true);
            return entry.Texture;
        }

        /// <summary>One sprite of any atlas (the parked vehicle), mirrored when flipX, at its own pixel size.</summary>
        public Texture BakeSprite(SpriteRef sprite, bool flipX, int pixelsPerArtPixel)
        {
            if (sprite.IsNone) throw new ArgumentException("No sprite", nameof(sprite));
            var key = new Key(null, sprite.Atlas << 16 | sprite.Index, CheckedFactor(pixelsPerArtPixel));
            if (entries.TryGetValue(key, out var node) && node.Value.Flip == flipX)
            {
                Touch(node);
                return node.Value.Texture;
            }
            var size = Library.Catalog.PixelsOf(sprite);
            var entry = Take(key, node, size.W, size.H, pixelsPerArtPixel);
            entry.Flip = flipX;
            Draw(entry.Texture, sprite.Atlas, 1f, size.W, size.H, size.W, size.H, sprite.Index, flipX, false);
            return entry.Texture;
        }

        /// <summary>True while the texture is a bake in the cache (not evicted or cleared).</summary>
        public bool Holds(Texture texture)
        {
            if (texture == null) return false;
            foreach (var entry in order)
            {
                if (entry.Texture == texture) return true;
            }
            return false;
        }

        /// <summary>A portrait shows the texture: the cache keeps it until every portrait showing it unpins it.</summary>
        public void Pin(Texture texture)
        {
            if (texture == null) return;
            pins.TryGetValue(texture, out var count);
            pins[texture] = count + 1;
        }

        /// <summary>A portrait no longer shows the texture.</summary>
        public void Unpin(Texture texture)
        {
            if (texture == null || !pins.TryGetValue(texture, out var count)) return;
            if (count <= 1) pins.Remove(texture);
            else pins[texture] = count - 1;
        }

        /// <summary>Drops every bake, pinned or not: the UI scale changed, and every portrait bakes again at its new size.</summary>
        public void Clear()
        {
            foreach (var entry in order) DestroyTexture(entry.Texture);
            order.Clear();
            entries.Clear();
            pins.Clear();
            Generation++;
        }

        AtlasLibrary Library => atlases ?? throw new InvalidOperationException("PortraitBaker.Init was not called");

        static int CheckedFactor(int pixelsPerArtPixel)
        {
            if (pixelsPerArtPixel < 1) throw new ArgumentOutOfRangeException(nameof(pixelsPerArtPixel), pixelsPerArtPixel, "at least 1");
            return pixelsPerArtPixel;
        }

        static bool SameLook(in PersonLookGpu a, in PersonLookGpu b) =>
            a.skin == b.skin && a.hair == b.hair && a.shirt == b.shirt && a.pants == b.pants && a.scaleX == b.scaleX && a.scaleY == b.scaleY
            && a.pantsFrame == b.pantsFrame && a.shirtFrame == b.shirtFrame && a.skinFrame == b.skinFrame && a.hairFrame == b.hairFrame && a.fixedFrame == b.fixedFrame;

        void Touch(LinkedListNode<Entry> node)
        {
            if (node != order.First)
            {
                order.Remove(node);
                order.AddFirst(node);
            }
        }

        /// <summary>
        /// The entry to bake into, at the front: the old one of the key when its texture has the size,
        /// else a new texture, after the least recently used entry left when the cache is full.
        /// </summary>
        Entry Take(Key key, LinkedListNode<Entry>? node, int artWidth, int artHeight, int factor)
        {
            var width = artWidth * factor;
            var height = artHeight * factor;
            if (node != null)
            {
                Touch(node);
                var kept = node.Value;
                if (kept.Texture.width == width && kept.Texture.height == height) return kept;
                pins.Remove(kept.Texture);
                DestroyTexture(kept.Texture);
                kept.Texture = NewTexture(width, height);
                Generation++;
                return kept;
            }
            if (entries.Count >= Capacity)
            {
                // The least recently used texture no portrait shows.
                for (var last = order.Last; last != null; last = last.Previous)
                {
                    if (pins.ContainsKey(last.Value.Texture)) continue;
                    order.Remove(last);
                    entries.Remove(last.Value.Key);
                    DestroyTexture(last.Value.Texture);
                    break;
                }
            }
            var entry = new Entry { Key = key, Texture = NewTexture(width, height) };
            entries[key] = order.AddFirst(entry);
            return entry;
        }

        static RenderTexture NewTexture(int width, int height)
        {
            var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Portrait",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
            };
            texture.Create();
            return texture;
        }

        static void DestroyTexture(RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            Destroy(texture);
        }

        void Draw(RenderTexture target, int atlas, float mode, int artWidth, int artHeight, int sourceWidth, int sourceHeight, int sprite, bool flip, bool person)
        {
            var library = Library;
            var texture = library.Texture(atlas);
            var properties = block!;
            properties.Clear();
            properties.SetBuffer(UvRectsId, library.UvRects(atlas));
            properties.SetTexture(AtlasId, texture);
            properties.SetVector(AtlasTexelId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            properties.SetBuffer(PortraitLookId, lookBuffer!);
            properties.SetVector(PortraitArtId, new Vector4(artWidth, artHeight, sourceWidth, sourceHeight));
            properties.SetFloat(PortraitModeId, mode);
            properties.SetFloat(PortraitFrameId, PortraitFrame);
            properties.SetFloat(PortraitSpriteId, sprite);
            properties.SetFloat(PortraitFlipId, flip ? 1f : 0f);
            using var command = new CommandBuffer { name = "PortraitBaker" };
            if (person) command.SetBufferData(lookBuffer!, lookData);
            command.SetRenderTarget(target);
            command.ClearRenderTarget(false, true, Color.clear);
            command.DrawProcedural(Matrix4x4.identity, material!, 0, MeshTopology.Triangles, 3, 1, properties);
            Graphics.ExecuteCommandBuffer(command);
            Bakes++;
        }

        void OnDestroy()
        {
            foreach (var entry in order) DestroyTexture(entry.Texture);
            order.Clear();
            entries.Clear();
            pins.Clear();
            lookBuffer?.Dispose();
            lookBuffer = null;
            if (material != null) Destroy(material);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The art atlases loaded from StreamingAssets/Art: one non-readable sRGB bilinear clamped texture and one
    /// StructuredBuffer of frame UV rects (float4 u0, v0, u1, v1) per atlas. No Unity Sprite objects.
    /// The catalog carries the edge color of every frame, read from the pixels before the textures
    /// are made non-readable.
    /// </summary>
    public sealed class AtlasLibrary : IDisposable
    {
        readonly Texture2D[] textures;
        readonly GraphicsBuffer[] uvRects;
        bool disposed;

        AtlasLibrary(AtlasCatalog catalog, Texture2D[] textures, GraphicsBuffer[] uvRects)
        {
            Catalog = catalog;
            this.textures = textures;
            this.uvRects = uvRects;
        }

        public AtlasCatalog Catalog { get; }

        /// <summary>Milliseconds LoadFromStreamingAssets took in all.</summary>
        public double LoadMs { get; private set; }

        /// <summary>Of LoadMs, the milliseconds spent reading the edge colors (GetPixels32) and making the textures non-readable.</summary>
        public double EdgeColorsMs { get; private set; }

        public Texture2D Texture(int atlas) => textures[atlas];

        /// <summary>The frame UV rects of an atlas, indexed by SpriteRef.Index.</summary>
        public GraphicsBuffer UvRects(int atlas) => uvRects[atlas];

        /// <summary>Loads every .png in StreamingAssets/Art that has a .json beside it.</summary>
        public static AtlasLibrary LoadFromStreamingAssets()
        {
            var started = Stopwatch.GetTimestamp();
            var directory = Path.Combine(Application.streamingAssetsPath, "Art");
            var pngs = Directory.GetFiles(directory, "*.png");
            Array.Sort(pngs, StringComparer.Ordinal);

            var textures = new List<Texture2D>();
            var buffers = new List<GraphicsBuffer>();
            try
            {
                var sources = new List<(string name, string json, int width, int height)>();
                foreach (var png in pngs)
                {
                    var jsonPath = Path.ChangeExtension(png, ".json");
                    if (!File.Exists(jsonPath)) continue;
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false)
                    {
                        name = Path.GetFileNameWithoutExtension(png),
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear
                    };
                    textures.Add(texture);
                    // Kept readable until the edge colors are read below.
                    if (!texture.LoadImage(File.ReadAllBytes(png), false))
                        throw new InvalidDataException("Could not decode " + png);
                    sources.Add((texture.name, File.ReadAllText(jsonPath), texture.width, texture.height));
                }

                var parsed = AtlasCatalog.Parse(sources);
                var edgeStarted = Stopwatch.GetTimestamp();
                var edgeColors = new uint[parsed.AtlasCount][];
                for (var a = 0; a < edgeColors.Length; a++)
                {
                    var pixels = textures[a].GetPixels32();
                    edgeColors[a] = parsed.EdgeColorsOf(a, MemoryMarshal.Cast<Color32, uint>(pixels.AsSpan()));
                    // Uploads the pixels again and drops the CPU copy, so the texture is non-readable.
                    textures[a].Apply(false, true);
                }
                var edgeEnded = Stopwatch.GetTimestamp();
                var catalog = parsed.WithEdgeColors(edgeColors);
                for (var a = 0; a < catalog.AtlasCount; a++) buffers.Add(CreateUvBuffer(catalog, a));
                return new AtlasLibrary(catalog, textures.ToArray(), buffers.ToArray())
                {
                    LoadMs = Millis(Stopwatch.GetTimestamp() - started),
                    EdgeColorsMs = Millis(edgeEnded - edgeStarted),
                };
            }
            catch
            {
                foreach (var buffer in buffers) buffer.Dispose();
                foreach (var texture in textures) Object.Destroy(texture);
                throw;
            }
        }

        static double Millis(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        static GraphicsBuffer CreateUvBuffer(AtlasCatalog catalog, int atlas)
        {
            var count = catalog.FrameCount(atlas);
            var data = new Vector4[count];
            for (var i = 0; i < count; i++)
            {
                var uv = catalog.UvRect(new SpriteRef((ushort)atlas, (ushort)i));
                data[i] = new Vector4(uv.U0, uv.V0, uv.U1, uv.V1);
            }
            var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Math.Max(count, 1), 16);
            buffer.SetData(data);
            return buffer;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var buffer in uvRects) buffer.Dispose();
            foreach (var texture in textures) Object.Destroy(texture);
        }
    }
}

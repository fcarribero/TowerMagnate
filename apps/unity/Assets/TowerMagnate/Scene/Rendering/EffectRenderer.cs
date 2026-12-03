using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Draws the event effects with TowerQuad.shader. The looping ones (fire, smoke, roaches, the
    /// wedding bell) come from the frame as animated quads and are uploaded when a frame carries a new
    /// people fill; the shader steps their frames on _AnimMs. The one-off ones (bomb blasts, the
    /// helicopter and its water, Santa) start from engine events on the main thread and are kept in
    /// TransientEffects; Advance places them each rendered frame on the animation clock. Blasts and
    /// water are on their level at EffectRecord.Z; the helicopter and Santa fly on the sky layer at
    /// EffectRecord.SkyZ, on the camera's ray through their place on the tower front and scaled by
    /// CityLayout.PlaneScale, so they keep their art size and place on screen and the tower hides them.
    /// At most three draws: the loops of the effects atlas, those of the events atlas, the transients.
    /// Nothing allocates in a steady frame.
    /// </summary>
    public sealed class EffectRenderer : MonoBehaviour
    {
        const string ShaderName = "TowerMagnate/TowerQuad";
        const int FirstCapacity = 64;

        static readonly int InstancesId = Shader.PropertyToID("_Instances");
        static readonly int UvRectsId = Shader.PropertyToID("_UvRects");
        static readonly int AtlasId = Shader.PropertyToID("_Atlas");
        static readonly int AtlasTexelId = Shader.PropertyToID("_AtlasTexel");
        static readonly int QuadStride = Marshal.SizeOf<QuadInstance>();

        /// <summary>The effects sit anywhere over the site, and the sky ones up to the sky layer and well past the sides.</summary>
        static readonly Bounds WorldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 200f, EffectRecord.SkyZ / 2f), new Vector3(8000f, 8000f, EffectRecord.SkyZ + 20f));

        /// <summary>One instanced draw over one atlas.</summary>
        sealed class Layer
        {
            /// <summary>Made in Init: Unity does not allow it in a MonoBehaviour's field initializers.</summary>
            public readonly MaterialPropertyBlock Block;
            public GraphicsBuffer? Buffer;
            public int Count;

            public Layer()
            {
                Block = new MaterialPropertyBlock();
            }

            public void Bind(AtlasLibrary atlases, int atlas)
            {
                var texture = atlases.Texture(atlas);
                Block.SetBuffer(UvRectsId, atlases.UvRects(atlas));
                Block.SetTexture(AtlasId, texture);
                Block.SetVector(AtlasTexelId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            }

            public void Upload(QuadInstance[] quads, int start, int count)
            {
                if (Buffer == null || Buffer.count < count)
                {
                    var capacity = Math.Max(Buffer?.count ?? FirstCapacity, FirstCapacity);
                    while (capacity < count) capacity *= 2;
                    Buffer?.Dispose();
                    Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, QuadStride);
                    Block.SetBuffer(InstancesId, Buffer);
                }
                if (count > 0) Buffer.SetData(quads, start, 0, count);
                Count = count;
            }

            public void Dispose()
            {
                Buffer?.Dispose();
                Buffer = null;
            }
        }

        Layer effectLoops = null!;
        Layer eventLoops = null!;
        Layer transients = null!;
        readonly TransientEffects running = new TransientEffects();
        readonly List<SpritePlacement> placements = new List<SpritePlacement>();
        QuadInstance[] transientQuads = new QuadInstance[FirstCapacity];

        AtlasCatalog? catalog;
        Camera? camera;
        TowerCamera? towerCamera;
        Material? material;
        Mesh? quad;
        long uploadedFill = -1;
        int uploadedEpoch = -1;
        int towerTopLevel = 1;
        /// <summary>The water target of the last frame with a fire: the helicopter news comes once the fire is gone.</summary>
        WaterTarget? lastWater;

        /// <summary>Test hook: looping effects on the GPU.</summary>
        public int LoopCount => (effectLoops?.Count ?? 0) + (eventLoops?.Count ?? 0);

        /// <summary>Test hook: transient sprites placed by the last Advance.</summary>
        public int TransientCount => transients?.Count ?? 0;

        /// <summary>Test hook: one-off effects running.</summary>
        public int RunningCount => running.Count;

        /// <summary>Test hook: the draws issued the last time the tower camera rendered (0 to 3).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Gives the renderer its atlases and the tower camera. Call once, right after AddComponent.</summary>
        public void Init(AtlasLibrary atlases, TowerCamera tower)
        {
            catalog = atlases.Catalog;
            towerCamera = tower;
            effectLoops = new Layer();
            eventLoops = new Layer();
            transients = new Layer();
            camera = tower.GetComponent<Camera>();
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName + " (effects)", enableInstancing = false };
            quad = Meshes.UnitQuad();
            var effects = AtlasIndex(EffectFrameBuilder.EffectsAtlas);
            effectLoops.Bind(atlases, effects);
            transients.Bind(atlases, effects);
            eventLoops.Bind(atlases, AtlasIndex(EffectFrameBuilder.EventsAtlas));
            effectLoops.Upload(transientQuads, 0, 0);
            eventLoops.Upload(transientQuads, 0, 0);
            transients.Upload(transientQuads, 0, 0);
        }

        int AtlasIndex(string name)
        {
            for (var index = 0; index < catalog!.AtlasCount; index++)
            {
                if (catalog.AtlasName(index) == name) return index;
            }
            throw new InvalidOperationException("The " + name + " atlas is missing");
        }

        /// <summary>Takes the frame's looping effects when they are a new fill, and its water target and tower top. Main thread, once per taken frame.</summary>
        public void Apply(RenderFrame frame)
        {
            if (frame.TowerEpoch != uploadedEpoch)
            {
                // A new tower: nothing of the old one goes on.
                running.Clear();
                lastWater = null;
            }
            towerTopLevel = frame.TowerTopLevel;
            if (frame.Water.HasValue) lastWater = frame.Water;
            if (frame.PeopleFill == uploadedFill && frame.TowerEpoch == uploadedEpoch && frame.EffectCount == LoopCount) return;
            uploadedFill = frame.PeopleFill;
            uploadedEpoch = frame.TowerEpoch;
            effectLoops.Upload(frame.Effects, 0, frame.EffectSplit);
            eventLoops.Upload(frame.Effects, frame.EffectSplit, frame.EffectCount - frame.EffectSplit);
        }

        /// <summary>Starts the one-off effect an engine event asks for, at nowMs on the animation clock. Main thread, from SimHost.EventRaised.</summary>
        public void Receive(EngineEvent engineEvent, double nowMs) => running.Receive(engineEvent, nowMs, lastWater);

        /// <summary>
        /// Starts a one-off effect that began elapsedMs before nowMs, for the dev console and the shots: a
        /// blast over `cells`, the helicopter (dropping water on the last known fire) or Santa.
        /// </summary>
        public void Play(TransientKind kind, double nowMs, double elapsedMs, IReadOnlyList<CellRange>? cells = null)
        {
            if (kind == TransientKind.Blast && (cells == null || cells.Count == 0)) throw new ArgumentException("A blast needs cells", nameof(cells));
            running.Start(kind, nowMs - elapsedMs, cells, kind == TransientKind.Helicopter ? lastWater : null);
        }

        /// <summary>Places the running one-off effects at nowMs and uploads them. Main thread, once per rendered frame.</summary>
        public void Advance(double nowMs)
        {
            if (catalog == null || towerCamera == null) return;
            placements.Clear();
            running.Place(nowMs, towerTopLevel, placements);
            var count = placements.Count;
            if (transientQuads.Length < count)
            {
                var size = transientQuads.Length;
                while (size < count) size *= 2;
                transientQuads = new QuadInstance[size];
            }
            var center = towerCamera.Center;
            var scale = CityLayout.PlaneScale(EffectRecord.SkyZ, towerCamera.FocusDistance);
            var written = 0;
            for (var index = 0; index < count; index++)
            {
                var placement = placements[index];
                var sprite = catalog.Find(placement.Sprite);
                if (sprite.IsNone) continue;
                var pixels = catalog.PixelsOf(sprite);
                var width = pixels.W * WorldMap.ArtPixel;
                var height = pixels.H * WorldMap.ArtPixel;
                var x = placement.X * WorldMap.ArtPixel;
                if (placement.Sky)
                {
                    // The place on the tower front, pushed back along the camera's ray to the sky layer.
                    var bottom = WorldTopY - placement.Y * WorldMap.ArtPixel - height;
                    var origin = new Vec3(center.X + (x - center.X) * scale, center.Y + (bottom - center.Y) * scale, EffectRecord.SkyZ);
                    transientQuads[written++] = EffectRecord.Still(origin, new Vec2(width * scale, height * scale), sprite.Index);
                }
                else
                {
                    var levelTop = WorldMap.FloorY(placement.Level) + WorldMap.FloorHeight;
                    var origin = new Vec3(x, levelTop - placement.Y * WorldMap.ArtPixel - height, EffectRecord.Z);
                    transientQuads[written++] = EffectRecord.Still(origin, new Vec2(width, height), sprite.Index);
                }
            }
            if (written > 0 || transients.Count > 0) transients.Upload(transientQuads, 0, written);
        }

        /// <summary>The top of the world, where levelTop of the web counts its pixels down from.</summary>
        static float WorldTopY => WorldMap.FloorYOfIndex(LayoutSnapshot.LevelCount);

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            if (material == null || quad == null || effectLoops == null) return;
            DrawLayer(effectLoops, rendering);
            DrawLayer(eventLoops, rendering);
            DrawLayer(transients, rendering);
        }

        void DrawLayer(Layer layer, Camera rendering)
        {
            if (layer.Count == 0) return;
            var parameters = new RenderParams(material!)
            {
                worldBounds = WorldBounds,
                matProps = layer.Block,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, quad!, 0, layer.Count);
            LastDrawCalls++;
        }

        void OnDestroy()
        {
            effectLoops?.Dispose();
            eventLoops?.Dispose();
            transients?.Dispose();
            if (material != null) Destroy(material);
            if (quad != null) Destroy(quad);
        }
    }
}

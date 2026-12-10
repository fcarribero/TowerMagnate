using System;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The sky: the gradient by altitude (Sky.shader, camera-locked, drawn first) and the sky objects
    /// (SkyObjects.shader, one instanced draw): 700 stars at z = 2500 with the alpha of drawStars for
    /// the phase's STAR_FLOOR, the sun and the moon at z = 2000, and the 46 clouds of makeClouds at
    /// z = 1500 to 2000, drifting as driftClouds does on the animation clock and tinted by CLOUD_TINT.
    /// Every object has its place on the tower front (web pixels mapped to world units) and the shader
    /// puts it on its far plane scaled by CityLayout.PlaneScale about (AnchorX, AnchorY): it stands
    /// still on its plane, so a pan either way moves it 1 / scale as far as the tower, as the city and
    /// the hills move (they stand on y = 0 on their planes). Buffer order is far first. The sun crosses the sky from 06:00 to 20:00 and the
    /// moon from 20:00 to 06:00, each on a low arc, crossfading by the night share of the phase
    /// (SkyBodies). The weather (WeatherLook) lays the overcast color over the gradient at its alpha,
    /// hides the stars and the moon behind it (the sun stays, as on the web), fades the clouds by the cloud cover and tints them as
    /// tintClouds does. Nothing allocates in a steady frame.
    /// </summary>
    public sealed class SkyRenderer : MonoBehaviour
    {
        const string SkyShaderName = "TowerMagnate/Sky";
        const string ObjectsShaderName = "TowerMagnate/SkyObjects";
        const string SkyAtlas = "sky";
        const int MaxStops = 16;

        public const float StarZ = 2500f;
        public const float SunZ = 2000f;
        public const float CloudNearZ = 1500f;
        public const float CloudFarZ = 2000f;

        /// <summary>The world x the sky objects' places are measured from: with the camera here they show at their front place.</summary>
        public const float AnchorX = WorldMap.Columns / 2f;

        /// <summary>The world y the sky objects' places are measured from: the ground, where the city planes stand.</summary>
        public const float AnchorY = 0f;

        /// <summary>CLOUD_SPEED of skyRows.ts: art pixels per second at scale 1 (3 at 8 art pixels per tile).</summary>
        const double CloudSpeed = 4.5;
        /// <summary>driftClouds wraps a cloud past this many art pixels beyond either side of the world.</summary>
        const double CloudMargin = 300;

        const uint FlipX = 1u;
        const uint Flat = 2u;

        static readonly int SkyStopsId = Shader.PropertyToID("_SkyStops");
        static readonly int SkyLooksId = Shader.PropertyToID("_SkyLooks");
        static readonly int SkyFrontId = Shader.PropertyToID("_SkyFront");
        static readonly int SkyOvercastId = Shader.PropertyToID("_SkyOvercast");
        static readonly int SkyQuadsId = Shader.PropertyToID("_SkyQuads");
        static readonly int SkyCameraId = Shader.PropertyToID("_SkyCamera");
        static readonly int UvRectsId = Shader.PropertyToID("_UvRects");
        static readonly int AtlasId = Shader.PropertyToID("_Atlas");
        static readonly int AtlasTexelId = Shader.PropertyToID("_AtlasTexel");

        static readonly Bounds WorldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 200f, 1500f), new Vector3(40000f, 40000f, 3200f));

        /// <summary>One sky object, matched by SkyQuad in SkyObjects.shader: 32 bytes.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct SkyQuad
        {
            public Vector2 Front;
            public Vector2 Size;
            public float Z;
            public uint Sprite;
            public uint Tint;
            public uint Flags;
        }

        readonly Vector4[] stops = new Vector4[2 * MaxStops];
        Star[] stars = Array.Empty<Star>();
        Cloud[] clouds = Array.Empty<Cloud>();
        SkyQuad[] quads = Array.Empty<SkyQuad>();
        int sunIndex;
        int moonIndex;
        int firstCloud;
        /// <summary>Per cloud: its sprite size in web pixels after the integer scale.</summary>
        Vector2[] cloudPixels = Array.Empty<Vector2>();
        /// <summary>Per cloud: which of cloud-a and cloud-b it draws (by its index in makeClouds).</summary>
        int[] cloudSpriteSlot = Array.Empty<int>();

        GraphicsBuffer? buffer;
        Material? skyMaterial;
        Material? objectsMaterial;
        Mesh? quad;
        Camera? camera;
        TowerCamera? towerCamera;
        uint sunSprite;
        Vector2 sunPixels;
        uint moonSprite;
        Vector2 moonPixels;
        /// <summary>cloud-a and cloud-b, the white day sprites the phase tints.</summary>
        readonly uint[] cloudSprites = new uint[2];

        SkyPhase phase;
        bool phaseDirty = true;
        double hour = 12;
        double nowMs;
        WeatherLook? weather;
        /// <summary>The celestial cover the stars were last written with.</summary>
        float starCover = -1f;

        /// <summary>Test hook: the draws issued the last time the tower camera rendered (the gradient and the objects).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Test hook: the sun's and the moon's alpha after the last LateUpdate.</summary>
        public float SunAlpha { get; private set; }
        public float MoonAlpha { get; private set; }

        /// <summary>Gives the renderer the sky atlas and the tower camera. Call once, right after AddComponent.</summary>
        public void Init(AtlasLibrary atlases, TowerCamera tower)
        {
            towerCamera = tower;
            camera = tower.GetComponent<Camera>();
            var catalog = atlases.Catalog;
            var atlas = -1;
            for (var index = 0; index < catalog.AtlasCount; index++)
            {
                if (catalog.AtlasName(index) == SkyAtlas) atlas = index;
            }
            if (atlas < 0) throw new InvalidOperationException("The " + SkyAtlas + " atlas is missing");

            var skyShader = Shader.Find(SkyShaderName) ?? throw new InvalidOperationException("Shader " + SkyShaderName + " is missing");
            skyMaterial = new Material(skyShader) { name = SkyShaderName };
            var objectsShader = Shader.Find(ObjectsShaderName) ?? throw new InvalidOperationException("Shader " + ObjectsShaderName + " is missing");
            objectsMaterial = new Material(objectsShader) { name = ObjectsShaderName, enableInstancing = false };
            var texture = atlases.Texture(atlas);
            objectsMaterial.SetBuffer(UvRectsId, atlases.UvRects(atlas));
            objectsMaterial.SetTexture(AtlasId, texture);
            objectsMaterial.SetVector(AtlasTexelId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            quad = Meshes.UnitQuad();

            var sun = Sprite(catalog, atlas, "sky/sun/day");
            sunSprite = sun.Index;
            sunPixels = PixelSize(catalog, sun);
            var moon = Sprite(catalog, atlas, "sky/moon/night");
            moonSprite = moon.Index;
            moonPixels = PixelSize(catalog, moon);
            var cloudA = Sprite(catalog, atlas, "sky/cloud-a/day");
            var cloudB = Sprite(catalog, atlas, "sky/cloud-b/day");
            cloudSprites[0] = cloudA.Index;
            cloudSprites[1] = cloudB.Index;

            stars = SkyColors.MakeStars();
            clouds = SkyColors.MakeClouds();
            // Far first: the clouds sorted by plane z, farthest first, once, so they blend in depth
            // order after the stars (z 2500) and the sun and moon (z 2000). Ties keep makeClouds order.
            var order = new int[clouds.Length];
            var cloudKeys = new double[clouds.Length];
            for (var i = 0; i < clouds.Length; i++)
            {
                order[i] = i;
                cloudKeys[i] = -CloudZ(clouds[i]) + i * 1e-6;
            }
            Array.Sort(cloudKeys, order);
            var sorted = new Cloud[clouds.Length];
            cloudSpriteSlot = new int[clouds.Length];
            for (var k = 0; k < order.Length; k++)
            {
                sorted[k] = clouds[order[k]];
                cloudSpriteSlot[k] = order[k] % 2;
            }
            clouds = sorted;
            sunIndex = stars.Length;
            moonIndex = sunIndex + 1;
            firstCloud = moonIndex + 1;
            quads = new SkyQuad[firstCloud + clouds.Length];
            cloudPixels = new Vector2[clouds.Length];
            for (var i = 0; i < stars.Length; i++)
            {
                var star = stars[i];
                // A star is a square of its size in web pixels from (x, y) down.
                quads[i] = new SkyQuad
                {
                    Front = new Vector2((float)(star.X * WorldMap.ArtPixel), SkyColors.WorldYOfPixel(star.Y + star.Size)),
                    Size = new Vector2(star.Size * WorldMap.ArtPixel, star.Size * WorldMap.ArtPixel),
                    Z = StarZ,
                    Sprite = sunSprite,
                    Flags = Flat,
                };
            }
            quads[sunIndex] = new SkyQuad { Size = sunPixels * WorldMap.ArtPixel, Z = SunZ, Sprite = sunSprite };
            quads[moonIndex] = new SkyQuad { Size = moonPixels * WorldMap.ArtPixel, Z = SunZ, Sprite = moonSprite };
            for (var i = 0; i < clouds.Length; i++)
            {
                var cloud = clouds[i];
                // The pixel-art clouds at a whole multiple of their size: 1 or 2, by the web's 0.7 to 2.3 scale.
                var multiple = Math.Max(1, (int)Math.Round(cloud.Scale));
                var sprite = catalog.PixelsOf(cloudSpriteSlot[i] == 0 ? cloudA : cloudB);
                cloudPixels[i] = new Vector2(sprite.W * multiple, sprite.H * multiple);
                var z = CloudZ(cloud);
                quads[firstCloud + i] = new SkyQuad
                {
                    Size = cloudPixels[i] * WorldMap.ArtPixel,
                    Z = z,
                    Flags = cloud.Flip ? FlipX : 0u,
                };
            }
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, quads.Length, Marshal.SizeOf<SkyQuad>());
            objectsMaterial.SetBuffer(SkyQuadsId, buffer);
            phaseDirty = true;
        }

        /// <summary>Farther the higher the cloud: from the near cloud plane at the ground to the far one at the top of the clouds.</summary>
        static float CloudZ(Cloud cloud) => CloudNearZ + (float)(cloud.Altitude / 0.55) * (CloudFarZ - CloudNearZ);

        static SpriteRef Sprite(AtlasCatalog catalog, int atlas, string id)
        {
            var sprite = catalog.Find(id);
            if (sprite.IsNone || sprite.Atlas != atlas) throw new InvalidOperationException("The sprite " + id + " is not in the " + SkyAtlas + " atlas");
            return sprite;
        }

        static Vector2 PixelSize(AtlasCatalog catalog, SpriteRef sprite)
        {
            var pixels = catalog.PixelsOf(sprite);
            return new Vector2(pixels.W, pixels.H);
        }

        /// <summary>The sky phase, the hour of the drawn step and the animation time (AnimationClock.NowMs). Main thread, once per rendered frame.</summary>
        public void Advance(SkyPhase skyPhase, double hourOfDay, double animationMs, WeatherLook? look = null)
        {
            weather = look;
            if (skyPhase.From != phase.From || skyPhase.To != phase.To || skyPhase.Mix != phase.Mix) phaseDirty = true;
            phase = skyPhase;
            hour = hourOfDay;
            nowMs = animationMs;
        }

        /// <summary>After the camera moved this frame.</summary>
        void LateUpdate()
        {
            if (towerCamera == null || buffer == null || skyMaterial == null || objectsMaterial == null) return;
            var center = towerCamera.Center;
            var visible = towerCamera.Visible;
            skyMaterial.SetVector(SkyFrontId, new Vector4(center.X, center.Y, visible.X / 2f, visible.Y / 2f));
            // The sky objects stand on their planes at fixed places (measured from AnchorX and AnchorY), so
            // a pan either way moves them 1 / PlaneScale as far as the tower, less than the city in front
            // of them. Up and down this matches the city and the hills, which stand on y = 0.
            objectsMaterial.SetVector(SkyCameraId, new Vector4(AnchorX, AnchorY, towerCamera.FocusDistance, 0f));
            var overcast = weather?.Overcast ?? 0f;
            var gray = WeatherLook.OvercastColor;
            skyMaterial.SetVector(SkyOvercastId, new Vector4((float)(gray.R / 255.0), (float)(gray.G / 255.0), (float)(gray.B / 255.0), overcast));
            var cover = weather?.CelestialCover ?? 1f;
            if (phaseDirty || cover != starCover)
            {
                if (phaseDirty) WriteGradient();
                phaseDirty = false;
                starCover = cover;
                WriteStars(cover);
                buffer.SetData(quads, 0, 0, stars.Length);
            }
            PlaceSunAndMoon();
            PlaceClouds();
            buffer.SetData(quads, sunIndex, sunIndex, quads.Length - sunIndex);
        }

        void WriteGradient()
        {
            var fromCount = WriteStops(phase.From, 0);
            var toCount = WriteStops(phase.To, MaxStops);
            skyMaterial!.SetVectorArray(SkyStopsId, stops);
            skyMaterial.SetVector(SkyLooksId, new Vector4(fromCount, toCount, (float)phase.Mix, SkyColors.SkyTopY));
        }

        int WriteStops(SkyTime time, int first)
        {
            var count = SkyColors.StopCount(time);
            for (var i = 0; i < count; i++)
            {
                var (at, color) = SkyColors.Stop(time, i);
                stops[first + i] = new Vector4((float)(color.R / 255.0), (float)(color.G / 255.0), (float)(color.B / 255.0), (float)at);
            }
            return count;
        }

        /// <summary>drawStars: a star shows above the phase's floor, brighter toward space; applyCelestials: times the cover.</summary>
        void WriteStars(float cover)
        {
            var floor = SkyColors.StarFloorAt(phase);
            for (var i = 0; i < stars.Length; i++)
            {
                var altitude = stars[i].Altitude;
                var alpha = altitude < floor ? 0.0 : Math.Min(1.0, 0.25 + (altitude - floor) / (1 - floor) * 0.75) * cover;
                quads[i].Tint = BoxInstance.Rgba(255, 255, 255, (byte)Math.Round(alpha * 255));
            }
        }

        void PlaceSunAndMoon()
        {
            var bodies = SkyBodies.At(hour, TimeOfDay.PhaseWeight(phase, SkyTime.Night));
            var cover = weather?.CelestialCover ?? 1f;
            SunAlpha = Place(sunIndex, sunPixels, bodies.SunT, bodies.SunAlpha);
            MoonAlpha = Place(moonIndex, moonPixels, bodies.MoonT, bodies.MoonAlpha * cover);
        }

        /// <summary>
        /// Puts a body on its arc at t (0 at rise, 1 at set): from a fifth of the world's width to four
        /// fifths, at an altitude from 0.1 up to 0.26 at the middle of its time (low, so it shows over
        /// the city in a view of the ground). SkyBodies clamps t and fades the alpha.
        /// </summary>
        float Place(int index, Vector2 pixels, double t, double alpha)
        {
            var clamped = Math.Min(Math.Max(t, 0), 1);
            var x = WorldMap.Columns * (0.2 + 0.6 * clamped);
            var altitude = 0.1 + 0.16 * Math.Sin(Math.PI * clamped);
            var size = pixels * WorldMap.ArtPixel;
            quads[index].Front = new Vector2((float)x - size.x / 2f, (float)(altitude * SkyColors.SkyTopY) - size.y / 2f);
            quads[index].Tint = BoxInstance.Rgba(255, 255, 255, (byte)Math.Round(Math.Min(Math.Max(alpha, 0), 1) * 255));
            return (float)alpha;
        }

        /// <summary>
        /// driftClouds on the animation clock, in double precision, so nothing jumps when the shader clock
        /// wraps; tinted by the phase and the weather, faded by the cloud cover.
        /// </summary>
        void PlaceClouds()
        {
            var seconds = nowMs / 1000.0;
            var span = SkyColors.WorldWidthPixels + 2 * CloudMargin;
            var phaseTint = SkyColors.CloudTintAt(phase);
            var tint = weather == null ? phaseTint : weather.CloudTint(phaseTint);
            var density = weather?.CloudDensity ?? 1f;
            for (var i = 0; i < clouds.Length; i++)
            {
                var cloud = clouds[i];
                var speed = CloudSpeed / cloud.Scale * (0.6 + cloud.Alpha);
                var travelled = cloud.X + CloudMargin + speed * seconds;
                var x = travelled - span * Math.Floor(travelled / span) - CloudMargin;
                var pixels = cloudPixels[i];
                // The anchor of the web cloud sprite: half across and 0.8 down.
                var left = x - 0.5 * pixels.x;
                var bottom = cloud.Y + 0.2 * pixels.y;
                ref var quadRef = ref quads[firstCloud + i];
                quadRef.Front = new Vector2((float)(left * WorldMap.ArtPixel), SkyColors.WorldYOfPixel(bottom));
                // The white day sprite, tinted by the phase's mixed CLOUD_TINT, as tintClouds tints one white cloud.
                quadRef.Sprite = cloudSprites[cloudSpriteSlot[i]];
                quadRef.Tint = BoxInstance.Rgba(Byte(tint.R), Byte(tint.G), Byte(tint.B), (byte)Math.Round(cloud.Alpha * density * 255));
            }
        }

        static byte Byte(double channel) => (byte)Math.Round(Math.Min(Math.Max(channel, 0), 255));

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            if (skyMaterial == null || objectsMaterial == null || quad == null) return;
            var gradient = new RenderParams(skyMaterial)
            {
                worldBounds = WorldBounds,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderPrimitives(in gradient, MeshTopology.Triangles, 3);
            var objects = new RenderParams(objectsMaterial)
            {
                worldBounds = WorldBounds,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in objects, quad, 0, quads.Length);
            LastDrawCalls = 2;
        }

        void OnDestroy()
        {
            buffer?.Dispose();
            buffer = null;
            if (skyMaterial != null) Destroy(skyMaterial);
            if (objectsMaterial != null) Destroy(objectsMaterial);
            if (quad != null) Destroy(quad);
        }
    }
}

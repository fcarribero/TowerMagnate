using System;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The city behind the tower with City.shader: three skyline planes at z = 120, 250 and 450, tiled
    /// from sky/skyline/&lt;time&gt; with offsets of 0, 97 and 211 columns and faded toward the sky's
    /// horizon color by 0.25, 0.45 and 0.65, and the hills (sky/hills/&lt;time&gt;) at z = 900, faded by
    /// 0.75. Each plane is scaled by CityLayout.PlaneScale(z, d), with d the camera's distance to z = 0,
    /// so its strip keeps its art size on screen at every zoom; it stays put in the world, so it moves
    /// slower than the tower when the camera pans. LateUpdate stretches each plane's quad over the view
    /// at its depth, after the camera moved. One instanced draw; nothing allocates in a steady frame.
    /// </summary>
    public sealed class CityRenderer : MonoBehaviour
    {
        const string ShaderName = "TowerMagnate/City";
        const string SkyAtlas = "sky";

        /// <summary>The nearest city plane: the ground ends there.</summary>
        public const float NearestPlaneZ = 120f;

        static readonly float[] Depths = { NearestPlaneZ, 250f, 450f, 900f };
        static readonly int[] OffsetColumns = { 0, 97, 211, 0 };
        static readonly float[] Fades = { 0.25f, 0.45f, 0.65f, 0.75f };
        static readonly string[] Subjects = { "sky/skyline/", "sky/skyline/", "sky/skyline/", "sky/hills/" };

        static readonly int PlanesId = Shader.PropertyToID("_CityPlanes");
        static readonly int HorizonId = Shader.PropertyToID("_CityHorizon");
        static readonly int WeightsId = Shader.PropertyToID("_CityWeights");
        static readonly int UvRectsId = Shader.PropertyToID("_UvRects");
        static readonly int AtlasId = Shader.PropertyToID("_Atlas");
        static readonly int AtlasTexelId = Shader.PropertyToID("_AtlasTexel");

        /// <summary>One plane, matched by CityPlane in City.shader: 48 bytes.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct CityPlane
        {
            public Vector3 Origin;
            public Vector2 Size;
            public float Scale;
            public float OffsetPixels;
            public float Fade;
            public uint DaySprite;
            public uint DuskSprite;
            public uint NightSprite;
            public float HeightPixels;
        }

        readonly CityPlane[] planes = new CityPlane[4];
        readonly int[] artHeights = new int[4];
        GraphicsBuffer? buffer;
        Material? material;
        Mesh? quad;
        Camera? camera;
        TowerCamera? towerCamera;
        SkyPhase phase = new SkyPhase(SkyTime.Day, SkyTime.Day, 0);
        float overcast;
        bool phaseDirty = true;

        /// <summary>The skyline planes and the hills.</summary>
        public int PlaneCount => planes.Length;

        /// <summary>A plane's depth behind the tower front.</summary>
        public float PlaneZ(int plane) => Depths[plane];

        /// <summary>A plane's scale after the last LateUpdate.</summary>
        public float PlaneScale(int plane) => planes[plane].Scale;

        /// <summary>The strip's art height in pixels.</summary>
        public int ArtHeight(int plane) => artHeights[plane];

        /// <summary>World y of the bottom and the top of a plane's strip after the last LateUpdate.</summary>
        public (float bottom, float top) Strip(int plane) => (0f, artHeights[plane] * WorldMap.ArtPixel * planes[plane].Scale);

        /// <summary>Test hook: the draws issued the last time the tower camera rendered.</summary>
        public int LastDrawCalls { get; private set; }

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
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName, enableInstancing = false };
            var texture = atlases.Texture(atlas);
            material.SetBuffer(UvRectsId, atlases.UvRects(atlas));
            material.SetTexture(AtlasId, texture);
            material.SetVector(AtlasTexelId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            quad = Meshes.UnitQuad();
            for (var plane = 0; plane < planes.Length; plane++)
            {
                var day = Sprite(catalog, atlas, Subjects[plane] + "day");
                planes[plane].DaySprite = day.Index;
                planes[plane].DuskSprite = Sprite(catalog, atlas, Subjects[plane] + "dusk").Index;
                planes[plane].NightSprite = Sprite(catalog, atlas, Subjects[plane] + "night").Index;
                artHeights[plane] = catalog.PixelsOf(day).H;
                planes[plane].HeightPixels = artHeights[plane];
                planes[plane].OffsetPixels = OffsetColumns[plane] * (1f / WorldMap.ArtPixel);
                planes[plane].Fade = Fades[plane];
                planes[plane].Scale = 1f;
            }
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, planes.Length, Marshal.SizeOf<CityPlane>());
            material.SetBuffer(PlanesId, buffer);
        }

        static SpriteRef Sprite(AtlasCatalog catalog, int atlas, string id)
        {
            var sprite = catalog.Find(id);
            if (sprite.IsNone || sprite.Atlas != atlas) throw new InvalidOperationException("The sprite " + id + " is not in the " + SkyAtlas + " atlas");
            return sprite;
        }

        /// <summary>
        /// The sky phase the city shows and the weather's overcast alpha, which grays the horizon the
        /// planes fade toward as it grays the sky. Main thread, once per rendered frame.
        /// </summary>
        public void Advance(SkyPhase skyPhase, float overcastAlpha = 0f)
        {
            if (skyPhase.From == phase.From && skyPhase.To == phase.To && skyPhase.Mix == phase.Mix && overcastAlpha == overcast) return;
            phase = skyPhase;
            overcast = overcastAlpha;
            phaseDirty = true;
        }

        /// <summary>After the camera moved this frame: each plane's quad covers the view at its depth.</summary>
        void LateUpdate()
        {
            if (towerCamera == null || buffer == null || material == null) return;
            if (phaseDirty)
            {
                phaseDirty = false;
                var horizon = SkyColors.Blend(phase, 0).Lerp(WeatherLook.OvercastColor, overcast);
                material.SetVector(HorizonId, new Vector4((float)(horizon.R / 255.0), (float)(horizon.G / 255.0), (float)(horizon.B / 255.0), 1f));
                material.SetVector(WeightsId, new Vector4(
                    (float)TimeOfDay.PhaseWeight(phase, SkyTime.Day),
                    (float)TimeOfDay.PhaseWeight(phase, SkyTime.Dusk),
                    (float)TimeOfDay.PhaseWeight(phase, SkyTime.Night),
                    0f));
            }
            var distance = towerCamera.FocusDistance;
            var center = towerCamera.Center;
            var visible = towerCamera.Visible;
            for (var plane = 0; plane < planes.Length; plane++)
            {
                var z = Depths[plane];
                var scale = CityLayout.PlaneScale(z, distance);
                // The view at this depth, with a margin, and from below the screen (or y = 0) to the strip's top.
                var halfWidth = visible.X / 2f * scale + 8f;
                var bottom = Mathf.Min(0f, center.Y - visible.Y / 2f * scale) - 8f;
                var top = artHeights[plane] * WorldMap.ArtPixel * scale;
                planes[plane].Scale = scale;
                planes[plane].Origin = new Vector3(center.X - halfWidth, bottom, z);
                planes[plane].Size = new Vector2(2f * halfWidth, Mathf.Max(top - bottom, 0f));
            }
            buffer.SetData(planes);
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            if (material == null || quad == null) return;
            var parameters = new RenderParams(material)
            {
                worldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 0f, 500f), new Vector3(20000f, 20000f, 1000f)),
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, quad, 0, planes.Length);
            LastDrawCalls = 1;
        }

        void OnDestroy()
        {
            buffer?.Dispose();
            buffer = null;
            if (material != null) Destroy(material);
            if (quad != null) Destroy(quad);
        }
    }
}

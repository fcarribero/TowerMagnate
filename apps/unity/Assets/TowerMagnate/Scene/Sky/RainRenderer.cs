using System;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The rain sheets of Rain.shader: one in front of the tower at NearZ and one behind it at FarZ, each a
    /// quad stretched over the view at its depth above the ground in LateUpdate (as the city planes are), drawn while
    /// WeatherLook.Rain is above 0. The tile is the web's rainTexture: 90 slanted streaks on a 256-pixel
    /// tile from the same seeded generator, drawn here pixel by pixel. The rain runs on a clock of its own
    /// at WeatherLook.RainPace of the game speed; the tile's scroll is computed from that clock in
    /// doubles. One instanced draw of two quads; nothing allocates in a steady frame.
    /// </summary>
    public sealed class RainRenderer : MonoBehaviour
    {
        const string ShaderName = "TowerMagnate/Rain";

        public const float NearZ = -20f;
        public const float FarZ = 60f;
        public const int TileSize = 256;
        /// <summary>
        /// Rain tile pixels per world unit. The rain keeps the 8 pixel grid it was tuned on when the
        /// art had 8 pixels per tile, so it falls at the same speed and looks the same on screen.
        /// </summary>
        public const float PixelsPerUnit = 8f;

        static readonly int SheetsId = Shader.PropertyToID("_RainSheets");
        static readonly int DepthsId = Shader.PropertyToID("_RainDepths");
        static readonly int ScrollId = Shader.PropertyToID("_RainScroll");
        static readonly int TileId = Shader.PropertyToID("_RainTile");

        readonly Vector4[] sheets = new Vector4[2];
        Material? material;
        Mesh? quad;
        Texture2D? tile;
        Camera? camera;
        TowerCamera? towerCamera;
        float alpha;
        double rainMs;

        /// <summary>The sheets' alpha after the last Advance.</summary>
        public float Alpha => alpha;

        /// <summary>Test hook: the draws issued the last time the tower camera rendered.</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Gives the renderer the tower camera and makes the tile. Call once, right after AddComponent.</summary>
        public void Init(TowerCamera tower)
        {
            towerCamera = tower;
            camera = tower.GetComponent<Camera>();
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName, enableInstancing = false };
            tile = MakeTile();
            material.SetTexture(TileId, tile);
            material.SetVector(DepthsId, new Vector4(NearZ, FarZ, TileSize, PixelsPerUnit));
            quad = Meshes.UnitQuad();
        }

        /// <summary>The rain's pace after the last Advance (WeatherLook.RainPace), 0 while paused.</summary>
        public double Pace { get; private set; }

        /// <summary>
        /// The sheets' alpha (WeatherLook.RainAlpha), the real seconds since the last frame and the game
        /// speed multiplier (0 while paused or held). Main thread, once per rendered frame.
        /// </summary>
        public void Advance(float sheetAlpha, float realDeltaSeconds, int multiplier)
        {
            alpha = sheetAlpha;
            Pace = WeatherLook.RainPace(multiplier);
            rainMs += realDeltaSeconds * 1000.0 * Pace;
        }

        /// <summary>After the camera moved this frame: each sheet covers the view at its depth.</summary>
        void LateUpdate()
        {
            if (towerCamera == null || material == null) return;
            var distance = towerCamera.FocusDistance;
            var center = towerCamera.Center;
            var visible = towerCamera.Visible;
            for (var sheet = 0; sheet < 2; sheet++)
            {
                var scale = CityLayout.PlaneScale(sheet == 0 ? NearZ : FarZ, distance);
                var half = new Vector2(visible.X / 2f * scale + 4f, visible.Y / 2f * scale + 4f);
                // Rain falls down to the ground (y = 0), as the web's rain sprite ends at the bottom of the sky.
                var bottom = Mathf.Max(center.Y - half.y, 0f);
                var top = Mathf.Max(center.Y + half.y, bottom);
                sheets[sheet] = new Vector4(center.X - half.x, bottom, 2f * half.x, top - bottom);
            }
            material.SetVectorArray(SheetsId, sheets);
            var (x, y) = WeatherLook.RainOffsetPixels(rainMs, TileSize);
            material.SetVector(ScrollId, new Vector4((float)x, (float)y, alpha, 0f));
        }

        /// <summary>
        /// rainTexture of skyRows.ts: 90 streaks from the seed 424242, each from (x, y) down 10 to 26
        /// pixels and left by RainSlant per pixel, color (210, 225, 245) at alpha 0.25 to 0.7, one in five
        /// 1.5 pixels wide (here a second column at half alpha). Wrapped, so the tile repeats without
        /// seams. Row 0 is the canvas's top row. Pixels that two streaks cross keep the higher alpha.
        /// </summary>
        public static Color32[] TilePixels()
        {
            var pixels = new Color32[TileSize * TileSize];
            uint seed = 424242;
            double Next()
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                return seed / 4294967296.0;
            }
            for (var i = 0; i < 90; i++)
            {
                var x = Next() * TileSize;
                var y = Next() * TileSize;
                var length = 10 + Next() * 16;
                var a = 0.25 + Next() * 0.45;
                var wide = Next() < 0.2;
                var steps = (int)Math.Ceiling(length);
                for (var step = 0; step <= steps; step++)
                {
                    var down = Math.Min(step, length);
                    var px = (int)Math.Floor(x - down * WeatherLook.RainSlant);
                    var py = (int)Math.Floor(y + down);
                    Plot(pixels, px, py, a);
                    if (wide) Plot(pixels, px + 1, py, a * 0.5);
                }
            }
            return pixels;
        }

        static void Plot(Color32[] pixels, int x, int y, double alpha)
        {
            var wrappedX = ((x % TileSize) + TileSize) % TileSize;
            var wrappedY = ((y % TileSize) + TileSize) % TileSize;
            var index = wrappedY * TileSize + wrappedX;
            var value = (byte)Math.Round(alpha * 255);
            if (pixels[index].a >= value) return;
            pixels[index] = new Color32(210, 225, 245, value);
        }

        static Texture2D MakeTile()
        {
            var texture = new Texture2D(TileSize, TileSize, TextureFormat.RGBA32, false, false)
            {
                name = "RainTile",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            texture.SetPixels32(TilePixels());
            texture.Apply(false, true);
            return texture;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            if (material == null || quad == null || alpha <= 0f) return;
            var parameters = new RenderParams(material)
            {
                worldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 0f, 20f), new Vector3(20000f, 20000f, 200f)),
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, quad, 0, 2);
            LastDrawCalls = 1;
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (quad != null) Destroy(quad);
            if (tile != null) Destroy(tile);
        }
    }
}

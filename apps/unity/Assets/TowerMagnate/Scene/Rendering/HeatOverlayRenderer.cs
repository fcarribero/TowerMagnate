using System;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The dev heat overlay: a quad over the whole map at z = -3.5, in front of the tower, colored per
    /// cell from the frame's heat map (HeatOverlay.Build). The bytes go to the texture only when the
    /// frame's HeatVersion changes, which is once per game minute while the overlay is on; the main
    /// thread allocates nothing for it.
    /// </summary>
    public sealed class HeatOverlayRenderer : MonoBehaviour
    {
        /// <summary>The overlay plane of the spec's depth table.</summary>
        public const float Z = -3.5f;

        static readonly int HeatId = Shader.PropertyToID("_Heat");
        static readonly int RampId = Shader.PropertyToID("_Ramp");

        Texture2D? heat;
        Texture2D? ramp;
        Material? material;
        Mesh? mesh;
        MeshRenderer? meshRenderer;
        int version = -1;

        /// <summary>Test hook: how many times heat bytes went to the texture.</summary>
        public int UploadCount { get; private set; }

        public bool Visible => meshRenderer != null && meshRenderer.enabled;

        public static HeatOverlayRenderer Create()
        {
            var holder = new GameObject("HeatOverlay");
            var overlay = holder.AddComponent<HeatOverlayRenderer>();
            overlay.heat = new Texture2D(WorldMap.Columns, LayoutSnapshot.LevelCount, TextureFormat.R8, false, true)
            {
                name = "Heat",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            overlay.ramp = MakeRamp();
            const string name = "TowerMagnate/HeatOverlay";
            var shader = Shader.Find(name) ?? throw new InvalidOperationException("Shader " + name + " is missing");
            overlay.material = new Material(shader) { name = "HeatOverlay" };
            overlay.material.SetTexture(HeatId, overlay.heat);
            overlay.material.SetTexture(RampId, overlay.ramp);
            overlay.mesh = MakeQuad();
            holder.AddComponent<MeshFilter>().sharedMesh = overlay.mesh;
            var meshRenderer = holder.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = overlay.material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = false;
            overlay.meshRenderer = meshRenderer;
            return overlay;
        }

        /// <summary>A texel per cell byte: HeatColor of its band at HeatOverlay.Alpha, clear for band 0.</summary>
        static Texture2D MakeRamp()
        {
            var texture = new Texture2D(256, 1, TextureFormat.RGBA32, false, false)
            {
                name = "HeatRamp",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var colors = new Color32[256];
            var alpha = (byte)Math.Round(HeatOverlay.Alpha * 255);
            for (var value = 0; value < colors.Length; value++)
            {
                var band = HeatOverlay.BandOf(value);
                if (band == 0) continue;
                var color = HeatOverlay.HeatColor(band);
                colors[value] = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, alpha);
            }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>A quad from column 0 to the last column and from the bottom of the lowest level to the top of the highest.</summary>
        static Mesh MakeQuad()
        {
            var bottom = WorldMap.FloorYOfIndex(0);
            var top = WorldMap.FloorYOfIndex(LayoutSnapshot.LevelCount);
            var mesh = new Mesh { name = "HeatOverlay" };
            mesh.SetVertices(new[]
            {
                new Vector3(0f, bottom, Z), new Vector3(0f, top, Z), new Vector3(WorldMap.Columns, top, Z), new Vector3(WorldMap.Columns, bottom, Z),
            });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetIndices(new[] { 0, 1, 2, 0, 2, 3 }, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Shows the frame's heat map, or hides the overlay when it is off.</summary>
        public void Apply(RenderFrame frame)
        {
            var on = frame.HeatKind != HeatOverlay.Off && frame.Heat.Length == HeatOverlay.GridLength;
            if (meshRenderer != null && meshRenderer.enabled != on) meshRenderer.enabled = on;
            if (!on || frame.HeatVersion == version || heat == null) return;
            heat.SetPixelData(frame.Heat, 0);
            heat.Apply(false, false);
            version = frame.HeatVersion;
            UploadCount++;
        }

        void OnDestroy()
        {
            if (heat != null) Destroy(heat);
            if (ramp != null) Destroy(ramp);
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
        }
    }
}

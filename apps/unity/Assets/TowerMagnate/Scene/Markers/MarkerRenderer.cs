using System;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Draws the world markers (the build ghost, the Topadora's frames, the hover frames) as flat
    /// quads in the overlay plane with Marker.shader, in one instanced draw over a buffer of Capacity
    /// quads made once. The UI hands it quads through SetQuads when the pointer cell, the tool, the
    /// plan or the selection changed; quads equal to the ones on the GPU are not sent again, so a
    /// steady frame uploads nothing and allocates nothing. The quads blend over the scene and write
    /// depth, after the other transparents; the depth for the depth of field is copied after the
    /// transparents, so they stay as sharp as the tower front even over the sky (Marker.shader).
    /// </summary>
    public sealed class MarkerRenderer : MonoBehaviour
    {
        public const int Capacity = 512;

        const string ShaderName = "Hidden/TowerMagnate/Marker";

        static readonly int MarkersId = Shader.PropertyToID("_Markers");
        static readonly int Stride = Marshal.SizeOf<MarkerQuad>();

        /// <summary>Markers sit anywhere on the tower front.</summary>
        static readonly Bounds WorldBounds = new Bounds(
            new Vector3(WorldMap.Columns / 2f, 0f, MarkerBuilder.Z),
            new Vector3(WorldMap.Columns + 20f, 1000f, 1f));

        readonly MarkerQuad[] uploaded = new MarkerQuad[Capacity];
        GraphicsBuffer? buffer;
        MaterialPropertyBlock? block;
        Material? material;
        Mesh? quad;
        Camera? camera;

        /// <summary>The quads on the GPU.</summary>
        public int Count { get; private set; }

        /// <summary>Test hook: how many times quads went to the GPU (SetData calls).</summary>
        public int UploadCount { get; private set; }

        /// <summary>Test hook: the draws issued the last time the camera rendered (0 or 1).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Gives the renderer the camera it draws for. Call once, right after AddComponent.</summary>
        public void Init(Camera target)
        {
            camera = target != null ? target : throw new ArgumentNullException(nameof(target));
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName, enableInstancing = false };
            quad = Meshes.UnitQuad();
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Capacity, Stride);
            block = new MaterialPropertyBlock();
            block.SetBuffer(MarkersId, buffer);
        }

        /// <summary>
        /// Shows the first `count` quads (at most Capacity; the rest are dropped). Sends them to the
        /// GPU only when they differ from the ones already there.
        /// </summary>
        public void SetQuads(MarkerQuad[] quads, int count)
        {
            if (quads == null) throw new ArgumentNullException(nameof(quads));
            count = Math.Max(0, Math.Min(count, Math.Min(Capacity, quads.Length)));
            if (count == Count && Same(quads, count)) return;
            Array.Copy(quads, uploaded, count);
            if (count > 0 && buffer != null) buffer.SetData(quads, 0, 0, count);
            Count = count;
            UploadCount++;
        }

        bool Same(MarkerQuad[] quads, int count)
        {
            for (var index = 0; index < count; index++)
            {
                var a = quads[index];
                var b = uploaded[index];
                if (a.Color != b.Color || a.Outline != b.Outline ||
                    a.Min.X != b.Min.X || a.Min.Y != b.Min.Y || a.Min.Z != b.Min.Z ||
                    a.Max.X != b.Max.X || a.Max.Y != b.Max.Y || a.Max.Z != b.Max.Z)
                {
                    return false;
                }
            }
            return true;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            if (Count == 0 || material == null || quad == null) return;
            var parameters = new RenderParams(material)
            {
                worldBounds = WorldBounds,
                matProps = block,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, quad, 0, Count);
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

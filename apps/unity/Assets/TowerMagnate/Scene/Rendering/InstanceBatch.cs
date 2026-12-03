using System;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The GPU side of one ChunkBatch: a structured buffer of instances, the indirect arguments and the
    /// atlas bindings. The instance buffer is kept while the batch fits and replaced, at double the
    /// capacity, only when a bigger batch comes; nothing allocates while the data stays the same.
    /// </summary>
    public sealed class InstanceBatch : IDisposable
    {
        static readonly int InstancesId = Shader.PropertyToID("_Instances");
        static readonly int UvRectsId = Shader.PropertyToID("_UvRects");
        static readonly int AtlasId = Shader.PropertyToID("_Atlas");
        static readonly int AtlasTexelId = Shader.PropertyToID("_AtlasTexel");

        static readonly int BoxStride = Marshal.SizeOf<BoxInstance>();
        static readonly int QuadStride = Marshal.SizeOf<QuadInstance>();

        readonly GraphicsBuffer args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
        readonly GraphicsBuffer.IndirectDrawIndexedArgs[] argsData = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        GraphicsBuffer? instances;
        int stride;

        public MeshKind Kind { get; private set; }
        public int Count { get; private set; }

        /// <summary>Instances the buffer holds before it is replaced.</summary>
        public int Capacity { get; private set; }

        public void Upload(ChunkBatch batch, AtlasLibrary atlases, Mesh mesh)
        {
            Kind = batch.Kind;
            Count = batch.Count;
            var wanted = batch.Kind == MeshKind.Box ? BoxStride : QuadStride;
            if (instances == null || stride != wanted || Capacity < Count)
            {
                var capacity = Math.Max(Capacity, 16);
                while (capacity < Count) capacity *= 2;
                instances?.Dispose();
                instances = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, wanted);
                stride = wanted;
                Capacity = capacity;
            }
            if (batch.Kind == MeshKind.Box) instances.SetData(batch.Boxes, 0, 0, Count);
            else instances.SetData(batch.Quads, 0, 0, Count);

            argsData[0].indexCountPerInstance = mesh.GetIndexCount(0);
            argsData[0].instanceCount = (uint)Count;
            argsData[0].startIndex = mesh.GetIndexStart(0);
            argsData[0].baseVertexIndex = mesh.GetBaseVertex(0);
            argsData[0].startInstance = 0;
            args.SetData(argsData);

            var texture = atlases.Texture(batch.Atlas);
            block.SetBuffer(InstancesId, instances);
            block.SetBuffer(UvRectsId, atlases.UvRects(batch.Atlas));
            block.SetTexture(AtlasId, texture);
            block.SetVector(AtlasTexelId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
        }

        public void Draw(Material material, Mesh mesh, in Bounds bounds, Camera camera)
        {
            if (Count == 0) return;
            var parameters = new RenderParams(material)
            {
                worldBounds = bounds,
                matProps = block,
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshIndirect(in parameters, mesh, args, 1);
        }

        public void Dispose()
        {
            instances?.Dispose();
            instances = null;
            args.Dispose();
        }
    }
}

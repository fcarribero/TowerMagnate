using System;
using System.Runtime.InteropServices;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Draws every person of the taken frame in one indirect draw of People.shader: a structured
    /// buffer of PersonRecord, one of PersonLookGpu and the people atlas. Apply uploads the people once
    /// per taken frame, and the looks only when the table grew (the appended range) or was reset
    /// (all of it). Both buffers grow by doubling. The draw is issued when the tower camera starts
    /// rendering, like ChunkRenderer's.
    /// </summary>
    public sealed class PeopleRenderer : MonoBehaviour
    {
        const string ShaderName = "TowerMagnate/People";
        const string PeopleAtlas = "people";
        const int FirstCapacity = 256;

        static readonly int PeopleId = Shader.PropertyToID("_People");
        static readonly int LooksId = Shader.PropertyToID("_Looks");
        static readonly int UvRectsId = Shader.PropertyToID("_UvRects");
        static readonly int AtlasId = Shader.PropertyToID("_Atlas");
        static readonly int AtlasTexelId = Shader.PropertyToID("_AtlasTexel");

        static readonly int PersonStride = Marshal.SizeOf<PersonRecord>();
        static readonly int LookStride = Marshal.SizeOf<PersonLookGpu>();

        /// <summary>Every person is drawn wherever they are, so the bounds hold the whole site and more.</summary>
        static readonly Bounds WorldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 180f, 0f), new Vector3(1000f, 1000f, 20f));

        readonly GraphicsBuffer.IndirectDrawIndexedArgs[] argsData = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        // Made in Init: a MonoBehaviour may not make one in a field initializer.
        MaterialPropertyBlock block = null!;
        GraphicsBuffer? args;
        GraphicsBuffer? people;
        GraphicsBuffer? looks;
        Camera? towerCamera;
        Material? material;
        Mesh? quad;
        int lookGeneration = -1;
        long uploadedFill = -1;

        /// <summary>Test hook: the people on the GPU, from the last frame applied.</summary>
        public int UploadedPeople { get; private set; }

        /// <summary>
        /// The PersonRecord buffer the people are drawn from, or null before Init. It is replaced
        /// when it grows, so a second draw over it (PersonMarkRenderer) reads it at each draw.
        /// </summary>
        public GraphicsBuffer? PeopleBuffer => people;

        /// <summary>The PersonLookGpu buffer the records index, or null before Init. Replaced when it grows.</summary>
        public GraphicsBuffer? LooksBuffer => looks;

        /// <summary>The people uploaded in the last applied frame: the instances of the people draw.</summary>
        public int InstanceCount => UploadedPeople;

        /// <summary>The people draw's properties: the people atlas, its uv rects and texel size, and the people and look buffers. StressViewRenderer draws with them.</summary>
        public MaterialPropertyBlock Properties => block;

        /// <summary>Test hook: the looks on the GPU.</summary>
        public int UploadedLooks { get; private set; }

        /// <summary>Test hook: true in a frame in which Apply uploaded looks (appended or all of them).</summary>
        public bool LooksAppendedThisFrame => lookUploadFrame == Time.frameCount;

        int lookUploadFrame = -1;

        /// <summary>Test hook: the people draws issued the last time the tower camera rendered (0 or 1).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Test hook: the instance count of the last draw.</summary>
        public int LastDrawnInstances { get; private set; }

        /// <summary>Gives the renderer the people atlas and the one camera it draws for. Call once, right after AddComponent.</summary>
        public void Init(AtlasLibrary atlases, Camera camera)
        {
            towerCamera = camera;
            block = new MaterialPropertyBlock();
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName, enableInstancing = false };
            quad = Meshes.UnitQuad();
            args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
            argsData[0].indexCountPerInstance = quad.GetIndexCount(0);
            argsData[0].startIndex = quad.GetIndexStart(0);
            argsData[0].baseVertexIndex = quad.GetBaseVertex(0);

            var catalog = atlases.Catalog;
            var atlas = -1;
            for (var index = 0; index < catalog.AtlasCount; index++)
            {
                if (catalog.AtlasName(index) == PeopleAtlas) atlas = index;
            }
            if (atlas < 0) throw new InvalidOperationException("The " + PeopleAtlas + " atlas is missing");
            var texture = atlases.Texture(atlas);
            block.SetBuffer(UvRectsId, atlases.UvRects(atlas));
            block.SetTexture(AtlasId, texture);
            block.SetVector(AtlasTexelId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            EnsurePeople(FirstCapacity);
            EnsureLooks(FirstCapacity);
        }

        /// <summary>Uploads the frame's people, and its looks when they changed. Main thread, once per taken frame.</summary>
        public void Apply(RenderFrame frame)
        {
            if (args == null) return;
            var count = frame.PeopleCount;
            var source = frame.Looks;
            if (count > 0 && source != null)
            {
                UploadLooks(frame, source);
                // A publish between two people fills copies the last fill (PeopleFrameBuilder.Reuse): nothing new to upload.
                if (EnsurePeople(count) || frame.PeopleFill != uploadedFill || count != UploadedPeople)
                {
                    people!.SetData(frame.People, 0, 0, count);
                    uploadedFill = frame.PeopleFill;
                }
            }
            else
            {
                count = 0;
            }
            if (count != UploadedPeople || argsData[0].instanceCount != (uint)count)
            {
                argsData[0].instanceCount = (uint)count;
                args.SetData(argsData);
            }
            UploadedPeople = count;
        }

        void UploadLooks(RenderFrame frame, PersonLookGpu[] source)
        {
            var lookCount = frame.LookCount;
            var newBuffer = EnsureLooks(lookCount);
            // Appends are found by count (see LookUpload).
            var first = LookUpload.FirstToUpload(lookGeneration, UploadedLooks, frame.LookGeneration, lookCount, newBuffer);
            if (first < lookCount)
            {
                looks!.SetData(source, first, first, lookCount - first);
                lookUploadFrame = Time.frameCount;
            }
            lookGeneration = frame.LookGeneration;
            UploadedLooks = lookCount;
        }

        /// <summary>Grows the people buffer to hold count records; true when it made a new (empty) buffer.</summary>
        bool EnsurePeople(int count)
        {
            if (people != null && people.count >= count) return false;
            var capacity = Math.Max(people?.count ?? FirstCapacity, FirstCapacity);
            while (capacity < count) capacity *= 2;
            people?.Dispose();
            people = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, PersonStride);
            block.SetBuffer(PeopleId, people);
            return true;
        }

        /// <summary>Grows the look buffer to hold count entries; true when it made a new (empty) buffer.</summary>
        bool EnsureLooks(int count)
        {
            if (looks != null && looks.count >= count) return false;
            var capacity = Math.Max(looks?.count ?? FirstCapacity, FirstCapacity);
            while (capacity < count) capacity *= 2;
            looks?.Dispose();
            looks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, LookStride);
            block.SetBuffer(LooksId, looks);
            return true;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            // Only the tower camera, as ChunkRenderer does.
            if (camera != towerCamera) return;
            LastDrawCalls = 0;
            LastDrawnInstances = 0;
            if (material == null || quad == null || args == null || UploadedPeople == 0) return;
            var parameters = new RenderParams(material)
            {
                worldBounds = WorldBounds,
                matProps = block,
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshIndirect(in parameters, quad, args, 1);
            LastDrawCalls = 1;
            LastDrawnInstances = UploadedPeople;
        }

        void OnDestroy()
        {
            people?.Dispose();
            looks?.Dispose();
            args?.Dispose();
            people = null;
            looks = null;
            args = null;
            if (material != null) Destroy(material);
            if (quad != null) Destroy(quad);
        }
    }
}

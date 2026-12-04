using System;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Draws the marks over people: the lamp mark over the followed people and the request balloon
    /// over the people who asked for something. It draws the people buffer of PeopleRenderer a
    /// second time with PersonMark.shader, in one instanced draw over every record uploaded in the
    /// last applied frame. The simulation thread sets PersonRecord.FollowedBit and RequesterBit;
    /// a record without either collapses in the vertex shader. The marks follow each person's
    /// interpolated place on the GPU, so nothing is uploaded here and a frame allocates nothing.
    /// The people buffers are read at each draw, since PeopleRenderer replaces them when they grow.
    /// </summary>
    public sealed class PersonMarkRenderer : MonoBehaviour
    {
        const string ShaderName = "Hidden/TowerMagnate/PersonMark";

        static readonly int PeopleId = Shader.PropertyToID("_People");
        static readonly int LooksId = Shader.PropertyToID("_Looks");

        /// <summary>The people's bounds (PeopleRenderer), with room over the highest heads.</summary>
        static readonly Bounds WorldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 180f, 0f), new Vector3(1000f, 1000f, 20f));

        PeopleRenderer? people;
        Camera? camera;
        Material? material;
        Mesh? quad;
        MaterialPropertyBlock? block;

        /// <summary>Test hook: the draws issued the last time the camera rendered (0 or 1).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Test hook: the instances of the last draw.</summary>
        public int LastDrawnInstances { get; private set; }

        /// <summary>Gives the renderer the people it marks and the camera it draws for. Call once, right after AddComponent.</summary>
        public void Init(PeopleRenderer source, Camera target)
        {
            people = source != null ? source : throw new ArgumentNullException(nameof(source));
            camera = target != null ? target : throw new ArgumentNullException(nameof(target));
            var shader = Shader.Find(ShaderName) ?? throw new InvalidOperationException("Shader " + ShaderName + " is missing");
            material = new Material(shader) { name = ShaderName, enableInstancing = false };
            quad = Meshes.UnitQuad();
            block = new MaterialPropertyBlock();
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            LastDrawnInstances = 0;
            if (people == null || material == null || quad == null || block == null) return;
            var count = people.InstanceCount;
            var records = people.PeopleBuffer;
            var looks = people.LooksBuffer;
            if (count == 0 || records == null || looks == null) return;
            block.SetBuffer(PeopleId, records);
            block.SetBuffer(LooksId, looks);
            var parameters = new RenderParams(material)
            {
                worldBounds = WorldBounds,
                matProps = block,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, quad, 0, count);
            LastDrawCalls = 1;
            LastDrawnInstances = count;
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (quad != null) Destroy(quad);
        }
    }
}

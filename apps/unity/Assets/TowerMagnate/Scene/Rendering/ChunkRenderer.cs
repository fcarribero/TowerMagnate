using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Draws the chunks of the tower structure: one indirect draw per batch, for the chunks inside the
    /// camera's frustum. Apply uploads only the chunks whose Version changed. The draws are issued
    /// when each game camera starts rendering, before URP culls, so a render request (a screenshot)
    /// draws the same as the screen does.
    /// </summary>
    public sealed class ChunkRenderer : MonoBehaviour
    {
        const string BoxShader = "TowerMagnate/TowerBox";
        const string QuadShader = "TowerMagnate/TowerQuad";

        readonly List<InstanceBatch>[] batches = new List<InstanceBatch>[ChunkSet.ChunkCount];
        readonly int[] usedBatches = new int[ChunkSet.ChunkCount];
        readonly int[] versions = new int[ChunkSet.ChunkCount];
        readonly Bounds[] bounds = new Bounds[ChunkSet.ChunkCount];
        readonly bool[] hasGeometry = new bool[ChunkSet.ChunkCount];
        readonly Plane[] planes = new Plane[6];

        AtlasLibrary? atlases;
        Camera? towerCamera;
        Material? boxMaterial;
        Material? quadMaterial;
        Mesh? cube;
        Mesh? quad;

        /// <summary>Test hook: the chunks drawn the last time the tower camera rendered, for the screen or a shot.</summary>
        public int LastDrawnChunks { get; private set; }

        /// <summary>The batch draws issued the last time the tower camera rendered.</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Test hook: how many chunks the last Apply uploaded.</summary>
        public int LastAppliedUploads { get; private set; }

        /// <summary>
        /// True in a frame in which Apply uploaded a changed chunk: a rebuild frame for the performance
        /// recorder and the allocation test.
        /// </summary>
        public bool UploadedThisFrame => uploadFrame == Time.frameCount;

        int uploadFrame = -1;

        /// <summary>Test hook: the Version of the chunk now on the GPU, -1 before any.</summary>
        public int UploadedVersion(int chunk) => versions[chunk];

        /// <summary>
        /// Gives the renderer its atlases and the one camera it draws for, and makes its materials and
        /// meshes. Call once, right after AddComponent.
        /// </summary>
        public void Init(AtlasLibrary library, Camera camera)
        {
            atlases = library;
            towerCamera = camera;
            boxMaterial = MakeMaterial(BoxShader);
            quadMaterial = MakeMaterial(QuadShader);
            cube = Meshes.UnitCube();
            quad = Meshes.UnitQuad();
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                batches[chunk] = new List<InstanceBatch>();
                versions[chunk] = -1;
            }
        }

        static Material MakeMaterial(string shaderName)
        {
            var shader = Shader.Find(shaderName) ?? throw new InvalidOperationException("Shader " + shaderName + " is missing");
            return new Material(shader) { name = shaderName, enableInstancing = false };
        }

        /// <summary>Uploads the chunks whose Version differs from the one on the GPU. Null (no tower) hides everything.</summary>
        public void Apply(ChunkSet? set)
        {
            var uploads = 0;
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                if (set == null)
                {
                    usedBatches[chunk] = 0;
                    hasGeometry[chunk] = false;
                    versions[chunk] = -1;
                    continue;
                }
                var data = set.Chunks[chunk];
                if (data.Version == versions[chunk]) continue;
                Upload(chunk, data);
                uploads++;
            }
            LastAppliedUploads = uploads;
            if (uploads > 0) uploadFrame = Time.frameCount;
        }

        void Upload(int chunk, ChunkData data)
        {
            var list = batches[chunk];
            for (var i = 0; i < data.Batches.Length; i++)
            {
                if (i == list.Count) list.Add(new InstanceBatch());
                var batch = data.Batches[i];
                list[i].Upload(batch, atlases!, batch.Kind == MeshKind.Box ? cube! : quad!);
            }
            usedBatches[chunk] = data.Batches.Length;
            versions[chunk] = data.Version;
            hasGeometry[chunk] = !data.Bounds.IsEmpty && data.Batches.Length > 0;
            if (hasGeometry[chunk])
            {
                var min = new Vector3(data.Bounds.Min.X, data.Bounds.Min.Y, data.Bounds.Min.Z);
                var max = new Vector3(data.Bounds.Max.X, data.Bounds.Max.Y, data.Bounds.Max.Z);
                var box = new Bounds();
                box.SetMinMax(min, max);
                // A flat chunk still needs a volume for the frustum test.
                box.Expand(0.01f);
                bounds[chunk] = box;
            }
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            // Only the tower camera, whether it renders for the screen or for a shot's render request:
            // a stacked overlay camera or the editor's Scene view would draw the tower a second time.
            if (camera != towerCamera) return;
            if (boxMaterial == null || quadMaterial == null || cube == null || quad == null) return;
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            var drawn = 0;
            var draws = 0;
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                if (!hasGeometry[chunk] || !GeometryUtility.TestPlanesAABB(planes, bounds[chunk])) continue;
                drawn++;
                var list = batches[chunk];
                for (var i = 0; i < usedBatches[chunk]; i++)
                {
                    var batch = list[i];
                    if (batch.Count > 0) draws++;
                    if (batch.Kind == MeshKind.Box) batch.Draw(boxMaterial, cube, bounds[chunk], camera);
                    else batch.Draw(quadMaterial, quad, bounds[chunk], camera);
                }
            }
            LastDrawnChunks = drawn;
            LastDrawCalls = draws;
        }

        void OnDestroy()
        {
            foreach (var list in batches)
            {
                if (list == null) continue;
                foreach (var batch in list) batch.Dispose();
                list.Clear();
            }
            if (boxMaterial != null) Destroy(boxMaterial);
            if (quadMaterial != null) Destroy(quadMaterial);
            if (cube != null) Destroy(cube);
            if (quad != null) Destroy(quad);
        }
    }
}

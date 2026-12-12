using System;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The Estrés overlay: while Active, a black quad at DimAlpha over the whole map darkens the tower
    /// (StressDim.shader), and the people buffer of PeopleRenderer is drawn again over it as
    /// silhouettes from black to red by each person's stress (StressPeople.shader). Two draws when
    /// the camera renders; nothing is uploaded here and a frame allocates nothing. The silhouettes
    /// draw with PeopleRenderer.Properties, so they read the same atlas and buffers as the people.
    /// </summary>
    public sealed class StressViewRenderer : MonoBehaviour
    {
        const string DimShaderName = "Hidden/TowerMagnate/StressDim";
        const string PeopleShaderName = "Hidden/TowerMagnate/StressPeople";

        /// <summary>How dark the tower goes: the dimmer's black alpha.</summary>
        public const float DimAlpha = 0.8f;

        static readonly int RectId = Shader.PropertyToID("_Rect");
        static readonly int DimAlphaId = Shader.PropertyToID("_DimAlpha");

        /// <summary>The map the dimmer covers: the ground's side reach and the camera's top margin past the highest level.</summary>
        static readonly Vector4 MapRect = new Vector4(
            -StructureGeometry.SideReach,
            WorldMap.BedrockY,
            WorldMap.Columns + 2f * StructureGeometry.SideReach,
            WorldMap.FloorY(WorldMap.HighestLevel) + WorldMap.FloorHeight + CameraMath.TopMarginUnits - WorldMap.BedrockY);

        static readonly Bounds WorldBounds = new Bounds(new Vector3(WorldMap.Columns / 2f, 180f, 0f), new Vector3(1000f, 1000f, 20f));

        PeopleRenderer? people;
        Camera? camera;
        Material? dim;
        Material? silhouettes;
        Mesh? quad;

        /// <summary>True while the Estrés overlay shows. TowerBootstrap sets it from the frame's layout.</summary>
        public bool Active { get; set; }

        /// <summary>Test hook: the draws issued the last time the camera rendered (0 or 2).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Gives the renderer the people it draws and the camera it draws for. Call once, right after AddComponent.</summary>
        public void Init(PeopleRenderer source, Camera target)
        {
            people = source != null ? source : throw new ArgumentNullException(nameof(source));
            camera = target != null ? target : throw new ArgumentNullException(nameof(target));
            dim = Make(DimShaderName);
            dim.SetVector(RectId, MapRect);
            dim.SetFloat(DimAlphaId, DimAlpha);
            silhouettes = Make(PeopleShaderName);
            quad = Meshes.UnitQuad();
        }

        static Material Make(string name)
        {
            var shader = Shader.Find(name) ?? throw new InvalidOperationException("Shader " + name + " is missing");
            return new Material(shader) { name = name, enableInstancing = false };
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            if (!Active || people == null || dim == null || silhouettes == null || quad == null) return;
            var parameters = new RenderParams(dim)
            {
                worldBounds = WorldBounds,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, quad, 0, 1);
            LastDrawCalls = 1;

            var count = people.InstanceCount;
            if (count == 0) return;
            var crowd = new RenderParams(silhouettes)
            {
                worldBounds = WorldBounds,
                matProps = people.Properties,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in crowd, quad, 0, count);
            LastDrawCalls = 2;
        }

        void OnDestroy()
        {
            if (dim != null) Destroy(dim);
            if (silhouettes != null) Destroy(silhouettes);
            if (quad != null) Destroy(quad);
        }
    }
}

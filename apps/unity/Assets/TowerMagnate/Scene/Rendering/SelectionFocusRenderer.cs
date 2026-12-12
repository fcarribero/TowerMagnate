using System;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Puts the selection in focus: while a person or a unit is selected, the rest of the scene is
    /// blurred and a little darker (SelectionFocus.shader, from URP's opaque copy). A selected unit
    /// is left out of the blur, with the people in it; a selected person is drawn again over the
    /// blur with People.shader, one instance from their record, so they keep their colors. The
    /// camera asks URP for the opaque copy only while something is in focus. The UI sets the focus
    /// each frame (SelectionMarkerPresenter); a frame allocates nothing.
    /// </summary>
    public sealed class SelectionFocusRenderer : MonoBehaviour
    {
        const string FocusShaderName = "Hidden/TowerMagnate/SelectionFocus";
        const string PeopleShaderName = "TowerMagnate/People";

        /// <summary>The light kept outside the focus.</summary>
        public const float Brightness = 0.72f;

        /// <summary>The blur's radius in screen pixels at a 1080 pixel tall view; it scales with the view's height.</summary>
        public const float BlurPixelsAt1080 = 4f;

        /// <summary>How far the blur reaches past the map on every side, in world units: past any view the camera takes.</summary>
        const float Reach = 20000f;

        static readonly int RectsId = Shader.PropertyToID("_Rects");
        static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        static readonly int BlurPixelsId = Shader.PropertyToID("_BlurPixels");
        static readonly int FirstInstanceId = Shader.PropertyToID("_FirstInstance");

        static readonly Bounds WorldBounds = new Bounds(Vector3.zero, new Vector3(2f * Reach, 2f * Reach, 2f * Reach));

        readonly Vector4[] rects = new Vector4[4];
        PeopleRenderer? people;
        Camera? camera;
        UniversalAdditionalCameraData? cameraData;
        Material? focus;
        Material? person;
        Mesh? quad;
        int rectCount;
        int personIndex = -1;
        bool hasUnit;
        Rect unit;

        /// <summary>Test hook: the draws issued the last time the camera rendered (0 to 2).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>True while a person or a unit is in focus.</summary>
        public bool Active => personIndex >= 0 || hasUnit;

        /// <summary>Gives the renderer the people it redraws and the camera it draws for. Call once, right after AddComponent.</summary>
        public void Init(PeopleRenderer source, Camera target)
        {
            people = source != null ? source : throw new ArgumentNullException(nameof(source));
            camera = target != null ? target : throw new ArgumentNullException(nameof(target));
            cameraData = target.GetUniversalAdditionalCameraData();
            focus = Make(FocusShaderName);
            focus.SetFloat(BrightnessId, Brightness);
            person = Make(PeopleShaderName);
            // Right after the blur, before every transparent.
            person.renderQueue = (int)RenderQueue.Transparent - 1;
            quad = Meshes.UnitQuad();
            Apply();
        }

        static Material Make(string name)
        {
            var shader = Shader.Find(name) ?? throw new InvalidOperationException("Shader " + name + " is missing");
            return new Material(shader) { name = name, enableInstancing = false };
        }

        /// <summary>
        /// The focus for this frame: the selected person's index in the uploaded people (-1 for none)
        /// and the selected unit's rectangle on the tower front in world units (null for none).
        /// </summary>
        public void SetFocus(int personRecord, Rect? unitRect)
        {
            var newUnit = unitRect ?? default;
            var newHas = unitRect.HasValue;
            if (personRecord == personIndex && newHas == hasUnit && newUnit == unit) return;
            personIndex = personRecord;
            hasUnit = newHas;
            unit = newUnit;
            Apply();
        }

        void Apply()
        {
            if (hasUnit)
            {
                // Four rectangles around the unit: under it, over it, then left and right of it.
                rects[0] = new Vector4(-Reach, -Reach, 2f * Reach, unit.yMin + Reach);
                rects[1] = new Vector4(-Reach, unit.yMax, 2f * Reach, Reach - unit.yMax);
                rects[2] = new Vector4(-Reach, unit.yMin, unit.xMin + Reach, unit.height);
                rects[3] = new Vector4(unit.xMax, unit.yMin, Reach - unit.xMax, unit.height);
                rectCount = 4;
            }
            else
            {
                rects[0] = new Vector4(-Reach, -Reach, 2f * Reach, 2f * Reach);
                rectCount = 1;
            }
            if (focus != null) focus.SetVectorArray(RectsId, rects);
            if (person != null) person.SetInteger(FirstInstanceId, Math.Max(0, personIndex));
            if (cameraData != null) cameraData.requiresColorOption = Active ? CameraOverrideOption.On : CameraOverrideOption.UsePipelineSettings;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            LastDrawCalls = 0;
            if (!Active || people == null || focus == null || person == null || quad == null) return;
            focus.SetFloat(BlurPixelsId, BlurPixelsAt1080 * rendering.pixelHeight / 1080f);
            var parameters = new RenderParams(focus)
            {
                worldBounds = WorldBounds,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in parameters, quad, 0, rectCount);
            LastDrawCalls = 1;

            if (personIndex < 0 || personIndex >= people.InstanceCount) return;
            var one = new RenderParams(person)
            {
                worldBounds = WorldBounds,
                matProps = people.Properties,
                camera = rendering,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMeshPrimitives(in one, quad, 0, 1);
            LastDrawCalls = 2;
        }

        void OnDestroy()
        {
            if (cameraData != null) cameraData.requiresColorOption = CameraOverrideOption.UsePipelineSettings;
            if (focus != null) Destroy(focus);
            if (person != null) Destroy(person);
            if (quad != null) Destroy(quad);
        }
    }
}

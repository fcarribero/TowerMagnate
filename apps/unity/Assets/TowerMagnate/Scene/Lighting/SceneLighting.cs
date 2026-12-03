using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The light until M7: one white directional light from the front left at intensity 1, no ambient
    /// but the tower shaders' ambient floor, no skybox, and a flat sky color behind everything (the
    /// camera's clear color).
    /// </summary>
    public sealed class SceneLighting : MonoBehaviour
    {
        /// <summary>The flat sky, #87b5e0.</summary>
        public static readonly Color SkyColor = new Color32(0x87, 0xb5, 0xe0, 0xff);

        /// <summary>Points the light toward +z, down and to the right, so it comes from the front left.</summary>
        public static readonly Quaternion Direction = Quaternion.Euler(25f, 35f, 0f);

        /// <summary>The global _AmbientFloor of the tower shaders: faces away from the light keep 35% of their color.</summary>
        public const float AmbientFloor = 0.35f;

        static readonly int AmbientFloorId = Shader.PropertyToID("_AmbientFloor");

        Light? sun;

        /// <summary>The directional light.</summary>
        public Light Sun => sun != null ? sun : throw new System.InvalidOperationException("SceneLighting.Create makes the light");

        /// <summary>Makes the light object and sets the render settings and the camera's clear color.</summary>
        public static SceneLighting Create(Camera camera)
        {
            var holder = new GameObject("SceneLighting");
            holder.transform.rotation = Direction;
            var light = holder.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = 1f;
            light.shadows = LightShadows.None;
            var lighting = holder.AddComponent<SceneLighting>();
            lighting.sun = light;

            RenderSettings.skybox = null;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = false;
            // Task 28 replaces it with the ambient of the sky.
            Shader.SetGlobalFloat(AmbientFloorId, AmbientFloor);

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyColor;
            return lighting;
        }
    }
}

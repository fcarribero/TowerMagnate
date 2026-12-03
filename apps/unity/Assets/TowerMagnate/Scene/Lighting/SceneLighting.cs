using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The light by sky phase: one directional light from the front left whose color and intensity
    /// follow LightKeys, and a flat ambient of the sky's horizon color times 0.35, through the ambient
    /// probe that SampleSH reads in the tower shaders (the indirect and instanced draws get it too).
    /// The key colors are used as linear multipliers: an sRGB byte over 255 reaches the shader as it is,
    /// not decoded, so white at 1.0 leaves the art's colors exact and night is a low blue, not black.
    /// A camera-facing face keeps at least LightState.BackWall (_BackWallTint), so the night art, which is
    /// already dark, is only tinted. The camera's clear color is the sky background of the phase. The weather's
    /// overcast grays the key and the ambient toward OVERCAST_TINT (LightKeys.WithOvercast) and the clear
    /// color toward OVERCAST_COLOR, as the sky shader grays the gradient. Apply runs once per rendered frame.
    /// </summary>
    public sealed class SceneLighting : MonoBehaviour
    {
        /// <summary>Points the light toward +z, down and to the right, so it comes from the front left.</summary>
        public static readonly Quaternion Direction = Quaternion.Euler(25f, 35f, 0f);

        static readonly int BackWallTintId = Shader.PropertyToID("_BackWallTint");

        Light? sun;
        Camera? clearCamera;
        GroundRenderer? ground;
        bool applied;
        SkyPhase lastPhase;
        float lastIntensity = -1f;
        float lastOvercast = -1f;

        /// <summary>The directional light.</summary>
        public Light Sun => sun != null ? sun : throw new System.InvalidOperationException("SceneLighting.Create makes the light");

        /// <summary>
        /// The dev console's `light` line: the sun's intensity instead of the key's, until it is set back
        /// to null (a shot sets it back at its start).
        /// </summary>
        public float? IntensityOverride { get; set; }

        /// <summary>The light state of the last Apply.</summary>
        public LightState State { get; private set; }

        /// <summary>Makes the light object and sets the render settings and the camera's clear color to noon.</summary>
        public static SceneLighting Create(Camera camera, GroundRenderer? ground = null)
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
            lighting.clearCamera = camera;
            lighting.ground = ground;

            RenderSettings.skybox = null;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            lighting.Apply(TimeOfDay.PhaseAt(12 * 360));
            return lighting;
        }

        /// <summary>
        /// Sets the light, the ambient, the ground's light and the clear color for a sky phase under the
        /// weather's overcast alpha (WeatherLook.Overcast). Changes only when the phase, the overcast or the override changed.
        /// </summary>
        public void Apply(SkyPhase phase, float overcast = 0f)
        {
            var intensity = IntensityOverride ?? LightKeys.At(phase).Intensity;
            if (applied && Same(phase, lastPhase) && intensity == lastIntensity && overcast == lastOvercast) return;
            applied = true;
            lastPhase = phase;
            lastIntensity = intensity;
            lastOvercast = overcast;
            var state = LightKeys.WithOvercast(LightKeys.At(phase), overcast);
            State = state;

            var light = Sun;
            // URP passes color.linear * intensity; .gamma makes .linear give back the key's numbers.
            light.color = Linear(state.Color).gamma;
            light.intensity = intensity;
            // The least light of a camera-facing face: the key's tint, scaled by the `light` override if any.
            var wallFloor = Linear(LightKeys.BackWallFloor(state.BackWall, state.Intensity, intensity));
            Shader.SetGlobalVector(BackWallTintId, new Vector4(wallFloor.r, wallFloor.g, wallFloor.b, 0f));

            var ambient = Linear(state.Ambient);
            RenderSettings.ambientLight = ambient.gamma;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(ambient);
            RenderSettings.ambientProbe = probe;

            if (clearCamera != null) clearCamera.backgroundColor = Linear(SkyColors.BackgroundAt(phase).Lerp(WeatherLook.OvercastColor, overcast)).gamma;
            if (ground != null)
            {
                // The ground faces up: the light's share on a face turned up, normalized to the back wall as TowerLit does, plus the ambient.
                var toLight = -(Direction * Vector3.forward);
                var backWall = Mathf.Max(Vector3.Dot(Vector3.back, toLight), 1e-3f);
                var diffuse = Mathf.Clamp01(Vector3.Dot(Vector3.up, toLight)) / backWall * intensity;
                var sunColor = Linear(state.Color);
                ground.Light(new Color(
                    Mathf.Min(1f, sunColor.r * diffuse + ambient.r),
                    Mathf.Min(1f, sunColor.g * diffuse + ambient.g),
                    Mathf.Min(1f, sunColor.b * diffuse + ambient.b)));
            }
        }

        static bool Same(SkyPhase a, SkyPhase b) => a.From == b.From && a.To == b.To && a.Mix == b.Mix;

        /// <summary>A 0 to 255 color as linear multipliers, 0 to 1.</summary>
        static Color Linear(Rgb color) => new Color((float)(color.R / 255.0), (float)(color.G / 255.0), (float)(color.B / 255.0), 1f);
    }
}

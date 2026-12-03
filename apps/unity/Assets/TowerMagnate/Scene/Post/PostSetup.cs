using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The post-processing: one global Volume made from code with Bloom, Tonemapping None and Depth of
    /// Field. Gaussian depth of field blurs from GaussianStartBehind units behind the tower front to
    /// GaussianEndBehind units behind it, so the tower stays sharp and the city blurs more with distance;
    /// LateUpdate moves the range with the camera distance after the camera moved. Bokeh focuses at
    /// the camera distance. The camera renders post-processing in HDR without MSAA. Mode and
    /// PostProcessing are the dev console's `dof` and `post` lines, for the cost measurement.
    /// </summary>
    public sealed class PostSetup : MonoBehaviour
    {
        /// <summary>
        /// The bloom threshold in linear light. URP's soft knee starts half way to the threshold, so at 2
        /// nothing at or below 1 (any lit art, the day sky, white walls at noon) blooms, and only HDR
        /// emission above 1 does: the lit windows at night, up to 1.5.
        /// </summary>
        public const float BloomThresholdLinear = 2f;
        public const float BloomIntensity = 0.6f;
        public const float BloomScatter = 0.65f;

        /// <summary>
        /// The global _BloomHeadroom of the tower shaders: a lit texel's channels past 1 (night emission,
        /// up to 1.5) are pushed this many times their excess further, so they pass the threshold. The
        /// screen clips at 1, so the drawn colors stay those of Task 28's night emission.
        /// </summary>
        public const float BloomHeadroom = 6f;

        static readonly int BloomHeadroomId = Shader.PropertyToID("_BloomHeadroom");

        /// <summary>The Bloom override's threshold, which URP takes in gamma space and decodes to BloomThresholdLinear.</summary>
        public static float BloomThreshold => Mathf.LinearToGammaSpace(BloomThresholdLinear);

        public const float GaussianStartBehind = 12f;
        public const float GaussianEndBehind = 400f;
        public const float GaussianMaxRadius = 1.5f;

        /// <summary>URP's largest focal length and widest aperture: the most blur Bokeh gives at these distances.</summary>
        public const float BokehFocalLength = 300f;
        public const float BokehAperture = 1f;

        Volume? volume;
        VolumeProfile? profile;
        DepthOfField? dof;
        Camera? camera;
        TowerCamera? towerCamera;
        UniversalAdditionalCameraData? cameraData;
        PostDofMode mode = PostDofMode.Gaussian;

        /// <summary>The global volume.</summary>
        public Volume Volume => volume != null ? volume : throw new System.InvalidOperationException("PostSetup.Create makes the volume");

        /// <summary>The depth of field mode. Gaussian unless the console set another.</summary>
        public PostDofMode Mode
        {
            get => mode;
            set
            {
                mode = value;
                if (dof != null) dof.mode.value = ModeOf(value);
            }
        }

        /// <summary>Whether the camera renders post-processing at all (`post on|off`).</summary>
        public bool PostProcessing
        {
            get => cameraData != null && cameraData.renderPostProcessing;
            set
            {
                if (cameraData != null) cameraData.renderPostProcessing = value;
            }
        }

        /// <summary>Makes the volume and its profile and turns post-processing on for the tower camera.</summary>
        public static PostSetup Create(TowerCamera tower)
        {
            var holder = new GameObject("PostVolume");
            var setup = holder.AddComponent<PostSetup>();
            setup.towerCamera = tower;
            setup.camera = tower.GetComponent<Camera>();

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "TowerPost";
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(BloomIntensity);
            bloom.scatter.Override(BloomScatter);
            var tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(TonemappingMode.None);
            var dof = profile.Add<DepthOfField>();
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianMaxRadius.Override(GaussianMaxRadius);
            dof.gaussianStart.Override(GaussianStartBehind);
            dof.gaussianEnd.Override(GaussianEndBehind);
            dof.focusDistance.Override(10f);
            dof.focalLength.Override(BokehFocalLength);
            dof.aperture.Override(BokehAperture);
            Shader.SetGlobalFloat(BloomHeadroomId, BloomHeadroom);
            setup.profile = profile;
            setup.dof = dof;

            var volume = holder.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            setup.volume = volume;

            var camera = setup.camera;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            setup.cameraData = data;
            setup.Follow();
            return setup;
        }

        static DepthOfFieldMode ModeOf(PostDofMode mode) =>
            mode == PostDofMode.Gaussian ? DepthOfFieldMode.Gaussian : mode == PostDofMode.Bokeh ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off;

        /// <summary>Back to the play look: Gaussian and post-processing on (each shot starts here).</summary>
        public void ResetLook()
        {
            Mode = PostDofMode.Gaussian;
            PostProcessing = true;
        }

        /// <summary>After the camera moved this frame.</summary>
        void LateUpdate() => Follow();

        void Follow()
        {
            if (dof == null || towerCamera == null) return;
            var distance = towerCamera.FocusDistance;
            dof.gaussianStart.value = distance + GaussianStartBehind;
            dof.gaussianEnd.value = distance + GaussianEndBehind;
            dof.focusDistance.value = distance;
        }

        void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }
    }
}

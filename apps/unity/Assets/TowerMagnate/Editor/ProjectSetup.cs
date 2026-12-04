using TowerMagnate.Client.Scene;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TowerMagnate.Client.Editor
{
    /// <summary>
    /// Puts the project settings in the state the client needs. Safe to run again.
    /// Run: Unity.exe -batchmode -nographics -projectPath apps/unity -executeMethod TowerMagnate.Client.Editor.ProjectSetup.Apply -logFile apps/unity/Logs/setup.log -quit
    /// </summary>
    public static class ProjectSetup
    {
        private const string SettingsFolder = "Assets/TowerMagnate/Settings";
        private const string PipelinePath = SettingsFolder + "/URP.asset";
        private const string RendererPath = SettingsFolder + "/URP_Renderer.asset";
        private const string ScenesFolder = "Assets/TowerMagnate/Scenes";
        private const string TowerScenePath = ScenesFolder + "/Tower.unity";
        private const string DefaultPostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        /// <summary>Assets URP creates at the root of Assets the first time a URP asset is assigned.</summary>
        private static readonly string[] UrpRootAssets =
        {
            "Assets/UniversalRenderPipelineGlobalSettings.asset",
            "Assets/DefaultVolumeProfile.asset",
        };

        public static void Apply()
        {
            var pipeline = PipelineAsset();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            ApplyQualityLevels(pipeline);
            ApplyPlayerSettings();
            foreach (var path in UrpRootAssets) MoveIntoSettings(path);
            EnsureTowerScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(TowerScenePath, true) };
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ProjectSetup: applied");
        }

        private static UniversalRenderPipelineAsset PipelineAsset()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder)) AssetDatabase.CreateFolder("Assets/TowerMagnate", "Settings");
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            renderer.renderingMode = RenderingMode.Forward;
            // URP's own "Create > URP Asset" menu gives the renderer the default post-processing resources.
            if (renderer.postProcessData == null)
            {
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(DefaultPostProcessDataPath);
            }
            EditorUtility.SetDirty(renderer);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 1;
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        /// <summary>Creates Tower.unity when it is missing: one object, Bootstrap, with TowerBootstrap. Everything else is made from code.</summary>
        private static void EnsureTowerScene()
        {
            if (AssetDatabase.LoadMainAssetAtPath(TowerScenePath) != null) return;
            if (!AssetDatabase.IsValidFolder(ScenesFolder)) AssetDatabase.CreateFolder("Assets/TowerMagnate", "Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Bootstrap", typeof(TowerBootstrap));
            if (!EditorSceneManager.SaveScene(scene, TowerScenePath)) Debug.LogError("ProjectSetup: cannot save " + TowerScenePath);
        }

        /// <summary>Moves an asset into Assets/TowerMagnate/Settings, keeping its GUID and the references to it.</summary>
        private static void MoveIntoSettings(string path)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) return;
            var error = AssetDatabase.MoveAsset(path, SettingsFolder + "/" + System.IO.Path.GetFileName(path));
            if (!string.IsNullOrEmpty(error)) Debug.LogError($"ProjectSetup: cannot move {path}: {error}");
        }

        /// <summary>Every quality level uses the pipeline, VSync count 1 and no MSAA.</summary>
        private static void ApplyQualityLevels(RenderPipelineAsset pipeline)
        {
            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            for (var index = 0; index < levels.arraySize; index++)
            {
                var level = levels.GetArrayElementAtIndex(index);
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
                level.FindPropertyRelative("vSyncCount").intValue = 1;
                level.FindPropertyRelative("antiAliasing").intValue = 0;
            }
            quality.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "TowerMagnate";
            PlayerSettings.productName = "Tower Magnate";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.gcIncremental = true;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;
            PlayerSettings.runInBackground = true;
            // Always a normal window with borders that the player can resize; its size is the resolution.
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = false;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;

            // No public API: 0 is the old Input Manager, 1 the Input System, 2 both.
            var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            player.FindProperty("activeInputHandler").intValue = 1;
            player.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

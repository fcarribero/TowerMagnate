using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerMagnate.Client.Editor
{
    /// <summary>
    /// Builds the player: Mono, Windows x86-64, Tower.unity. BuildDevelopment writes a development
    /// player to apps/unity/Build/Dev, BuildRelease a non-development one (without the Dev assembly,
    /// whose define constraint needs UNITY_EDITOR or DEVELOPMENT_BUILD) to apps/unity/Build/Release.
    /// Run: Unity.exe -batchmode -nographics -projectPath apps/unity -executeMethod TowerMagnate.Client.Editor.PlayerBuild.BuildDevelopment -logFile apps/unity/Logs/build.log -quit
    /// (scripts/unity/build.ps1 runs either). Exits with 1 when the build fails.
    /// </summary>
    public static class PlayerBuild
    {
        const string ScenePath = "Assets/TowerMagnate/Scenes/Tower.unity";
        const string DevelopmentPath = "Build/Dev/TowerMagnate.exe";
        const string ReleasePath = "Build/Release/TowerMagnate.exe";

        /// <summary>
        /// The shaders the client finds by name at run time (Shader.Find). Nothing references them
        /// from a scene or a material asset, so a player keeps them only as Always Included Shaders.
        /// </summary>
        public static readonly string[] RuntimeShaders =
        {
            "TowerMagnate/TowerBox",
            "TowerMagnate/TowerQuad",
            "TowerMagnate/People",
            "TowerMagnate/Car",
            "TowerMagnate/HeatOverlay",
            "TowerMagnate/Sky",
            "TowerMagnate/SkyObjects",
            "TowerMagnate/City",
            "TowerMagnate/Rain",
            "Hidden/TowerMagnate/UiComposite",
            "Hidden/TowerMagnate/Marker",
            "Hidden/TowerMagnate/PortraitBlit",
            "Hidden/TowerMagnate/PersonMark",
            "Hidden/TowerMagnate/StressDim",
            "Hidden/TowerMagnate/StressPeople",
            "Hidden/TowerMagnate/SelectionFocus",
            "Universal Render Pipeline/Unlit",
        };

        public static void BuildDevelopment() => Build(DevelopmentPath, BuildOptions.Development);

        public static void BuildRelease() => Build(ReleasePath, BuildOptions.None);

        static void Build(string outputPath, BuildOptions buildOptions)
        {
            try
            {
                IncludeRuntimeShaders();
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = outputPath,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = buildOptions,
                };
                var report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                Debug.Log("PlayerBuild: " + summary.result + " in " + summary.totalTime.TotalSeconds.ToString("0.0") + " s, " +
                          summary.totalErrors + " errors, " + Path.GetFullPath(outputPath));
                if (summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
            }
            catch (Exception error)
            {
                Debug.LogError("PlayerBuild: " + error);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Adds RuntimeShaders to Always Included Shaders in GraphicsSettings when they are missing. Safe to run again.</summary>
        public static void IncludeRuntimeShaders()
        {
            var settings = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            var list = settings.FindProperty("m_AlwaysIncludedShaders");
            var changed = false;
            foreach (var name in RuntimeShaders)
            {
                var shader = Shader.Find(name) ?? throw new InvalidOperationException("Shader " + name + " is missing");
                var present = false;
                for (var index = 0; index < list.arraySize; index++)
                {
                    if (list.GetArrayElementAtIndex(index).objectReferenceValue == shader) present = true;
                }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                changed = true;
            }
            if (!changed) return;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("PlayerBuild: added the runtime shaders to Always Included Shaders");
        }
    }
}

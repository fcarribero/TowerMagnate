using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds Scenes/Check.unity as a Windows x64 Mono development player into Build/Mono/.
/// -executeMethod PlayerCheck.Build -quit.
/// </summary>
public static class PlayerCheck
{
    private const string ScenePath = "Assets/Scenes/Check.unity";
    private const string PlayerPath = "Build/Mono/UnityCheck.exe";

    public static void MakeScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("MonoTimingPlayer").AddComponent<MonoTimingPlayer>();
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    public static void Build()
    {
        MakeScene();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = PlayerPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
        });
        Debug.Log("PlayerCheck: build " + report.summary.result);
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Player build failed: " + report.summary.result);
    }
}

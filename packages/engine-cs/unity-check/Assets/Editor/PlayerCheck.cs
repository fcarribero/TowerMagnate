using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds Scenes/Check.unity as a Windows x64 Mono development player into Build/Mono/
/// (-executeMethod PlayerCheck.Build -quit), or with High managed stripping into Build/MonoStripped/
/// (-executeMethod PlayerCheck.BuildStripped -quit).
/// </summary>
public static class PlayerCheck
{
    private const string ScenePath = "Assets/Scenes/Check.unity";
    private const string PlayerPath = "Build/Mono/UnityCheck.exe";
    private const string StrippedPlayerPath = "Build/MonoStripped/UnityCheck.exe";

    public static void MakeScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("MonoTimingPlayer").AddComponent<MonoTimingPlayer>();
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    public static void Build() => BuildPlayer(PlayerPath, null);

    /// <summary>
    /// The same Mono development player with ManagedStrippingLevel.High. Unity runs the same
    /// UnityLinker for Mono and IL2CPP, so this is the nearest check of stripping without IL2CPP.
    /// </summary>
    public static void BuildStripped() => BuildPlayer(StrippedPlayerPath, ManagedStrippingLevel.High);

    private static void BuildPlayer(string path, ManagedStrippingLevel? stripping)
    {
        MakeScene();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        var before = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone);
        BuildReport report;
        try
        {
            if (stripping.HasValue) PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, stripping.Value);
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            });
        }
        finally
        {
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, before);
        }
        Debug.Log("PlayerCheck: build " + path + " " + report.summary.result);
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Player build failed: " + report.summary.result);
    }
}

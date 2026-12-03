using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor entry point of the Mono timing: -executeMethod MonoTiming.Run. Reads
/// Fixtures/full-15k.tmsave (written by the bench's --write-full-tower) and exits 0 when the
/// timing ran.
/// </summary>
public static class MonoTiming
{
    public static void Run()
    {
        var code = 0;
        try
        {
            var project = Path.GetDirectoryName(Application.dataPath);
            MonoTimingCore.Run(Path.Combine(project, "Fixtures", "full-15k.tmsave"), Debug.Log);
        }
        catch (Exception error)
        {
            Debug.LogError("MonoTiming crashed: " + error);
            code = 1;
        }
        EditorApplication.Exit(code);
    }
}

using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor entry point of the trace checks (the checks live in Runtime/TraceChecks.cs so the
/// development player runs the same code). -executeMethod TraceCheck.Run exits with code 0 only when
/// every check passes.
/// </summary>
public static class TraceCheck
{
    public static void Run()
    {
        var fixtures = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Fixtures");
        var failures = TraceChecks.RunAll(fixtures, Debug.Log, Debug.LogError);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}

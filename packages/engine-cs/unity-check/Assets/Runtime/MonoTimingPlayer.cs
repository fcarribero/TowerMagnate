using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Runs the trace checks and the Mono timing in a development player, then quits. The fixture folder
/// comes from the command line: -checkFixtures followed by an absolute path. The exit code is 0 only
/// when every check passed and the timing ran.
/// </summary>
public sealed class MonoTimingPlayer : MonoBehaviour
{
    private void Start()
    {
        var code = 1;
        try
        {
            var fixtures = ArgumentAfter("-checkFixtures");
            if (fixtures == null) throw new InvalidOperationException("Pass -checkFixtures <folder>");
            var failures = TraceChecks.RunAll(fixtures, Debug.Log, Debug.LogError);
            MonoTimingCore.Run(Path.Combine(fixtures, "full-15k.tmsave"), Debug.Log);
            code = failures == 0 ? 0 : 1;
        }
        catch (Exception error)
        {
            Debug.LogError("MonoTimingPlayer crashed: " + error);
        }
        Application.Quit(code);
    }

    private static string ArgumentAfter(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (var index = 0; index + 1 < args.Length; index++)
        {
            if (args[index] == name) return args[index + 1];
        }
        return null;
    }
}

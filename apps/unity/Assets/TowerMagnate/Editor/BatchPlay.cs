using System;
using System.Diagnostics;
using TowerMagnate.Client.Dev;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TowerMagnate.Client.Editor
{
    /// <summary>
    /// Plays Tower.unity in a batch-mode editor for -tmPerf seconds, then exits: 0 when nothing was
    /// logged as an error, else 1. Entering play mode reloads the domain and drops the
    /// -executeMethod continuation, so Run keeps its state in SessionState and the static
    /// constructor, run again after the reload, picks it up. The -tm arguments reach play mode
    /// through the command line and DevAttach, as in a player.
    /// Run (without -quit): Unity.exe -batchmode -projectPath apps/unity -executeMethod TowerMagnate.Client.Editor.BatchPlay.Run -logFile apps/unity/Logs/m1.log -tmTower full-15k -tmSpeed 5 -tmOverlayLog -tmPerf 20
    /// </summary>
    [InitializeOnLoad]
    public static class BatchPlay
    {
        const string ScenePath = "Assets/TowerMagnate/Scenes/Tower.unity";
        const string ActiveKey = "tm.batchplay.active";
        const string SecondsKey = "tm.batchplay.seconds";
        const string StartedKey = "tm.batchplay.started";
        const double DefaultSeconds = 60;
        /// <summary>How long play mode may take to start before the run counts as failed.</summary>
        const double StartLimitSeconds = 600;

        static bool hooked;
        static double seconds;
        static Stopwatch? played;
        static volatile string? firstError;

        static BatchPlay()
        {
            if (SessionState.GetBool(ActiveKey, false)) Hook();
        }

        public static void Run()
        {
            var args = LaunchArguments.Parse(Environment.GetCommandLineArgs());
            var length = args.PerfSeconds ?? DefaultSeconds;
            EditorSceneManager.OpenScene(ScenePath);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetFloat(SecondsKey, (float)length);
            SessionState.SetString(StartedKey, DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log("BatchPlay: playing " + ScenePath + " for " + length + " s");
            // Hooked here too, in case entering play mode does not reload the domain.
            Hook();
            EditorApplication.EnterPlaymode();
        }

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            seconds = SessionState.GetFloat(SecondsKey, (float)DefaultSeconds);
            Application.logMessageReceivedThreaded += NoteError;
            EditorApplication.update += Tick;
        }

        static void NoteError(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            // The editor's search indexer throws once in batch mode, from its startup call that runs again
            // after the play mode domain reload, so after play has started. It is not the game's error.
            if (IsSearchIndexerStartupError(message, stackTrace)) return;
            if (firstError == null) firstError = message;
        }

        /// <summary>
        /// ArgumentOutOfRangeException from SearchDatabase.EnumerateAll called by SearchInit.IndexationOnStartup.
        /// Turning the indexer off is a per-user preference (UserSettings/Search.settings, not committed).
        /// </summary>
        static bool IsSearchIndexerStartupError(string message, string? stackTrace)
        {
            return message.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal)
                && stackTrace != null
                && stackTrace.Contains("UnityEditor.Search.SearchDatabase")
                && stackTrace.Contains("EnumerateAll")
                && stackTrace.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                if (played != null)
                {
                    Finish("play mode ended after " + played.Elapsed.TotalSeconds.ToString("0.0") + " s");
                    return;
                }
                var started = new DateTime(long.Parse(SessionState.GetString(StartedKey, "0"), System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc);
                if ((DateTime.UtcNow - started).TotalSeconds > StartLimitSeconds + seconds)
                {
                    Finish("play mode did not start within " + StartLimitSeconds + " s");
                }
                return;
            }
            if (played == null)
            {
                played = Stopwatch.StartNew();
                return;
            }
            if (played.Elapsed.TotalSeconds >= seconds) Finish(null);
        }

        static void Finish(string? failure)
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(ActiveKey);
            SessionState.EraseFloat(SecondsKey);
            SessionState.EraseString(StartedKey);
            var error = failure ?? firstError;
            if (error == null)
            {
                Debug.Log("BatchPlay: played " + seconds + " s without errors");
                EditorApplication.Exit(0);
            }
            else
            {
                // Logged as a warning so the summary itself does not count as the error.
                Debug.LogWarning("BatchPlay: failed: " + error);
                EditorApplication.Exit(1);
            }
        }
    }
}

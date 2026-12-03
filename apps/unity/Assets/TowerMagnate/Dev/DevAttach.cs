using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Attaches the dev tools to the bootstrap before the scene loads. A release player has no Dev
    /// assembly, so there the hook stays null and the bootstrap runs on its own.
    /// </summary>
    public static class DevAttach
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            PerfRecorder.SceneStartSeconds = Time.realtimeSinceStartupAsDouble;
            TowerBootstrap.StartupHook = AttachFromCommandLine;
        }

        static void AttachFromCommandLine(TowerBootstrap bootstrap) => Attach(bootstrap, LaunchArguments.Parse(Environment.GetCommandLineArgs()));

        /// <summary>
        /// Attaches the dev tools for these arguments. It runs as the startup hook, before the UI
        /// hook, so -tmNoUi clears the UI hook in time.
        /// </summary>
        public static void Attach(TowerBootstrap bootstrap, LaunchArguments args)
        {
            if (args.NoUi) TowerBootstrap.UiHook = null;
            else AttachGallery(bootstrap, args.UiGallery);
            if (args.Tower != null)
            {
                if (Array.IndexOf(DevTowers.Names, args.Tower) >= 0) bootstrap.StartSource = DevTowers.Load(args.Tower);
                else Debug.LogWarning("DevAttach: -tmTower " + args.Tower + " is not a dev tower; ignored");
            }
            if (args.Speed != null) bootstrap.InitialSpeed = args.Speed.Value;

            var target = bootstrap.gameObject;
            var overlay = target.AddComponent<DebugOverlay>();
            overlay.LogLines = args.OverlayLog;
            // Screenshot and measured runs start without it; F9 still shows it.
            if (args.NoOverlay || args.ShotsPlan != null || args.PerfOut != null || args.PerfSeconds != null) overlay.Visible = false;
            target.AddComponent<DevKeys>();
            var runner = target.AddComponent<ConsoleRunner>();
            var console = target.AddComponent<DevConsole>();
            CameraInput.KeysBlocked = () => console != null && console.HasFocus;

            var startup = new List<string>();
            if (args.Hour != null) startup.Add("hour " + args.Hour.Value.ToString(CultureInfo.InvariantCulture));
            startup.AddRange(args.ConsoleLines);
            if (startup.Count > 0) runner.EnqueueAfterStart(startup);

            // In the editor -tmPerf alone is BatchPlay's run length, so the recorder also needs -tmPerfOut there.
            if (args.PerfSeconds != null && (!Application.isEditor || args.PerfOut != null))
            {
                var path = args.PerfOut ?? Path.Combine(Application.persistentDataPath, "perf.json");
                if (args.PerfOut == null) Debug.LogWarning("DevAttach: -tmPerf without -tmPerfOut writes " + path);
                bootstrap.MeasureAllocations = true;
                target.AddComponent<PerfRecorder>().Configure(args.PerfSeconds.Value, path, args.Tower ?? "default");
            }
        }

        /// <summary>
        /// The UI attaches after this hook, so the gallery waits for UiRoot.Attached of this
        /// bootstrap: it registers the shot screen <c>gallery</c>, and with -tmUiGallery opens it.
        /// The handler removes itself once that bootstrap's UI attached or the bootstrap is gone.
        /// </summary>
        static void AttachGallery(TowerBootstrap bootstrap, bool open)
        {
            Action<UiRoot>? handler = null;
            handler = root =>
            {
                if (bootstrap != null && root.Bootstrap != bootstrap) return;
                UiRoot.Attached -= handler;
                if (bootstrap == null) return;
                UiGallery.Register(root);
                if (open) UiGallery.Open(root);
            };
            UiRoot.Attached += handler;
        }
    }
}

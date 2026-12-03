using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Renders a shot plan to PNGs. For each shot: load the tower, run to the hour, force the weather
    /// look, place the camera, run the console commands, run waitSteps at the shot's speed, wait two
    /// frames and render the main camera at the shot's size (see Render).
    /// A step that fails throws, which ends the run.
    /// </summary>
    public sealed class ShotRunner
    {
        /// <summary>Real seconds any one wait may take: a 15k load, a run to an hour or waitSteps at speed 1.</summary>
        const float WaitLimitSeconds = 600f;

        readonly TowerBootstrap bootstrap;
        readonly ConsoleRunner console;
        string? lineMessage;
        bool lineOk;
        bool lineDone;

        public ShotRunner(TowerBootstrap bootstrap)
        {
            this.bootstrap = bootstrap;
            console = bootstrap.GetComponent<ConsoleRunner>() ?? throw new InvalidOperationException("ShotRunner needs the ConsoleRunner that DevAttach adds");
        }

        /// <summary>apps/unity/Shots in the editor, Shots next to the data folder in a player.</summary>
        public static string OutputDirectory => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Shots");

        /// <summary>Every PNG this runner wrote, full paths in order.</summary>
        public List<string> Written { get; } = new List<string>();

        public IEnumerator Run(ShotPlan plan, string outputDirectory, string? onlyPrefix)
        {
            Directory.CreateDirectory(outputDirectory);
            // IMGUI is drawn after the camera, so it never reaches a render request; hidden anyway so a
            // shot run costs what a plain frame costs.
            var overlay = bootstrap.GetComponent<DebugOverlay>();
            if (overlay != null) overlay.Visible = false;
            console.LineFinished += NoteLine;
            try
            {
                foreach (var shot in plan.Shots)
                {
                    if (!string.IsNullOrEmpty(onlyPrefix) && !shot.Name.StartsWith(onlyPrefix, StringComparison.Ordinal)) continue;
                    yield return RunShot(shot, outputDirectory);
                }
            }
            finally
            {
                console.LineFinished -= NoteLine;
                bootstrap.TowerCamera.RenderSize = null;
            }
        }

        IEnumerator RunShot(ShotPlan.Shot shot, string outputDirectory)
        {
            Debug.Log("shots: " + shot.Name);
            var host = bootstrap.Host;
            // A shot's light, dof and post lines hold for that shot only.
            bootstrap.Lighting.IntensityOverride = null;
            bootstrap.Post.ResetLook();

            var epoch = (bootstrap.Frame?.TowerEpoch ?? 0) + 1;
            host.Replace(LoadTower(shot));
            yield return Until(
                () =>
                {
                    var frame = bootstrap.Frame;
                    if (frame != null && frame.TowerEpoch >= epoch && frame.Phase == HostPhase.Failed) throw Failure(shot, "the tower did not load");
                    return frame != null && frame.TowerEpoch >= epoch && frame.Phase == HostPhase.Running;
                },
                shot,
                "the tower to load");
            host.SetSpeed(0);

            // The console's hour line runs DevRequest.RunToHour and waits for the step it reaches.
            yield return Line(shot, "hour " + shot.Hour.ToString("0.####", CultureInfo.InvariantCulture));
            yield return Line(shot, "weather " + shot.Weather);

            // The camera frames the shot as a screen of the shot's size would, limits included.
            var towerCamera = bootstrap.TowerCamera;
            towerCamera.RenderSize = new Vector2Int(shot.Width, shot.Height);
            towerCamera.SetZoom(shot.Zoom, null, CameraMath.CloseUpZoom);
            towerCamera.Advance(CameraMath.ZoomEaseSeconds);
            towerCamera.CenterOn(shot.Center[0], shot.Center[1]);

            foreach (var command in shot.Commands) yield return Line(shot, command);

            if (shot.UntilSitePercent.HasValue)
            {
                var percent = shot.UntilSitePercent.Value;
                host.SetSpeed(GameClock.Multipliers.Length - 1);
                var seen = false;
                yield return Until(() => SiteReached(shot, percent, ref seen), shot, "a site at " + percent + "%");
            }

            host.SetSpeed(shot.Speed);
            if (shot.WaitSteps > 0)
            {
                if (shot.Speed == 0)
                {
                    yield return Line(shot, "step " + shot.WaitSteps.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    // At a running speed the clock takes the steps, so motion looks as it does in play.
                    var target = bootstrap.Frame!.Step + shot.WaitSteps;
                    yield return Until(() => bootstrap.Frame!.Step >= target, shot, shot.WaitSteps + " steps at speed " + shot.Speed);
                }
            }

            yield return null;
            yield return null;

            var camera = towerCamera.GetComponent<Camera>();
            var names = new List<string>(shot.FileNames());
            for (var index = 0; index < names.Count; index++)
            {
                if (index > 0)
                {
                    var next = Time.realtimeSinceStartup + shot.Sequence!.IntervalMs / 1000f;
                    do yield return null;
                    while (Time.realtimeSinceStartup < next);
                    // A sequence may pan the camera by a set amount between frames (world units).
                    var pan = shot.Sequence.PanPerFrame;
                    if (pan != null)
                    {
                        towerCamera.MoveBy(pan[0], pan[1]);
                        // Renderers that follow the camera do so in LateUpdate.
                        yield return null;
                    }
                }
                var path = Path.Combine(outputDirectory, names[index] + ".png");
                Capture(camera, shot.Width, shot.Height, path);
                Written.Add(path);
                Debug.Log("shots: wrote " + path);
            }
        }

        static TowerSource LoadTower(ShotPlan.Shot shot)
        {
            var seed = shot.NewTowerSeed;
            TowerSource source;
            if (seed == null)
            {
                source = DevTowers.Load(shot.Tower);
            }
            else
            {
                source = TowerSource.New(seed.Value);
                // Local-only, like the console's new tower, so the hour line may run it.
                source.LocalOnly = true;
            }
            source.LookStep = shot.LookStep;
            return source;
        }

        /// <summary>
        /// Renders the camera into a width by height ARGB32 sRGB render texture through a URP render
        /// request and writes it as a PNG. The sRGB target clips and encodes like the screen; a half-float
        /// target would hold linear values, which EncodeToPNG does not take.
        /// </summary>
        public static void Capture(Camera camera, int width, int height, string path)
        {
            var texture = Render(camera, width, height);
            try
            {
                var folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.Destroy(texture);
            }
        }

        /// <summary>
        /// Renders the camera through a URP render request and reads it back as an sRGB RGBA32 texture, as
        /// the screen shows it: channels clipped to 0 to 1 and encoded to sRGB. The request target is
        /// half float, because URP gives the camera's intermediate color buffer the format of the request's
        /// target, and an 8-bit target would clip the HDR emission before bloom sees it. The volume stack is
        /// blended first. The caller destroys the texture.
        /// </summary>
        public static Texture2D Render(Camera camera, int width, int height)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest();
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new InvalidOperationException("The render pipeline does not take a single camera request");
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "ShotTarget" };
            var linear = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create();
                request.destination = target;
                // URP updates the volume stack only in its own camera loop, which a render request skips
                // (and batch mode never runs): the post-processing volumes are blended here as that loop would.
                var data = camera.GetUniversalAdditionalCameraData();
                VolumeManager.instance.ResetMainStack();
                VolumeManager.instance.Update(camera.transform, data.volumeLayerMask);
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                linear.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                linear.Apply(false);
                var source = linear.GetPixels();
                var pixels = new Color32[source.Length];
                for (var i = 0; i < source.Length; i++)
                {
                    var c = source[i];
                    pixels[i] = new Color32(Srgb(c.r), Srgb(c.g), Srgb(c.b), 255);
                }
                texture.SetPixels32(pixels);
                texture.Apply(false);
                return texture;
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(linear);
            }
        }

        /// <summary>A linear channel clipped to 0 to 1 and encoded as an sRGB byte.</summary>
        static byte Srgb(float linear)
        {
            var c = Mathf.Clamp01(linear);
            var encoded = c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
            return (byte)Mathf.Round(encoded * 255f);
        }

        IEnumerator Line(ShotPlan.Shot shot, string line)
        {
            // Lines queued by someone else (a -tmConsole script) finish first, so the next result is this line's.
            yield return Until(() => !console.Busy, shot, "the console to be free");
            lineDone = false;
            console.Enqueue(line);
            // The runner has its own line timeout; this limit only guards against a runner that never answers.
            yield return Until(() => lineDone, shot, "'" + line + "'");
            if (!lineOk) throw Failure(shot, "'" + line + "' " + lineMessage);
        }

        void NoteLine(string message, bool ok)
        {
            lineMessage = message;
            lineOk = ok;
            lineDone = true;
        }

        /// <summary>Whether a site of the newest frame is at least percent built; throws when the sites seen before are all gone.</summary>
        bool SiteReached(ShotPlan.Shot shot, int percent, ref bool seen)
        {
            var sites = bootstrap.Frame?.Layout?.Sites;
            if (sites == null) return false;
            if (sites.Length == 0)
            {
                if (seen) throw Failure(shot, "the sites finished before " + percent + "%");
                return false;
            }
            seen = true;
            foreach (var site in sites)
            {
                if (site.Percent >= percent) return true;
            }
            return false;
        }

        static IEnumerator Until(Func<bool> condition, ShotPlan.Shot shot, string what)
        {
            var deadline = Time.realtimeSinceStartup + WaitLimitSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) throw Failure(shot, "timed out waiting for " + what);
                yield return null;
            }
        }

        static Exception Failure(ShotPlan.Shot shot, string message) => new InvalidOperationException("shot " + shot.Name + ": " + message);
    }
}

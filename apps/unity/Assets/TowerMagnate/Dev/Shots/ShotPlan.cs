using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The screenshot plan, Dev/shots.json: <c>{ "shots": [ { "name", "tower", "hour", "weather", "center",
    /// "zoom", "width", "height", "speed", "waitSteps", "commands", "sequence", "lookStep", "ui" } ] }</c>.
    /// </summary>
    public sealed class ShotPlan
    {
        static readonly string[] WeatherKinds = { "sunny", "cloudy", "rain" };

        [JsonProperty("shots")]
        public List<Shot> Shots { get; set; } = new List<Shot>();

        /// <summary>Parses and checks a plan; a bad plan throws FormatException naming the shot.</summary>
        public static ShotPlan Parse(string json)
        {
            var plan = JsonConvert.DeserializeObject<ShotPlan>(json) ?? throw new FormatException("shots.json is empty");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var shot in plan.Shots)
            {
                shot.Check();
                if (!names.Add(shot.Name)) throw new FormatException("shot " + shot.Name + " appears twice");
            }
            return plan;
        }

        public sealed class Shot
        {
            [JsonProperty("name")] public string Name { get; set; } = "";

            /// <summary>A dev tower name or <c>new:&lt;seed&gt;</c>.</summary>
            [JsonProperty("tower")] public string Tower { get; set; } = "";

            [JsonProperty("hour")] public double Hour { get; set; }

            [JsonProperty("weather")] public string Weather { get; set; } = "sunny";

            /// <summary>The world point (x, y) at the middle of the view.</summary>
            [JsonProperty("center")] public float[] Center { get; set; } = Array.Empty<float>();

            /// <summary>1 to 4 as the player zooms, or up to CameraMath.CloseUpZoom for a close-up.</summary>
            [JsonProperty("zoom")] public int Zoom { get; set; } = 2;

            [JsonProperty("width")] public int Width { get; set; } = 1920;

            [JsonProperty("height")] public int Height { get; set; } = 1080;

            [JsonProperty("speed")] public int Speed { get; set; }

            [JsonProperty("waitSteps")] public int WaitSteps { get; set; }

            /// <summary>
            /// Null, or a percent: after the commands the tower runs at the top speed until a
            /// construction site is at least this far built, before speed and waitSteps apply.
            /// </summary>
            [JsonProperty("untilSitePercent")] public int? UntilSitePercent { get; set; }

            /// <summary>Console lines run after the hour is reached and before waitSteps.</summary>
            [JsonProperty("commands")] public List<string> Commands { get; set; } = new List<string>();

            /// <summary>
            /// Null, or a step: every unit of a seeded-look type gets the look the engine gives at a
            /// move-in on that step (TowerSource.LookStep), so the shot shows furnished rooms. On a
            /// tower whose units were placed at step 0, 0 gives the looks they would have had when built.
            /// </summary>
            [JsonProperty("lookStep")] public double? LookStep { get; set; }

            /// <summary>Null for one PNG, else <c>count</c> PNGs <c>intervalMs</c> apart.</summary>
            [JsonProperty("sequence")] public ShotSequence? Sequence { get; set; }

            /// <summary>Null for the scene alone, or what the UI shows; the runner composites the UI over the camera image.</summary>
            [JsonProperty("ui")] public UiShotSpec? Ui { get; set; }

            /// <summary>The seed of a <c>new:&lt;seed&gt;</c> tower, null for a dev tower.</summary>
            public uint? NewTowerSeed =>
                Tower.StartsWith("new:", StringComparison.Ordinal)
                && uint.TryParse(Tower.Substring(4), NumberStyles.None, CultureInfo.InvariantCulture, out var seed)
                    ? seed
                    : (uint?)null;

            /// <summary>The PNG names without extension: the name, or name-01 to name-NN for a sequence.</summary>
            public IEnumerable<string> FileNames()
            {
                if (Sequence == null)
                {
                    yield return Name;
                    yield break;
                }
                for (var index = 1; index <= Sequence.Count; index++) yield return Name + "-" + index.ToString("00", CultureInfo.InvariantCulture);
            }

            internal void Check()
            {
                if (string.IsNullOrWhiteSpace(Name) || Name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
                    throw new FormatException("a shot needs a file-safe name, got '" + Name + "'");
                if (NewTowerSeed == null && Array.IndexOf(DevTowers.Names, Tower) < 0) Fail("tower must be a dev tower name or new:<seed>, got '" + Tower + "'");
                if (!(Hour >= 0 && Hour < 24)) Fail("hour must be at least 0 and below 24");
                if (Array.IndexOf(WeatherKinds, Weather) < 0) Fail("weather must be sunny, cloudy or rain");
                if (Center == null || Center.Length != 2) Fail("center must be [x, y]");
                if (Zoom < 1 || Zoom > CameraMath.CloseUpZoom) Fail("zoom must be 1 to " + CameraMath.CloseUpZoom);
                if (LookStep.HasValue && !(LookStep.Value >= 0)) Fail("lookStep must not be negative");
                if (Width < 1 || Height < 1 || Width > 8192 || Height > 8192) Fail("width and height must be 1 to 8192");
                if (Speed < 0 || Speed > 4) Fail("speed must be 0 to 4");
                if (WaitSteps < 0) Fail("waitSteps must not be negative");
                if (UntilSitePercent.HasValue && (UntilSitePercent.Value < 0 || UntilSitePercent.Value > 99)) Fail("untilSitePercent must be 0 to 99");
                if (Commands == null) Commands = new List<string>();
                if (Sequence != null && (Sequence.Count < 1 || Sequence.Count > 99 || Sequence.IntervalMs < 0))
                    Fail("sequence count must be 1 to 99 and intervalMs not negative");
                if (Sequence?.PanPerFrame != null && Sequence.PanPerFrame.Length != 2) Fail("sequence panPerFrame must be [dx, dy]");
                var uiProblem = Ui?.Problem();
                if (uiProblem != null) Fail(uiProblem);
            }

            void Fail(string message) => throw new FormatException("shot " + Name + ": " + message);
        }

        public sealed class ShotSequence
        {
            [JsonProperty("count")] public int Count { get; set; }

            [JsonProperty("intervalMs")] public int IntervalMs { get; set; }

            /// <summary>Null, or [dx, dy]: the camera moves by that many world units before each frame after the first.</summary>
            [JsonProperty("panPerFrame")] public float[]? PanPerFrame { get; set; }
        }
    }
}

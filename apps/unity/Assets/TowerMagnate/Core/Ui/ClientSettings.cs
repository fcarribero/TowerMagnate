using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The player's settings, kept in settings.json (SettingsStore). Each field read from the file
    /// that is missing, unknown or not a value the setting takes keeps its default.
    /// </summary>
    public sealed class ClientSettings
    {
        public const string Window = "window";
        public const string Fullscreen = "fullscreen";
        public const string Borderless = "borderless";

        /// <summary>The smallest resolution offered (1280 x 720).</summary>
        public const int MinWidth = 1280;
        public const int MinHeight = 720;

        /// <summary><c>window</c>, <c>fullscreen</c> or <c>borderless</c>.</summary>
        public string DisplayMode { get; set; } = Borderless;

        /// <summary>The resolution; null for the monitor's own. Both are set or neither.</summary>
        public int? Width { get; set; }

        public int? Height { get; set; }

        public bool VSync { get; set; } = true;

        /// <summary>"Tamaño de la interfaz", one of UiScale.SizeSettings.</summary>
        public float UiSize { get; set; } = 1.0f;

        public bool AnimateNews { get; set; } = true;

        /// <summary>The speed index the speed row picked last, 1 to 5.</summary>
        public int Speed { get; set; } = GameSpeeds.Slowest;

        public bool AutoPauseBomb { get; set; } = true;

        public bool AutoPauseFire { get; set; } = true;

        public bool AutoPauseVip { get; set; } = true;

        public bool InfiniteMoney { get; set; }

        /// <summary>Reads settings.json text; anything that is not a JSON object gives the defaults.</summary>
        public static ClientSettings FromJson(string json)
        {
            var settings = new ClientSettings();
            JObject root;
            try
            {
                if (!(JToken.Parse(json) is JObject parsed)) return settings;
                root = parsed;
            }
            catch (JsonException)
            {
                return settings;
            }

            var mode = String(root, "displayMode");
            if (mode == Window || mode == Fullscreen || mode == Borderless) settings.DisplayMode = mode;
            var width = Int(root, "width");
            var height = Int(root, "height");
            if (width.HasValue && height.HasValue && width.Value >= MinWidth && height.Value >= MinHeight)
            {
                settings.Width = width;
                settings.Height = height;
            }
            settings.VSync = Bool(root, "vSync") ?? settings.VSync;
            var size = Number(root, "uiSize");
            if (size.HasValue)
            {
                foreach (var allowed in UiScale.SizeSettings)
                {
                    if (Math.Abs(allowed - size.Value) < 1e-4) settings.UiSize = allowed;
                }
            }
            settings.AnimateNews = Bool(root, "animateNews") ?? settings.AnimateNews;
            var speed = Int(root, "speed");
            if (speed.HasValue && speed.Value >= GameSpeeds.Slowest && speed.Value <= GameSpeeds.Fastest) settings.Speed = speed.Value;
            settings.AutoPauseBomb = Bool(root, "autoPauseBomb") ?? settings.AutoPauseBomb;
            settings.AutoPauseFire = Bool(root, "autoPauseFire") ?? settings.AutoPauseFire;
            settings.AutoPauseVip = Bool(root, "autoPauseVip") ?? settings.AutoPauseVip;
            settings.InfiniteMoney = Bool(root, "infiniteMoney") ?? settings.InfiniteMoney;
            return settings;
        }

        /// <summary>The settings as settings.json text, indented so a person can read it.</summary>
        public string ToJson()
        {
            var root = new JObject
            {
                ["displayMode"] = DisplayMode,
                ["width"] = Width.HasValue ? new JValue(Width.Value) : JValue.CreateNull(),
                ["height"] = Height.HasValue ? new JValue(Height.Value) : JValue.CreateNull(),
                ["vSync"] = VSync,
                ["uiSize"] = Math.Round((double)UiSize, 4),
                ["animateNews"] = AnimateNews,
                ["speed"] = Speed,
                ["autoPauseBomb"] = AutoPauseBomb,
                ["autoPauseFire"] = AutoPauseFire,
                ["autoPauseVip"] = AutoPauseVip,
                ["infiniteMoney"] = InfiniteMoney,
            };
            return root.ToString(Formatting.Indented);
        }

        /// <summary>A copy, so a change is saved only when it is made on purpose.</summary>
        public ClientSettings Copy() => (ClientSettings)MemberwiseClone();

        static string? String(JObject root, string name) =>
            root.TryGetValue(name, out var token) && token.Type == JTokenType.String ? (string?)token : null;

        static bool? Bool(JObject root, string name) =>
            root.TryGetValue(name, out var token) && token.Type == JTokenType.Boolean ? (bool)token : (bool?)null;

        static double? Number(JObject root, string name) =>
            root.TryGetValue(name, out var token) && (token.Type == JTokenType.Float || token.Type == JTokenType.Integer) ? (double)token : (double?)null;

        static int? Int(JObject root, string name)
        {
            var value = Number(root, name);
            if (!value.HasValue || value.Value != Math.Floor(value.Value) || value.Value < int.MinValue || value.Value > int.MaxValue) return null;
            return (int)value.Value;
        }
    }
}

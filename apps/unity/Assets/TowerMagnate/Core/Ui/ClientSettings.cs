using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The player's settings, kept in settings.json (SettingsStore). Each field read from the file
    /// that is missing, unknown or not a value the setting takes keeps its default. The game always
    /// runs in a window the player can resize, so there is no display mode or resolution; the
    /// displayMode, width and height of an older file are ignored and dropped at the next save.
    /// </summary>
    public sealed class ClientSettings
    {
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

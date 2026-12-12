using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The <c>ui</c> object of a screenshot: what the UI shows when the shot is taken. A shot without
    /// it renders the scene alone. UiDriver applies it; each field is handled by the task that builds
    /// that part of the UI.
    /// </summary>
    public sealed class UiShotSpec
    {
        public static readonly string[] Screens = { "game", "login", "register", "connecting", "loading", "stale", "cannotPlay", "failed", "tooSmall", "gallery" };

        public static readonly string[] Overlays = { "normal", "evaluation", "price", "hotel", "noise", "dirt", "stress" };

        public const string DefaultScreen = "game";
        public const string DefaultTool = "inspect";
        public const string DefaultOverlay = "normal";

        [JsonProperty("screen")] public string Screen { get; set; } = DefaultScreen;

        /// <summary>A tool id: inspect, bulldozer, hand or a unit type.</summary>
        [JsonProperty("tool")] public string Tool { get; set; } = DefaultTool;

        /// <summary>The open category tab; null is the tool's category, else structure.</summary>
        [JsonProperty("category")] public string? Category { get; set; }

        /// <summary>The world point (x, y) under the pointer.</summary>
        [JsonProperty("pointer")] public float[]? Pointer { get; set; }

        /// <summary>A press at the first world point held at the second.</summary>
        [JsonProperty("drag")] public float[][]? Drag { get; set; }

        /// <summary>A click (press and release) at the pointer, after it moved there; needs a pointer.</summary>
        [JsonProperty("click")] public bool Click { get; set; }

        /// <summary>Windows to open in order; inspection windows name their target (<c>unit:u12</c>, <c>shaft:auto:cars</c>).</summary>
        [JsonProperty("open")] public List<string> Open { get; set; } = new List<string>();

        [JsonProperty("overlay")] public string Overlay { get; set; } = DefaultOverlay;

        /// <summary>A dialog id to show, or null.</summary>
        [JsonProperty("dialog")] public string? Dialog { get; set; }

        /// <summary>News keys pushed through the notice queue with sample parameters, the last one on the line.</summary>
        [JsonProperty("notices")] public List<string> Notices { get; set; } = new List<string>();

        /// <summary>The "Tamaño de la interfaz" setting, one of UiScale.SizeSettings.</summary>
        [JsonProperty("size")] public float Size { get; set; } = 1.0f;

        /// <summary>The first problem of the spec, or null when it is valid. Lists left null by the JSON become empty.</summary>
        public string? Problem()
        {
            if (Screen == null || Array.IndexOf(Screens, Screen) < 0) return "ui.screen must be one of " + string.Join(", ", Screens) + ", got '" + Screen + "'";
            if (string.IsNullOrEmpty(Tool)) return "ui.tool must not be empty";
            if (Overlay == null || Array.IndexOf(Overlays, Overlay) < 0) return "ui.overlay must be one of " + string.Join(", ", Overlays) + ", got '" + Overlay + "'";
            if (Array.IndexOf(UiScale.SizeSettings, Size) < 0)
                return "ui.size must be one of 0.85, 1.0, 1.15 or 1.3, got " + Size.ToString(CultureInfo.InvariantCulture);
            if (Pointer != null && Pointer.Length != 2) return "ui.pointer must be [x, y]";
            if (Click && Pointer == null) return "ui.click needs a ui.pointer";
            if (Drag != null && (Drag.Length != 2 || Drag[0] == null || Drag[0].Length != 2 || Drag[1] == null || Drag[1].Length != 2))
                return "ui.drag must be [[x, y], [x, y]]";
            if (Open == null) Open = new List<string>();
            if (Notices == null) Notices = new List<string>();
            foreach (var token in Open)
            {
                if (string.IsNullOrWhiteSpace(token)) return "ui.open has an empty entry";
            }
            return null;
        }
    }
}

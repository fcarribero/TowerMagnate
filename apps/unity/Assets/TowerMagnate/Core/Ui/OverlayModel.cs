using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One line of the overlay legend: its label and the tower art color of its square.</summary>
    public readonly struct LegendEntry
    {
        public LegendEntry(string label, string colorName, string hex, uint rgba)
        {
            Label = label;
            ColorName = colorName;
            Hex = hex;
            Rgba = rgba;
        }

        /// <summary>The label, from the string table.</summary>
        public string Label { get; }

        /// <summary>The palette id, such as <c>sky-deep</c>.</summary>
        public string ColorName { get; }

        /// <summary>The color as <c>#rrggbb</c>.</summary>
        public string Hex { get; }

        /// <summary>The color as RGBA8, as the checker quads take it.</summary>
        public uint Rgba { get; }
    }

    /// <summary>What the legend box shows: the overlay's name and its lines; Normal has no lines.</summary>
    public sealed class OverlayLegendView
    {
        public OverlayLegendView(string name, IReadOnlyList<LegendEntry> entries)
        {
            Name = name;
            Entries = entries;
        }

        public string Name { get; }

        public IReadOnlyList<LegendEntry> Entries { get; }
    }

    /// <summary>
    /// The overlays' order, names and legends (overlayModel.ts): Evaluación, Precios and Hotel list
    /// 4 labeled colors, Ruido and Suciedad the 3 heat steps Mucho, Medio and Poco, and Estrés the
    /// same 3 steps from red to black.
    /// </summary>
    public static class OverlayModel
    {
        /// <summary>OVERLAY_IDS: the selector's buttons, left to right.</summary>
        public static readonly OverlayKind[] Order =
        {
            OverlayKind.Normal, OverlayKind.Evaluation, OverlayKind.Price, OverlayKind.Hotel, OverlayKind.Noise, OverlayKind.Dirt,
            OverlayKind.Stress,
        };

        static readonly string[] NameKeys =
        {
            StringKeys.OverlayNormal, StringKeys.OverlayEvaluation, StringKeys.OverlayPrice,
            StringKeys.OverlayHotel, StringKeys.OverlayNoise, StringKeys.OverlayDirt, StringKeys.OverlayStress,
        };

        static readonly (string Key, string Color)[] Evaluation =
        {
            (StringKeys.EvaluationGood, "sky-deep"), (StringKeys.EvaluationFair, "lamp"),
            (StringKeys.EvaluationPoor, "cloth-red"), (StringKeys.EvaluationNone, "gray"),
        };

        static readonly (string Key, string Color)[] Price =
        {
            (StringKeys.PriceHigh, "cloth-red"), (StringKeys.PriceNormal, "leaf"),
            (StringKeys.PriceLow, "sky-deep"), (StringKeys.PriceMinimum, "lamp"),
        };

        static readonly (string Key, string Color)[] Hotel =
        {
            (StringKeys.RoomClean, "leaf"), (StringKeys.RoomOccupied, "sky-deep"),
            (StringKeys.RoomDirty, "dusk"), (StringKeys.RoomInfested, "cloth-red"),
        };

        static readonly (string Key, string Color)[] Heat =
        {
            (StringKeys.HeatHigh, "cloth-red"), (StringKeys.HeatMid, "lamp"), (StringKeys.HeatLow, "leaf"),
        };

        /// <summary>The silhouettes' ramp of the stress view (StressView.shader): red, its half, black.</summary>
        static readonly (string Key, string Color)[] Stress =
        {
            (StringKeys.HeatHigh, "stress-red"), (StringKeys.HeatMid, "stress-mid"), (StringKeys.HeatLow, "black"),
        };

        /// <summary>The <c>overlay.*</c> key of the overlay's name.</summary>
        public static string NameKey(OverlayKind kind) => NameKeys[(int)kind];

        /// <summary>Ruido and Suciedad are heat maps; the units keep their normal look.</summary>
        public static bool IsHeat(OverlayKind kind) => kind == OverlayKind.Noise || kind == OverlayKind.Dirt;

        /// <summary>Evaluación, Precios and Hotel draw the checker over the units.</summary>
        public static bool DrawsChecker(OverlayKind kind) =>
            kind == OverlayKind.Evaluation || kind == OverlayKind.Price || kind == OverlayKind.Hotel;

        /// <summary>The legend of an overlay: its name and lines; Normal has no lines (the box is hidden).</summary>
        public static OverlayLegendView Legend(OverlayKind kind, StringTable strings)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var lines = LinesOf(kind);
            var entries = new LegendEntry[lines.Length];
            for (var index = 0; index < lines.Length; index++)
            {
                var (key, color) = lines[index];
                entries[index] = new LegendEntry(strings.Get(key), color, HexOf(color), RgbaOf(color));
            }
            return new OverlayLegendView(strings.Get(NameKey(kind)), entries);
        }

        /// <summary>overlayForKeyCode: the overlay Shift with a digit picks, or null for any other action.</summary>
        public static OverlayKind? ForAction(UiAction action)
        {
            if (action < UiAction.Overlay1 || action > UiAction.Overlay7) return null;
            return Order[action - UiAction.Overlay1];
        }

        /// <summary>The overlay of a shot's <c>ui.overlay</c> id (<c>evaluation</c>), or null for an unknown id.</summary>
        public static OverlayKind? Parse(string id)
        {
            for (var index = 0; index < Order.Length; index++)
            {
                if (string.Equals(UiShotSpec.Overlays[index], id, StringComparison.Ordinal)) return Order[index];
            }
            return null;
        }

        static (string Key, string Color)[] LinesOf(OverlayKind kind)
        {
            switch (kind)
            {
                case OverlayKind.Evaluation: return Evaluation;
                case OverlayKind.Price: return Price;
                case OverlayKind.Hotel: return Hotel;
                case OverlayKind.Noise:
                case OverlayKind.Dirt:
                    return Heat;
                case OverlayKind.Stress:
                    return Stress;
                default:
                    return Array.Empty<(string, string)>();
            }
        }

        static string HexOf(string color)
        {
            switch (color)
            {
                case "sky-deep": return OverlayPalette.SkyDeepHex;
                case "lamp": return OverlayPalette.LampHex;
                case "cloth-red": return OverlayPalette.ClothRedHex;
                case "gray": return OverlayPalette.GrayHex;
                case "leaf": return OverlayPalette.LeafHex;
                case "dusk": return OverlayPalette.DuskHex;
                case "stress-red": return OverlayPalette.StressRedHex;
                case "stress-mid": return OverlayPalette.StressMidHex;
                case "black": return OverlayPalette.BlackHex;
                default: return OverlayPalette.CharcoalHex;
            }
        }

        static uint RgbaOf(string color)
        {
            switch (color)
            {
                case "sky-deep": return OverlayPalette.SkyDeep;
                case "lamp": return OverlayPalette.Lamp;
                case "cloth-red": return OverlayPalette.ClothRed;
                case "gray": return OverlayPalette.Gray;
                case "leaf": return OverlayPalette.Leaf;
                case "dusk": return OverlayPalette.Dusk;
                case "stress-red": return OverlayPalette.StressRed;
                case "stress-mid": return OverlayPalette.StressMid;
                case "black": return OverlayPalette.Black;
                default: return OverlayPalette.Charcoal;
            }
        }
    }
}

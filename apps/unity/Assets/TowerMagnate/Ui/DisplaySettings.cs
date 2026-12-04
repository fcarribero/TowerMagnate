using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The display part of the settings: Pantalla as a FullScreenMode, the resolution and the
    /// vertical sync, through Screen.SetResolution and QualitySettings.vSyncCount. UiRoot applies
    /// them at start and when Aceptar is pressed in Configuración, never in a shot, measured or
    /// test run (a batch run has no real display).
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>Sets the mode, the resolution (the monitor's own when none is set, and always in Ventana sin bordes) and the vertical sync.</summary>
        public static void Apply(ClientSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var mode = ModeOf(settings.DisplayMode);
            var (width, height) = TargetSize(settings);
            Screen.SetResolution(width, height, mode);
            QualitySettings.vSyncCount = settings.VSync ? 1 : 0;
        }

        /// <summary>The size Apply asks for: the setting's in Ventana and Pantalla completa, the monitor's own otherwise.</summary>
        public static (int Width, int Height) TargetSize(ClientSettings settings)
        {
            if (HasResolution(settings.DisplayMode) && settings.Width.HasValue && settings.Height.HasValue) return (settings.Width.Value, settings.Height.Value);
            return Native();
        }

        /// <summary>The monitor's own resolution.</summary>
        public static (int Width, int Height) Native()
        {
            var display = Display.main;
            if (display != null && display.systemWidth > 0 && display.systemHeight > 0) return (display.systemWidth, display.systemHeight);
            var current = Screen.currentResolution;
            return (current.width, current.height);
        }

        /// <summary>The monitor's resolutions of 1280 x 720 and up, smallest first, each size once.</summary>
        public static IReadOnlyList<(int Width, int Height)> Resolutions()
        {
            var all = Screen.resolutions;
            var sizes = new List<(int, int)>(all.Length);
            foreach (var resolution in all) sizes.Add((resolution.width, resolution.height));
            return Filter(sizes);
        }

        /// <summary>The sizes of at least 1280 x 720, without repeats (refresh rates are not offered), by width then height.</summary>
        public static List<(int Width, int Height)> Filter(IEnumerable<(int Width, int Height)> sizes)
        {
            var kept = new List<(int Width, int Height)>();
            foreach (var size in sizes)
            {
                if (size.Width < ClientSettings.MinWidth || size.Height < ClientSettings.MinHeight) continue;
                if (!kept.Contains(size)) kept.Add(size);
            }
            kept.Sort((a, b) => a.Width != b.Width ? a.Width.CompareTo(b.Width) : a.Height.CompareTo(b.Height));
            return kept;
        }

        /// <summary>Ventana is Windowed, Pantalla completa ExclusiveFullScreen, Ventana sin bordes FullScreenWindow.</summary>
        public static FullScreenMode ModeOf(string displayMode)
        {
            switch (displayMode)
            {
                case ClientSettings.Window:
                    return FullScreenMode.Windowed;
                case ClientSettings.Fullscreen:
                    return FullScreenMode.ExclusiveFullScreen;
                default:
                    return FullScreenMode.FullScreenWindow;
            }
        }

        /// <summary>The setting a mode stands for, so a switch made with Alt+Enter goes into the setting.</summary>
        public static string SettingOf(FullScreenMode mode)
        {
            switch (mode)
            {
                case FullScreenMode.ExclusiveFullScreen:
                    return ClientSettings.Fullscreen;
                case FullScreenMode.FullScreenWindow:
                    return ClientSettings.Borderless;
                default:
                    return ClientSettings.Window;
            }
        }

        /// <summary>True for the modes where Resolución applies: Ventana and Pantalla completa.</summary>
        public static bool HasResolution(string displayMode) => displayMode == ClientSettings.Window || displayMode == ClientSettings.Fullscreen;
    }
}

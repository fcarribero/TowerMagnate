using System;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The display part of the settings: only the vertical sync, through QualitySettings.vSyncCount.
    /// The game always runs in a normal window with borders that the player can resize (Player
    /// settings: Windowed, resizable, no Alt+Enter), and the window's size is the resolution, so
    /// nothing here sets a mode or a resolution. UiRoot applies it at start and when Aceptar is
    /// pressed in Configuración, never in a shot, measured or test run.
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>Sets the vertical sync.</summary>
        public static void Apply(ClientSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            QualitySettings.vSyncCount = settings.VSync ? 1 : 0;
        }
    }
}

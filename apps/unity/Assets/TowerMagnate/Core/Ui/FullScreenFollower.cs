namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Decides when the screen's mode goes into the Pantalla setting (spec: "Alt+Enter switches
    /// full screen, Unity's default, and the setting follows the switch"). After the settings ask
    /// for a mode (Applied), the screen gets SettleFrames frames to reach it; a frame that shows
    /// it ends the wait. Outside the wait, a mode that differs from the setting is the player's
    /// switch and is returned once to be saved; a mode that never arrives is adopted when the wait
    /// runs out. Modes are ClientSettings' window, fullscreen and borderless.
    /// </summary>
    public sealed class FullScreenFollower
    {
        /// <summary>Frames a mode the settings asked for may take to arrive.</summary>
        public const int SettleFrames = 60;

        string? pending;
        int frames;

        /// <summary>True while a mode the settings asked for has not arrived and its frames last.</summary>
        public bool Waiting => frames > 0;

        /// <summary>The settings just asked the screen for this mode.</summary>
        public void Applied(string mode)
        {
            pending = mode;
            frames = SettleFrames;
        }

        /// <summary>
        /// One frame: the setting now and the mode the screen has. Returns the mode to save into
        /// the setting, or null when nothing changes.
        /// </summary>
        public string? Step(string setting, string actual)
        {
            if (frames > 0)
            {
                if (actual != pending)
                {
                    frames--;
                    return null;
                }
                frames = 0;
            }
            return actual == setting ? null : actual;
        }
    }
}

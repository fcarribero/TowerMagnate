using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// One line of text in a box at the top centre of the screen: the loading and blocking messages
    /// of TowerBootstrap. Disabled while there is nothing to show, so OnGUI costs nothing in a steady
    /// frame. Project 4 replaces it with the real UI.
    /// </summary>
    public sealed class StatusLabel : MonoBehaviour
    {
        GUIStyle? style;
        string text = "";

        /// <summary>The text shown; null hides the label.</summary>
        public string? Text
        {
            get => enabled ? text : null;
            set
            {
                text = value ?? "";
                enabled = value != null;
            }
        }

        void Awake()
        {
            useGUILayout = false;
            enabled = false;
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { fontSize = 18, wordWrap = true, alignment = TextAnchor.MiddleCenter };
                style.normal.textColor = Color.white;
            }
            var width = Mathf.Min(720f, Screen.width - 32f);
            GUI.Box(new Rect((Screen.width - width) / 2f, 48f, width, 64f), text, style);
        }
    }
}

using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The developer console: an IMGUI window along the bottom with the runner's output and a line to
    /// type in. Backquote opens it (DevKeys) and closes it (here, since DevKeys is quiet while it has focus).
    /// </summary>
    [RequireComponent(typeof(ConsoleRunner))]
    public sealed class DevConsole : MonoBehaviour
    {
        const int MaxLines = 200;
        const string InputControl = "TowerMagnateConsoleInput";

        readonly List<string> lines = new List<string>();
        readonly StringBuilder text = new StringBuilder();
        ConsoleRunner runner = null!;
        string input = "";
        Vector2 scroll;
        int openedFrame = -1;
        bool focusInput;
        bool textDirty;
        string shown = "";

        /// <summary>
        /// True while the console is open; its input line has focus whenever it is open. The
        /// component is disabled while closed, so OnGUI costs nothing in a steady frame.
        /// </summary>
        public bool HasFocus => enabled;

        void Awake()
        {
            runner = GetComponent<ConsoleRunner>();
            runner.Printed += Add;
            enabled = false;
        }

        void OnDestroy() => runner.Printed -= Add;

        public void Toggle()
        {
            enabled = !enabled;
            if (enabled)
            {
                openedFrame = Time.frameCount;
                focusInput = true;
            }
        }

        void Add(string line)
        {
            lines.Add(line);
            if (lines.Count > MaxLines) lines.RemoveAt(0);
            textDirty = true;
            scroll.y = float.MaxValue;
        }

        void OnGUI()
        {
            var current = Event.current;
            if (current.type == EventType.KeyDown && (current.keyCode == KeyCode.BackQuote || current.character == '`'))
            {
                // The key that opened the console arrives here in the same frame; it must not close it.
                if (Time.frameCount != openedFrame && current.keyCode == KeyCode.BackQuote) enabled = false;
                current.Use();
                return;
            }

            if (textDirty)
            {
                text.Clear();
                foreach (var line in lines) text.AppendLine(line);
                shown = text.ToString();
                textDirty = false;
            }

            var height = Mathf.Min(320f, Screen.height * 0.5f);
            var area = new Rect(0, Screen.height - height, Screen.width, height);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 6, area.y + 6, area.width - 12, area.height - 12));
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(shown);
            GUILayout.EndScrollView();

            if (current.type == EventType.KeyDown && (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == InputControl)
            {
                var line = input.Trim();
                input = "";
                if (line.Length > 0) runner.Enqueue(line);
                current.Use();
            }
            GUI.SetNextControlName(InputControl);
            input = GUILayout.TextField(input);
            GUILayout.EndArea();

            if (focusInput)
            {
                GUI.FocusControl(InputControl);
                focusInput = false;
            }
        }
    }
}

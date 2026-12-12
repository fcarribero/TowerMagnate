using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The developer console: an IMGUI window along the bottom with the runner's output and a line to
    /// type in. The key left of 1 (backquote on a US keyboard, º on a Spanish one) opens it (DevKeys)
    /// and closes it (here, since DevKeys is quiet while it has focus). The key is read by its place
    /// on the keyboard, so the layout does not matter.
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

        /// <summary>Raised with true when the console opens and false when it closes.</summary>
        public event System.Action<bool>? OpenChanged;

        /// <summary>
        /// Raised with +1 or -1 when + or - is typed on an empty input line, to tune the camera's field of
        /// view while the console is open. The character is typed, so it follows the keyboard layout, and
        /// a held key repeats. With text on the line the key is typed as usual.
        /// </summary>
        public event System.Action<int>? FovStep;

        /// <summary>Raised when 0 is typed on an empty input line: the camera goes back to its default field of view and the straight-on view.</summary>
        public event System.Action? CameraReset;

        void Awake()
        {
            runner = GetComponent<ConsoleRunner>();
            runner.Printed += Add;
            enabled = false;
        }

        void OnEnable() => OpenChanged?.Invoke(true);

        void OnDisable() => OpenChanged?.Invoke(false);

        void Update()
        {
            // The key that opened the console is pressed in the frame it opened; it must not close it.
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.backquoteKey.wasPressedThisFrame && Time.frameCount != openedFrame) enabled = false;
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
            if (current.type == EventType.KeyDown && IsToggleKey(current))
            {
                // Update closes the console on this key; its character must not reach the input line.
                current.Use();
                return;
            }

            if (current.type == EventType.KeyDown && input.Length == 0 && TakeFovKey(current)) return;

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

        /// <summary>
        /// Swallows + and - and 0 (and the key events that carry no character for them) on an empty line,
        /// raising FovStep once per typed character.
        /// </summary>
        bool TakeFovKey(Event key)
        {
            if (key.character == '0')
            {
                key.Use();
                CameraReset?.Invoke();
                return true;
            }
            var step = key.character == '+' ? 1 : key.character == '-' ? -1 : 0;
            if (step != 0)
            {
                key.Use();
                FovStep?.Invoke(step);
                return true;
            }
            if (key.character == '\0' && (key.keyCode == KeyCode.KeypadPlus || key.keyCode == KeyCode.KeypadMinus
                || key.keyCode == KeyCode.Plus || key.keyCode == KeyCode.Minus))
            {
                key.Use();
                return true;
            }
            return false;
        }

        /// <summary>
        /// The key left of 1 as IMGUI sees it: backquote on a US layout, º or ª on a Spanish one.
        /// IMGUI sends the typed character in its own KeyDown, so swallowing these keeps it off the line.
        /// </summary>
        static bool IsToggleKey(Event key) =>
            key.keyCode == KeyCode.BackQuote || key.character == '`' || key.character == 'º' || key.character == 'ª';
    }
}

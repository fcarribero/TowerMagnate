using System.IO;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Dev keys: F1 to F8 load the dev towers and the key left of 1 (backquote, º) opens the console,
    /// which shows the debug overlay while it is open.
    /// Quiet while the console has focus, and while a text field of the game UI has focus, so the
    /// backquote and the F keys reach the field. The speed keys belong to the UI (ShortcutMap).
    /// </summary>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class DevKeys : MonoBehaviour
    {
        static readonly Key[] TowerKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8 };

        TowerBootstrap bootstrap = null!;
        DevConsole? console;

        void Awake()
        {
            bootstrap = GetComponent<TowerBootstrap>();
        }

        void Start()
        {
            console = GetComponent<DevConsole>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (console != null && console.HasFocus) return;
            if (UiRoot.Current?.TextFieldFocused == true) return;

            var host = bootstrap.Host;
            for (var index = 0; index < TowerKeys.Length; index++)
            {
                if (!keyboard[TowerKeys[index]].wasPressedThisFrame) continue;
                var name = DevTowers.Names[index];
                try
                {
                    var source = DevTowers.Load(name);
                    Debug.Log("DevKeys: loading " + name);
                    host.Replace(source);
                }
                catch (IOException error)
                {
                    // A missing file under StreamingAssets/DevTowers: scripts/unity/sync.ps1 writes them.
                    Debug.LogWarning("DevKeys: cannot load " + name + ": " + error.Message);
                }
            }
            // The key left of 1 by its place (backquote on US, º on Spanish keyboards); the overlay follows the console.
            if (keyboard.backquoteKey.wasPressedThisFrame && console != null) console.Toggle();
        }
    }
}

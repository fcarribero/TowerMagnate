using System.IO;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Dev keys: F1 to F8 load the dev towers, F9 toggles the overlay and backquote opens the console.
    /// Quiet while the console has focus, and while a text field of the game UI has focus, so the
    /// backquote and the F keys reach the field. The speed keys belong to the UI (ShortcutMap).
    /// </summary>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class DevKeys : MonoBehaviour
    {
        static readonly Key[] TowerKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8 };

        TowerBootstrap bootstrap = null!;
        DebugOverlay? overlay;
        DevConsole? console;

        void Awake()
        {
            bootstrap = GetComponent<TowerBootstrap>();
        }

        void Start()
        {
            overlay = GetComponent<DebugOverlay>();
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
            if (keyboard.f9Key.wasPressedThisFrame && overlay != null) overlay.Visible = !overlay.Visible;
            if (keyboard.backquoteKey.wasPressedThisFrame && console != null) console.Toggle();
        }
    }
}

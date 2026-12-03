using System.IO;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Dev keys: 1 to 5 set speeds 1 to 5, Space pauses and resumes at the last speed, F1 to F8 load
    /// the dev towers, F9 toggles the overlay and backquote opens the console. Quiet while the console has
    /// focus. The speed keys do nothing while the host is frozen.
    /// </summary>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class DevKeys : MonoBehaviour
    {
        static readonly Key[] SpeedKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
        static readonly Key[] TowerKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8 };

        TowerBootstrap bootstrap = null!;
        DebugOverlay? overlay;
        DevConsole? console;
        int lastSpeed = 1;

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

            var host = bootstrap.Host;
            // A frozen tower (opened on another computer) keeps speed 0.
            var speedKeys = !host.Frozen;
            for (var index = 0; index < SpeedKeys.Length; index++)
            {
                if (speedKeys && keyboard[SpeedKeys[index]].wasPressedThisFrame) host.SetSpeed(index + 1);
            }
            if (speedKeys && keyboard.spaceKey.wasPressedThisFrame)
            {
                var speed = host.Speed;
                if (speed > 0)
                {
                    lastSpeed = speed;
                    host.SetSpeed(0);
                }
                else
                {
                    host.SetSpeed(lastSpeed);
                }
            }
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

using TowerMagnate.Client.Scene;
using UnityEngine;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Attaches the game UI to the bootstrap through TowerBootstrap.UiHook, set before the scene
    /// loads. The bootstrap never names a Ui type; the Dev hook may clear the hook (-tmNoUi).
    /// </summary>
    public static class UiAttach
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            TowerBootstrap.UiHook = Attach;
        }

        public static void Attach(TowerBootstrap bootstrap)
        {
            var root = UiRoot.Create(bootstrap);
            bootstrap.UiAttached = true;
            UiRoot.RaiseAttached(root);
        }
    }
}

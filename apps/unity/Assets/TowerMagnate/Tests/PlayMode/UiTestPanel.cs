using System;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// A panel with the game theme and no scene, for tests of single UI elements. It draws on the
    /// screen at scale 1; dispose it in the teardown.
    /// </summary>
    public sealed class UiTestPanel : IDisposable
    {
        readonly GameObject holder;
        readonly PanelSettings settings;

        public UiTestPanel()
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("TowerMagnateTheme");
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            holder = new GameObject("UiTestPanel");
            holder.SetActive(false);
            var document = holder.AddComponent<UIDocument>();
            document.panelSettings = settings;
            holder.SetActive(true);
            Root = document.rootVisualElement;
        }

        public VisualElement Root { get; }

        public void Dispose()
        {
            Object.Destroy(holder);
            Object.Destroy(settings);
        }
    }
}

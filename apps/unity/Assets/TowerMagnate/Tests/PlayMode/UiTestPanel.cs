using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// A panel with the game theme and no scene, for tests of single UI elements. With a
    /// size it draws into a transparent RenderTexture of that size, which Read copies back for pixel
    /// checks. Dispose it in the teardown.
    /// </summary>
    public sealed class UiTestPanel : IDisposable
    {
        readonly GameObject holder;
        readonly PanelSettings settings;
        readonly RenderTexture? target;

        /// <param name="scale">Screen pixels per UI pixel, as UiRoot sets it.</param>
        public UiTestPanel(int width = 0, int height = 0, float scale = 1f)
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("TowerMagnateTheme");
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = scale;
            if (width > 0 && height > 0)
            {
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                settings.targetTexture = target;
                settings.clearColor = true;
                settings.colorClearValue = Color.clear;
            }
            holder = new GameObject("UiTestPanel");
            holder.SetActive(false);
            var document = holder.AddComponent<UIDocument>();
            document.panelSettings = settings;
            holder.SetActive(true);
            Root = document.rootVisualElement;
        }

        public VisualElement Root { get; }

        /// <summary>The target texture's pixels, row 0 at the top; At takes screen pixels.</summary>
        /// <param name="dumpName">When set, also writes the pixels to Logs/ui-test-&lt;name&gt;.png for a person to look at.</param>
        public Pixels Read(string? dumpName = null)
        {
            if (target == null) throw new InvalidOperationException("this panel draws on the screen");
            var previous = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                texture.Apply();
                if (dumpName != null)
                {
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "ui-test-" + dumpName + ".png"), texture.EncodeToPNG());
                }
                return new Pixels(texture.GetPixels(), target.width, target.height);
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(texture);
            }
        }

        public void Dispose()
        {
            Object.Destroy(holder);
            if (target != null)
            {
                settings.targetTexture = null;
                target.Release();
                Object.Destroy(target);
            }
            Object.Destroy(settings);
        }

        /// <summary>
        /// UIElementsRuntimeUtility.eventSystemUpdateMode, internal to UI Toolkit, which PlayMode click tests set to Always (a batch run never has the focus): IgnoreIfAppNotFocused
        /// (the default) or Always. Read by reflection; a Unity upgrade that renames it fails here, loudly.
        /// </summary>
        public static PropertyInfo EventSystemUpdateMode()
        {
            var utility = Type.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility, UnityEngine.UIElementsModule")
                ?? throw new InvalidOperationException("UIElementsRuntimeUtility is gone");
            return utility.GetProperty("eventSystemUpdateMode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("UIElementsRuntimeUtility.eventSystemUpdateMode is gone");
        }

        public readonly struct Pixels
        {
            readonly Color[] colors;
            readonly int width;
            readonly int height;

            public Pixels(Color[] colors, int width, int height)
            {
                this.colors = colors;
                this.width = width;
                this.height = height;
            }

            /// <summary>The pixel at (x, y) in screen pixels from the top left.</summary>
            public Color At(float x, float y)
            {
                var column = Mathf.Clamp(Mathf.FloorToInt(x), 0, width - 1);
                var row = Mathf.Clamp(Mathf.FloorToInt(y), 0, height - 1);
                return colors[(height - 1 - row) * width + column];
            }
        }
    }
}

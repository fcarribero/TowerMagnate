using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The game always runs in a window the player can resize, and the window's size is the resolution.</summary>
    public sealed class WindowModeTests
    {
        [Test]
        public void StandaloneStartsInAResizableWindow()
        {
            Assert.AreEqual(FullScreenMode.Windowed, PlayerSettings.fullScreenMode, "the player starts in a window");
            Assert.IsTrue(PlayerSettings.resizableWindow, "the window can be resized");
            Assert.IsFalse(PlayerSettings.allowFullscreenSwitch, "Alt+Enter does not switch to full screen");
            Assert.AreEqual(1920, PlayerSettings.defaultScreenWidth);
            Assert.AreEqual(1080, PlayerSettings.defaultScreenHeight);
        }
    }
}

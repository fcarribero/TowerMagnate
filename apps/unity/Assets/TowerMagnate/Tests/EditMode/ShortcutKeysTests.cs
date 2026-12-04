using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The game's key shortcuts (the web's keys.ts, gameSpeed.ts, overlayModel.ts and toolbarModel.ts).</summary>
    public sealed class ShortcutKeysTests
    {
        static UiAction Plain(UiKey key) => ShortcutKeys.Map(key, false, false, false, false, false, false);

        static UiAction Shifted(UiKey key) => ShortcutKeys.Map(key, true, false, false, false, false, false);

        [Test]
        public void DigitsPickSpeedsByKeyCode()
        {
            Assert.AreEqual(UiAction.Speed1, Plain(UiKey.Digit1));
            Assert.AreEqual(UiAction.Speed2, Plain(UiKey.Digit2));
            Assert.AreEqual(UiAction.Speed3, Plain(UiKey.Digit3));
            Assert.AreEqual(UiAction.Speed4, Plain(UiKey.Digit4));
            Assert.AreEqual(UiAction.Speed5, Plain(UiKey.Digit5));
            Assert.AreEqual(UiAction.Speed5, Plain(UiKey.Numpad5));
            Assert.AreEqual(UiAction.None, Plain(UiKey.Digit6));
            Assert.AreEqual(UiAction.Pause, Plain(UiKey.Space));
            Assert.AreEqual(UiAction.None, Shifted(UiKey.Space), "Shift+Space does nothing, as on the web");
        }

        [Test]
        public void ShiftDigitsPickOverlays()
        {
            Assert.AreEqual(UiAction.Overlay1, Shifted(UiKey.Digit1));
            Assert.AreEqual(UiAction.Overlay2, Shifted(UiKey.Digit2));
            Assert.AreEqual(UiAction.Overlay3, Shifted(UiKey.Digit3));
            Assert.AreEqual(UiAction.Overlay4, Shifted(UiKey.Digit4));
            Assert.AreEqual(UiAction.Overlay5, Shifted(UiKey.Digit5));
            Assert.AreEqual(UiAction.Overlay6, Shifted(UiKey.Digit6));
            Assert.AreEqual(UiAction.Overlay6, Shifted(UiKey.Numpad6));
        }

        [Test]
        public void LettersPickToolsAndWindows()
        {
            Assert.AreEqual(UiAction.ToolInspect, Plain(UiKey.L));
            Assert.AreEqual(UiAction.ToolBulldozer, Plain(UiKey.T));
            Assert.AreEqual(UiAction.ToolHand, Plain(UiKey.H));
            Assert.AreEqual(UiAction.Map, Plain(UiKey.M));
            Assert.AreEqual(UiAction.Finance, Plain(UiKey.F));
            Assert.AreEqual(UiAction.Map, Shifted(UiKey.M), "the web compares the letter in lower case");
            Assert.AreEqual(UiAction.Escape, Plain(UiKey.Escape));
        }

        [Test]
        public void NothingFiresWhileATextFieldHasFocus()
        {
            foreach (UiKey key in System.Enum.GetValues(typeof(UiKey)))
            {
                Assert.AreEqual(UiAction.None, ShortcutKeys.Map(key, false, false, false, false, true, false), key.ToString());
                Assert.AreEqual(UiAction.None, ShortcutKeys.Map(key, true, false, false, false, true, false), "Shift+" + key);
            }
        }

        [Test]
        public void NothingFiresWithCtrlAltOrWin()
        {
            foreach (UiKey key in System.Enum.GetValues(typeof(UiKey)))
            {
                Assert.AreEqual(UiAction.None, ShortcutKeys.Map(key, false, true, false, false, false, false), "Ctrl+" + key);
                Assert.AreEqual(UiAction.None, ShortcutKeys.Map(key, false, false, true, false, false, false), "Alt+" + key);
                Assert.AreEqual(UiAction.None, ShortcutKeys.Map(key, false, false, false, true, false, false), "Win+" + key);
            }
        }

        [Test]
        public void NothingFiresWhileTheConsoleHasFocus()
        {
            foreach (UiKey key in System.Enum.GetValues(typeof(UiKey)))
            {
                Assert.AreEqual(UiAction.None, ShortcutKeys.Map(key, false, false, false, false, false, true), key.ToString());
            }
        }

        [Test]
        public void EscChainOrder()
        {
            // Each flag on its own, with the Lupa away, gives its step.
            Assert.AreEqual(EscStep.CancelDrag, EscChain.Next(true, false, false, false, false, false, false));
            Assert.AreEqual(EscStep.CloseDialog, EscChain.Next(false, true, false, false, false, false, false));
            Assert.AreEqual(EscStep.CloseMenu, EscChain.Next(false, false, true, false, false, false, false));
            Assert.AreEqual(EscStep.CancelWindowDrag, EscChain.Next(false, false, false, true, false, false, false));
            Assert.AreEqual(EscStep.CloseWindow, EscChain.Next(false, false, false, false, true, false, false));
            Assert.AreEqual(EscStep.CloseFixedPanel, EscChain.Next(false, false, false, false, false, true, false));
            Assert.AreEqual(EscStep.SelectLupa, EscChain.Next(false, false, false, false, false, false, false));
            Assert.AreEqual(EscStep.None, EscChain.Next(false, false, false, false, false, false, true), "the Lupa on and nothing open");

            // Each step wins over every one after it.
            Assert.AreEqual(EscStep.CancelDrag, EscChain.Next(true, true, true, true, true, true, false), "a drag first");
            Assert.AreEqual(EscStep.CloseDialog, EscChain.Next(false, true, true, true, true, true, false), "then a dialog");
            Assert.AreEqual(EscStep.CloseMenu, EscChain.Next(false, false, true, true, true, true, false), "then the Menú");
            Assert.AreEqual(EscStep.CancelWindowDrag, EscChain.Next(false, false, false, true, true, true, false), "then a window drag");
            Assert.AreEqual(EscStep.CloseWindow, EscChain.Next(false, false, false, false, true, true, false), "then a window");
            Assert.AreEqual(EscStep.CloseFixedPanel, EscChain.Next(false, false, false, false, false, true, false), "then the fixed panel");
            Assert.AreEqual(EscStep.CloseWindow, EscChain.Next(false, false, false, false, true, false, true), "a window closes with the Lupa on");
        }
    }
}

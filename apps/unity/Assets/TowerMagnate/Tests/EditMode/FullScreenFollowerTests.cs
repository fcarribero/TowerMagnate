using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The Pantalla setting follows Alt+Enter, but not the frames a mode the settings asked for takes to arrive.</summary>
    public sealed class FullScreenFollowerTests
    {
        const string Window = ClientSettings.Window;
        const string Fullscreen = ClientSettings.Fullscreen;
        const string Borderless = ClientSettings.Borderless;

        [Test]
        public void AModeTheSettingsAskedForArrivesWithoutASave()
        {
            var follower = new FullScreenFollower();
            follower.Applied(Fullscreen);
            // The screen still shows the old mode for a few frames.
            Assert.IsNull(follower.Step(Fullscreen, Borderless));
            Assert.IsNull(follower.Step(Fullscreen, Borderless));
            Assert.IsNull(follower.Step(Fullscreen, Fullscreen), "it arrived");
            Assert.IsFalse(follower.Waiting);
            for (var frame = 0; frame < 100; frame++) Assert.IsNull(follower.Step(Fullscreen, Fullscreen));
        }

        [Test]
        public void APlayerSwitchIsSavedOnce()
        {
            var follower = new FullScreenFollower();
            follower.Applied(Borderless);
            Assert.IsNull(follower.Step(Borderless, Borderless));
            // Alt+Enter: Ventana sin bordes to Ventana.
            Assert.AreEqual(Window, follower.Step(Borderless, Window), "the switch goes into the setting");
            Assert.IsNull(follower.Step(Window, Window), "saved once: the setting now matches");
            Assert.IsNull(follower.Step(Window, Window));
            // And back.
            Assert.AreEqual(Borderless, follower.Step(Window, Borderless));
        }

        [Test]
        public void AModeThatNeverArrivesIsAdoptedAfterTheWait()
        {
            var follower = new FullScreenFollower();
            follower.Applied(Fullscreen);
            for (var frame = 0; frame < FullScreenFollower.SettleFrames; frame++)
            {
                Assert.IsNull(follower.Step(Fullscreen, Borderless), "frame " + frame + " still waits");
            }
            Assert.IsFalse(follower.Waiting);
            Assert.AreEqual(Borderless, follower.Step(Fullscreen, Borderless), "the mode the screen kept is adopted");
            Assert.IsNull(follower.Step(Borderless, Borderless));
        }
    }
}

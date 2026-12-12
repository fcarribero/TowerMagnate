using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The start screens of the game UI: a start without a session shows the login window (and the
    /// console stays closed), the form checks its fields on submit, a stale tower and a start that
    /// gave nothing to play show their blockers, and the backquote typed in a field stays there.
    /// Each run keeps session.json and the local copies in a folder of its own.
    /// </summary>
    public sealed class StartScreensPlayTests
    {
        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        Keyboard keyboard = null!;
        object? previousUpdateMode;
        string dataPath = "";
        Func<TowerSource?> startTower = () => null;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            dataPath = Path.Combine(Path.GetTempPath(), "tm-start-screens-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dataPath);
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.DataPathOverride = dataPath;
                loaded.StartSource = startTower();
                loaded.InitialSpeed = 0;
            };
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            previousUpdateMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UiTestPanel.EventSystemUpdateMode().SetValue(null, previousUpdateMode);
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            startTower = () => null;
            yield return null;
            input.TearDown();
            if (Directory.Exists(dataPath)) Directory.Delete(dataPath, true);
        }

        static UiRoot Ui => UiRoot.Current!;

        static StartScreenPresenter Start => Ui.StartScreen;

        static AuthPresenter Auth => Ui.StartScreen.Auth;

        IEnumerator Boot()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            yield return null;
        }

        /// <summary>A start without a session, to the login window.</summary>
        IEnumerator BootToLogin()
        {
            yield return Boot();
            yield return Until(() => bootstrap!.State.Phase == ClientPhase.NeedsLogin, "a login is needed");
            yield return Until(() => Start.Shown == StartScreen.Login, "the login window shows");
        }

        /// <summary>A local dev tower, to Playing.</summary>
        IEnumerator BootToPlaying()
        {
            startTower = () => DevTowers.Load("every-unit");
            yield return Boot();
            yield return Until(() => bootstrap!.State.Phase == ClientPhase.Playing, "the tower plays", 1800);
            yield return Until(() => Start.Shown == StartScreen.None, "no start screen over the game");
        }

        static IEnumerator Until(Func<bool> condition, string what, int frames = 900)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        static IEnumerator Frames(int count)
        {
            for (var index = 0; index < count; index++) yield return null;
        }

        /// <summary>A button press as the keyboard gives it: focus and submit (the batch screen is smaller than the panel).</summary>
        static IEnumerator Press(Button button)
        {
            Assert.IsTrue(button.enabledInHierarchy, button.name + " is on");
            var picked = button.panel.Pick(button.worldBound.center);
            Assert.IsTrue(picked != null && (picked == button || button.Contains(picked)), button.name + " is on top, not " + picked?.name);
            button.Focus();
            yield return null;
            using (var submit = NavigationSubmitEvent.GetPooled()) button.panel.visualTree.SendEvent(submit);
            yield return null;
            yield return null;
        }

        static string Get(string key) => Ui.Strings.Get(key);

        static string Upper(string key) => Ui.Strings.Upper(key);

        static VisualElement InputOf(TextField field) => field.Q(className: "unity-base-text-field__input");

        static void AssertRedBorder(TextField field)
        {
            var box = InputOf(field).resolvedStyle;
            // The control-room theme's red (--cc-red).
            var red = new Color(1f, 0x6b / 255f, 0x5b / 255f);
            Assert.AreEqual(2f, box.borderTopWidth, 1f / UiRoot.Current!.Scale + 0.01f, field.name + " has a 2 px border");
            Assert.That(Distance(box.borderTopColor, red), Is.LessThan(0.02f), field.name + " border is red, got " + box.borderTopColor);
        }

        static float Distance(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        [UnityTest]
        public IEnumerator NoSessionShowsLogin()
        {
            yield return BootToLogin();
            Assert.AreEqual(AuthMode.Login, Auth.Mode);
            Assert.AreEqual(DisplayStyle.Flex, Start.Backdrop.resolvedStyle.display, "the night backdrop covers the scene");
            Assert.AreEqual(Upper("auth.login.title"), Auth.Title.text);
            Assert.AreEqual(Upper("auth.username"), Auth.LabelOf(AuthValidation.UserField).text);
            Assert.AreEqual(Upper("auth.password"), Auth.LabelOf(AuthValidation.PasswordField).text);
            Assert.IsTrue(Auth.Password.isPasswordField, "the password is hidden");
            Assert.AreEqual(Upper("auth.login.submit"), Auth.Submit.text);
            Assert.AreEqual(Get("auth.toRegister"), Auth.Switch.text);
            Assert.AreEqual(Ui.Strings.Get("ui.gameName"), Auth.GameName.text);
            var console = bootstrap!.GetComponent<DevConsole>();
            Assert.IsFalse(console.HasFocus, "the console does not open over the login window");
            Assert.IsFalse(Ui.Shortcuts.Enabled, "the game's shortcuts are off behind the login window");
        }

        [UnityTest]
        public IEnumerator EmptyFieldsShowFieldErrors()
        {
            yield return BootToLogin();
            yield return Press(Auth.Submit);
            yield return Frames(2);
            Assert.AreEqual(Get("auth.required"), Auth.ErrorOf(AuthValidation.UserField).text);
            Assert.AreEqual(Get("auth.required"), Auth.ErrorOf(AuthValidation.PasswordField).text);
            Assert.AreEqual(DisplayStyle.Flex, Auth.ErrorOf(AuthValidation.UserField).resolvedStyle.display);
            Assert.IsFalse(bootstrap!.Account.Running, "nothing was sent");
            AssertRedBorder(Auth.User);
            AssertRedBorder(Auth.Password);
            Assert.AreEqual(DisplayStyle.None, Auth.GeneralError.resolvedStyle.display, "no server message");
        }

        [UnityTest]
        public IEnumerator ShortPasswordShowsItsHintError()
        {
            yield return BootToLogin();
            yield return Press(Auth.Switch);
            Assert.AreEqual(AuthMode.Register, Auth.Mode);
            Assert.AreEqual(StartScreen.Register, Start.Shown);
            Assert.AreEqual(Upper("auth.register.title"), Auth.Title.text);
            Assert.AreEqual(Get("auth.usernameHint"), Auth.HintOf(AuthValidation.UserField).text);
            Assert.AreEqual(Get("auth.passwordHint"), Auth.HintOf(AuthValidation.PasswordField).text);
            Assert.AreEqual(Upper("auth.passwordRepeat"), Auth.LabelOf(AuthValidation.RepeatField).text);
            Auth.User.value = "unity_ok";
            Auth.Password.value = "short";
            Auth.Repeat.value = "short";
            yield return Press(Auth.Submit);
            yield return Frames(2);
            Assert.AreEqual(Get("auth.passwordShort"), Auth.ErrorOf(AuthValidation.PasswordField).text);
            Assert.AreEqual(DisplayStyle.None, Auth.ErrorOf(AuthValidation.UserField).resolvedStyle.display, "the username is fine");
            Assert.AreEqual(DisplayStyle.None, Auth.ErrorOf(AuthValidation.RepeatField).resolvedStyle.display, "the passwords match");
            AssertRedBorder(Auth.Password);
            Assert.IsFalse(bootstrap!.Account.Running, "nothing was sent");
        }

        [UnityTest]
        public IEnumerator StaleShowsTheBlockerAndDisablesTools()
        {
            yield return BootToPlaying();
            Assert.IsTrue(Ui.SpeedRow.Root.enabledSelf, "the speed row works while the tower plays");
            Assert.IsTrue(Ui.BuildBar.Enabled, "the build bar works while the tower plays");
            Start.Force(ClientState.Of(ClientPhase.Stale));
            yield return Frames(3);
            Assert.AreEqual(StartScreen.Stale, Start.Shown);
            Assert.AreEqual(Get("start.stale"), Start.BlockerText.text);
            CollectionAssert.AreEqual(new[] { Upper("game.playHere"), Upper("ui.quit") }, Start.BlockerButtons.Select(button => button.text).ToArray());
            Assert.AreEqual(DisplayStyle.None, Start.Backdrop.resolvedStyle.display, "the frozen tower shows under the scrim");
            Assert.IsFalse(Ui.SpeedRow.Root.enabledSelf, "no speed while stale");
            Assert.IsFalse(Ui.BuildBar.Enabled, "no tools while stale");
            Assert.IsFalse(Ui.Shortcuts.Enabled, "no shortcuts while stale");
            Start.Force(null);
            yield return Frames(3);
            Assert.AreEqual(StartScreen.None, Start.Shown);
            Assert.IsTrue(Ui.SpeedRow.Root.enabledSelf, "the speed row is back");
            Assert.IsTrue(Ui.BuildBar.Enabled, "the build bar is back");
        }

        [UnityTest]
        public IEnumerator CannotPlayShowsTheCode()
        {
            yield return BootToLogin();
            Start.Force(ClientState.CannotPlay(CannotPlayReason.DownloadFailed, ApiStatus.ServerError));
            yield return Frames(3);
            Assert.AreEqual(StartScreen.CannotPlay, Start.Shown);
            Assert.AreEqual(Get("start.downloadFailed"), Start.BlockerText.text);
            Assert.AreEqual(Ui.Strings.Format("start.code", ("code", "500")), Start.CodeText.text, "the HTTP status the server answered");
            Assert.AreEqual(DisplayStyle.Flex, Start.CodeText.resolvedStyle.display);
            CollectionAssert.AreEqual(new[] { Upper("game.retry"), Upper("ui.logout"), Upper("ui.quit") }, Start.BlockerButtons.Select(button => button.text).ToArray());
            Assert.AreEqual(DisplayStyle.Flex, Start.Backdrop.resolvedStyle.display, "no tower runs, so the backdrop stays");

            Start.Force(ClientState.CannotPlay(CannotPlayReason.StartFailed, null));
            yield return Frames(3);
            Assert.AreEqual(Get("start.failed"), Start.BlockerText.text);
            Assert.AreEqual(DisplayStyle.None, Start.CodeText.resolvedStyle.display, "no server answer, no code");

            Start.Force(ClientState.CannotPlay(CannotPlayReason.DownloadFailed, ApiStatus.Unreachable));
            yield return Frames(3);
            Assert.AreEqual(DisplayStyle.None, Start.CodeText.resolvedStyle.display, "an unreachable server has no code");

            Start.Force(ClientState.CannotPlay(CannotPlayReason.PlayRefused, ApiStatus.RateLimited));
            yield return Frames(3);
            Assert.AreEqual(Ui.Strings.Format("start.code", ("code", "429")), Start.CodeText.text);
        }

        [UnityTest]
        public IEnumerator AtTheLoginTheBackdropTakesThePointer()
        {
            yield return BootToLogin();
            yield return Frames(2);
            var logo = Ui.TopBar.Logo.worldBound;
            Assert.Greater(logo.width, 0f, "the top bar logo is laid out under the backdrop");
            var point = logo.center;
            Assert.AreSame(Start.Backdrop, Start.Backdrop.panel.Pick(point), "the backdrop is on top of the logo");

            var mouse = Mouse.current;
            input.Set(mouse.position, new Vector2(point.x * Ui.Scale, Screen.height - point.y * Ui.Scale));
            yield return Frames(2);
            Assert.IsTrue(Ui.Pointer.OverUi, "the pointer is over the UI at the login");
            Assert.IsTrue(CameraInput.PointerBlocked!(), "the camera leaves the wheel alone");
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return Frames(3);
            Assert.IsFalse(Ui.Menu.IsOpen, "a click on the hidden logo opens no Menú");
        }

        [UnityTest]
        public IEnumerator PasswordsClearAfterAnAttemptAndWhenTheScreenHides()
        {
            yield return BootToLogin();
            Auth.User.value = "unity_nobody";
            Auth.Password.value = "not-the-password";
            yield return Press(Auth.Submit);
            yield return Until(() => !bootstrap!.Account.Running && !Auth.Busy, "the attempt finishes", 1800);
            yield return Frames(2);
            Assert.AreEqual("", Auth.Password.value, "the password is cleared after the attempt");
            Assert.AreEqual("unity_nobody", Auth.User.value, "the username stays");

            yield return Press(Auth.Switch);
            Auth.Password.value = "secret-one";
            Auth.Repeat.value = "secret-one";
            Start.Force(ClientState.Of(ClientPhase.Stale));
            yield return Frames(3);
            Assert.AreEqual(StartScreen.Stale, Start.Shown);
            Assert.AreEqual("", Auth.Password.value, "the password is cleared when the form hides");
            Assert.AreEqual("", Auth.Repeat.value, "the repeat is cleared when the form hides");
            Start.Force(null);
        }

        [UnityTest]
        public IEnumerator BackquoteInAFocusedFieldTypesIntoIt()
        {
            yield return BootToLogin();
            var console = bootstrap!.GetComponent<DevConsole>();
            Auth.User.Focus();
            yield return Frames(2);
            Assert.IsTrue(Ui.TextFieldFocused, "the username field has focus");
            input.Press(keyboard.backquoteKey);
            // The text the key types, as the panel gets it.
            using (var typed = KeyDownEvent.GetPooled('`', KeyCode.None, EventModifiers.None)) Auth.User.SendEvent(typed);
            yield return null;
            input.Release(keyboard.backquoteKey);
            yield return Frames(3);
            Assert.IsFalse(console.HasFocus, "the backquote does not open the console while a field has focus");
            StringAssert.Contains("`", Auth.User.value, "the backquote went into the field");

            Auth.User.Blur();
            yield return Frames(2);
            Assert.IsFalse(Ui.TextFieldFocused);
            input.PressAndRelease(keyboard.backquoteKey);
            yield return Frames(3);
            Assert.IsTrue(console.HasFocus, "without a focused field the backquote opens the console over the login window");
            console.Toggle();
        }
    }
}

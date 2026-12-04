using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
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
    /// Login and logout against the running server (pnpm stack up -d), through the game UI and
    /// TowerBootstrap: each test registers a throwaway user, which stays in the server's database.
    /// session.json and the local copies go to a folder of the run's own. Ignored when no server answers.
    /// </summary>
    public sealed class LoginRoundTripTests
    {
        const string Password = "round-trip-1";
        static readonly TimeSpan ReachLimit = TimeSpan.FromSeconds(2);

        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        Mouse mouse = null!;
        object? previousUpdateMode;
        string dataPath = "";
        HttpClient? http;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.AddDevice<Keyboard>();
            dataPath = Path.Combine(Path.GetTempPath(), "tm-login-round-trip-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dataPath);
            http = new HttpClient();
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.DataPathOverride = dataPath;
                loaded.StartSource = null;
                loaded.InitialSpeed = 1;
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
            yield return null;
            input.TearDown();
            http?.Dispose();
            http = null;
            if (Directory.Exists(dataPath)) Directory.Delete(dataPath, true);
        }

        static UiRoot Ui => UiRoot.Current!;

        static AuthPresenter Auth => Ui.StartScreen.Auth;

        /// <summary>Registers a throwaway user on the server, or ignores the test when no server answers.</summary>
        IEnumerator RegisterUser(string prefix, Action<string> registered)
        {
            var server = ServerAddress.Resolve(Environment.GetEnvironmentVariable, Application.streamingAssetsPath, true)!;
            var api = new TowerApi(http!, server) { Timeout = ReachLimit };
            var probe = api.MeAsync(CancellationToken.None);
            yield return Until(() => probe.IsCompleted, "the server probe", 600);
            Assume.That(probe.Result.Status, Is.Not.EqualTo(ApiStatus.Unreachable), "No server answers at " + server + "; start it with pnpm stack up -d");
            api.Timeout = TowerApi.DefaultTimeout;
            var ticks = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            var username = prefix + ticks.Substring(ticks.Length - 11);
            var register = api.RegisterAsync(username, Password, CancellationToken.None);
            yield return Until(() => register.IsCompleted, "register", 1800);
            Assert.AreEqual(ApiStatus.Ok, register.Result.Status, "register " + username);
            Debug.Log("LoginRoundTripTests: registered " + username);
            registered(username);
        }

        IEnumerator BootToLogin()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            input.Set(mouse.position, new Vector2(1f, 1f));
            yield return Until(() => bootstrap!.State.Phase == ClientPhase.NeedsLogin, "a login is needed");
            yield return Until(() => Ui.StartScreen.Shown == StartScreen.Login, "the login window shows");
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

        static Vector2 ScreenOfPanel(Vector2 panel) => new Vector2(panel.x * Ui.Scale, Screen.height - panel.y * Ui.Scale);

        /// <summary>A click through the test mouse where the element is on the batch screen, else focus and submit.</summary>
        IEnumerator Click(VisualElement element)
        {
            Assert.IsTrue(element.enabledInHierarchy, element.name + " is on");
            var center = element.worldBound.center;
            var picked = element.panel.Pick(center);
            Assert.IsTrue(picked != null && (picked == element || element.Contains(picked)), element.name + " is on top at " + center + ", not " + picked?.name);
            var screen = ScreenOfPanel(center);
            if (screen.x >= 0f && screen.x < Screen.width && screen.y >= 0f && screen.y < Screen.height)
            {
                input.Set(mouse.position, screen);
                yield return null;
                input.Press(mouse.leftButton);
                yield return null;
                input.Release(mouse.leftButton);
            }
            else
            {
                element.Focus();
                yield return null;
                using (var submit = NavigationSubmitEvent.GetPooled()) element.panel.visualTree.SendEvent(submit);
                yield return null;
                element.Blur();
            }
            yield return null;
            yield return null;
        }

        [UnityTest, Category("Stack"), Timeout(300000)]
        public IEnumerator LoginThroughTheFormPlaysAndLogoutReturnsToLogin()
        {
            yield return BootToLogin();
            string username = "";
            yield return RegisterUser("unity_ui_", name => username = name);

            Auth.User.value = username;
            Auth.Password.value = Password;
            yield return Click(Auth.Submit);
            yield return Until(() => bootstrap!.State.Phase == ClientPhase.Playing, "the tower plays after the login", 3600);
            yield return Until(() => Ui.StartScreen.Shown == StartScreen.None, "no start screen over the game");
            Assert.AreEqual(username, bootstrap!.Sessions.Load()?.Username, "the session is the new user's");
            Assert.IsTrue(Ui.SpeedRow.Root.enabledSelf, "the speed row works");

            Ui.Menu.Open();
            yield return Frames(2);
            var logout = Ui.Menu.RowElement(StartScreenPresenter.LogoutRowId);
            Assert.AreEqual(Ui.Strings.Get("ui.logout"), ((Label)logout).text);
            yield return Click(logout);
            yield return Until(() => bootstrap!.State.Phase == ClientPhase.NeedsLogin, "logged out", 1800);
            yield return Until(() => Ui.StartScreen.Shown == StartScreen.Login, "the login window shows again");
            Assert.IsNull(bootstrap!.Sessions.Load(), "session.json is gone");
            Assert.AreEqual("", Auth.Password.value, "the form starts empty");
            Assert.IsFalse(Ui.SpeedRow.Root.enabledSelf, "no speed behind the login window");
        }

        [UnityTest, Category("Stack"), Timeout(300000)]
        public IEnumerator LogoutAndLoginGoThroughTheStatesInOrder()
        {
            yield return BootToLogin();
            string username = "";
            yield return RegisterUser("unity_st_", name => username = name);
            var tower = bootstrap!;
            var console = tower.GetComponent<DevConsole>();
            var runner = tower.GetComponent<ConsoleRunner>();
            Assert.IsFalse(console.HasFocus, "the console stays closed after the first start");
            var printed = new List<string>();
            runner.Printed += printed.Add;
            var phases = new List<ClientPhase>();
            tower.StateChanged += state => phases.Add(state.Phase);

            var login = tower.Account.LoginAsync(username, Password);
            yield return Until(() => login.IsCompleted, "the first login", 1800);
            Assert.IsTrue(login.Result.Ok, "login: " + login.Result.ErrorKey);
            yield return Until(() => tower.State.Phase == ClientPhase.Playing, "the first tower plays", 3600);
            CollectionAssert.AreEqual(new[] { ClientPhase.Connecting, ClientPhase.Loading, ClientPhase.Playing }, phases, "the first login");

            phases.Clear();
            var logout = tower.Account.LogoutAsync();
            yield return Until(() => logout.IsCompleted, "the logout", 1800);
            Assert.IsTrue(logout.Result.Cleared);
            yield return Frames(3);
            CollectionAssert.AreEqual(new[] { ClientPhase.NeedsLogin }, phases, "EndSession settles NeedsLogin");
            Assert.IsFalse(console.HasFocus, "the console does not open after a logout");
            Assert.IsFalse(printed.Exists(line => line.StartsWith(TowerBootstrap.LoginNeededMessage, StringComparison.Ordinal)), "no login prompt after a logout: " + string.Join(" | ", printed));

            phases.Clear();
            var again = tower.Account.LoginAsync(username, Password);
            yield return Until(() => again.IsCompleted, "the second login", 1800);
            Assert.IsTrue(again.Result.Ok, "login again: " + again.Result.ErrorKey);
            yield return Until(() => tower.State.Phase == ClientPhase.Playing, "the tower plays again", 3600);
            CollectionAssert.AreEqual(new[] { ClientPhase.Connecting, ClientPhase.Loading, ClientPhase.Playing }, phases, "the second login");
            Assert.IsFalse(console.HasFocus, "the console stays closed");
            runner.Printed -= printed.Add;
        }
    }
}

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
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The decision and information dialogs on running towers: a bomb the console opens shows from
    /// the status block (also after the tower is saved and loaded again) and its button answers it;
    /// a decision that runs out of time closes and words the news line; a tower loaded with a
    /// pending rating shows the stars dialog and its button lets the clock go; a new tower gets the
    /// welcome, and so does the next one; and a fire at x5 pauses the tower.
    /// </summary>
    public sealed class EventDialogsPlayTests
    {
        readonly InputTestFixture input = new InputTestFixture();
        readonly List<string> errors = new List<string>();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        Mouse mouse = null!;
        object? previousUpdateMode;
        Func<TowerSource> startTower = () => DevTowers.Load("every-unit");
        int startSpeed;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.AddDevice<Keyboard>();
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = startTower();
                loaded.InitialSpeed = startSpeed;
            };
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            previousUpdateMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
            errors.Clear();
            Application.logMessageReceivedThreaded += OnLog;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            UiTestPanel.EventSystemUpdateMode().SetValue(null, previousUpdateMode);
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            startTower = () => DevTowers.Load("every-unit");
            startSpeed = 0;
            yield return null;
            input.TearDown();
        }

        void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            lock (errors) errors.Add(message);
        }

        IEnumerator Load(string tower, int speed = 0)
        {
            startTower = () => DevTowers.Load(tower);
            yield return Load(speed);
        }

        IEnumerator Load(int speed)
        {
            startSpeed = speed;
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var deadline = Time.realtimeSinceStartup + 60f;
            while (bootstrap!.Frame?.Phase != HostPhase.Running && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            input.Set(mouse.position, new Vector2(1f, 1f));
            for (var index = 0; index < 5; index++) yield return null;
        }

        static IEnumerator Until(Func<bool> condition, string what, int frames = 900)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        static UiRoot Ui => UiRoot.Current!;

        RenderFrame Frame => bootstrap!.Frame!;

        /// <summary>Runs a console line and waits for it to finish.</summary>
        IEnumerator Console(string line)
        {
            var runner = bootstrap!.GetComponent<ConsoleRunner>();
            Assert.IsNotNull(runner, "the dev console runs on the bootstrap");
            var finished = new List<(string Message, bool Ok)>();
            void Note(string message, bool ok) => finished.Add((message, ok));
            runner.LineFinished += Note;
            runner.Enqueue(line);
            yield return Until(() => finished.Count > 0, "'" + line + "' finished");
            runner.LineFinished -= Note;
            Assert.IsTrue(finished[0].Ok, finished[0].Message);
        }

        /// <summary>Replaces the tower and waits for its first running frame.</summary>
        IEnumerator ReplaceWith(TowerSource source)
        {
            var epoch = bootstrap!.Host.Replace(source);
            yield return Until(() => Frame.TowerEpoch == epoch && Frame.Phase == HostPhase.Running, "the new tower runs");
        }

        static Vector2 ScreenOfPanel(Vector2 panel) => new Vector2(panel.x * Ui.Scale, Screen.height - panel.y * Ui.Scale);

        /// <summary>A click on an element: through the test mouse where it is on the batch screen, else a submit to the focused button.</summary>
        IEnumerator ClickElement(VisualElement element)
        {
            Assert.IsTrue(element.enabledInHierarchy, element.name + " is on");
            var center = element.worldBound.center;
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
                var picked = element.panel.Pick(center);
                Assert.IsTrue(picked != null && (picked == element || element.Contains(picked)), element.name + " is on top at " + center + ", not " + picked?.name);
                element.Focus();
                yield return null;
                using (var submit = NavigationSubmitEvent.GetPooled()) element.panel.visualTree.SendEvent(submit);
                yield return null;
                element.Blur();
            }
            yield return null;
            yield return null;
        }

        static VisualElement DialogFrame(string id) =>
            Ui.Layer(UiLayer.Dialogs).Q("tm-dialog-" + id) ?? throw new AssertionException("no dialog " + id + " on the dialogs layer");

        static List<Button> Buttons(string id) => DialogFrame(id).Q("tm-dialog-buttons").Query<Button>().ToList();

        static string Text(string id, string name) => DialogFrame(id).Q<Label>(name).text;

        static ActiveDecision OpenDecision(RenderFrame frame) => frame.Ui.Status.Decisions.Single();

        [UnityTest]
        public IEnumerator BombDecisionOpensFromTheStatusBlockAndAnswers()
        {
            yield return Load("bomb-search");
            Assert.AreEqual(0, Frame.Ui.Status.Decisions.Count, "bomb-search's own threat was already refused");
            Assert.AreEqual(0, Ui.Dialogs.Count, "no dialog before the threat");

            yield return Console("event bomb");
            yield return Until(() => Ui.EventDialogs.ShownEventId != null, "the bomb's dialog shows");
            var decision = OpenDecision(Frame);
            Assert.AreEqual("bomb", decision.Kind);
            Assert.AreEqual(decision.Id, Ui.EventDialogs.ShownEventId, "the dialog is the status block's decision");
            var id = EventDialogsPresenter.DecisionIdPrefix + decision.Id;
            var spec = Ui.Dialogs.Front!;
            Assert.AreEqual(id, spec.Id);
            Assert.AreEqual(DialogKind.Decision, spec.Kind);
            Assert.IsFalse(spec.Scrim, "a decision has no scrim");
            Assert.AreEqual("AMENAZA DE BOMBA", Text(id, "tm-dialog-title"));
            StringAssert.Contains(UiFormat.Money(decision.Amount), Text(id, "tm-dialog-body"));
            Assert.AreEqual(DecisionModel.DeadlineText(Ui.Strings, Frame.Step, decision.DeadlineStep), Text(id, "tm-dialog-deadline"));
            var labels = Buttons(id).Select(button => button.text).ToArray();
            CollectionAssert.AreEqual(new[] { "PAGAR " + UiFormat.Money(decision.Amount), "NO PAGAR" }, labels);
            Assert.IsTrue(spec.Buttons[1].Default, "the default option is last and red");
            Assert.IsTrue(Ui.Dialogs.CloseFrontWithSafeChoice(), "Esc stops at the decision");
            Assert.IsTrue(Ui.Dialogs.IsOpen(id), "Esc leaves the decision open");

            // Saved and loaded again, the tower's open decision shows from its status block.
            byte[]? saved = null;
            bootstrap!.Host.Dev(DevRequest.SaveToBytes(bytes => saved = bytes));
            yield return Until(() => saved != null, "the tower is saved");
            var source = TowerSource.FromGzip(saved!);
            source.LocalOnly = true;
            yield return ReplaceWith(source);
            yield return Until(() => Ui.EventDialogs.ShownEventId == decision.Id, "the loaded tower shows its open decision");
            Assert.AreEqual(1, Ui.Dialogs.Count, "one dialog");

            var refuse = Buttons(id)[1];
            yield return ClickElement(refuse);
            Assert.IsFalse(Ui.Dialogs.IsOpen(id), "the answer closes the dialog");
            yield return Until(() => Frame.Ui.Status.Decisions.Count == 0, "the answer closes the decision");
            for (var index = 0; index < 10; index++) yield return null;
            Assert.AreEqual(0, Ui.Dialogs.Count, "the dialog stays closed");
            Assert.IsFalse(Ui.Notices.Items.Any(notice => notice.Key == "news.decisionDefault"), "an answer is not a timeout");
            lock (errors) CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator ADecisionOpensInFrontOfAnInformationMessage()
        {
            yield return Load("bomb-search");

            // A tower-rank message waits for the player when the bomb comes: both show, the decision in front.
            Ui.EventDialogs.OnEvent(new WeddingCompletedEvent { Step = Frame.Step }, Frame.TowerEpoch);
            yield return Until(() => Ui.EventDialogs.ShownInfo != null, "the tower-rank message shows");
            var infoId = Ui.EventDialogs.ShownInfoDialogId!;
            yield return Console("event bomb");
            yield return Until(() => Ui.EventDialogs.ShownEventId != null, "the bomb's dialog shows beside the message");
            var decisionId = Ui.EventDialogs.ShownDecisionDialogId!;
            Assert.AreEqual(2, Ui.Dialogs.Count, "both dialogs are open");
            Assert.IsTrue(Ui.Dialogs.IsOpen(infoId), "the message stays open");
            Assert.AreEqual(decisionId, Ui.Dialogs.Front!.Id, "the decision is in front");
            Assert.IsTrue(Ui.Dialogs.CloseFrontWithSafeChoice(), "Esc stops at the decision");
            Assert.AreEqual(2, Ui.Dialogs.Count, "Esc closes neither");

            yield return ClickElement(Buttons(decisionId)[1]);
            Assert.IsFalse(Ui.Dialogs.IsOpen(decisionId), "the answer closes the decision");
            Assert.AreEqual(infoId, Ui.Dialogs.Front!.Id, "the message is in front again");
            Assert.IsTrue(Ui.Dialogs.CloseFrontWithSafeChoice(), "Esc closes the message");
            Assert.AreEqual(0, Ui.Dialogs.Count);

            // A message that comes while a decision is open goes behind it.
            yield return Console("event bomb");
            yield return Until(() => Ui.EventDialogs.ShownEventId != null, "the second bomb's dialog shows");
            decisionId = Ui.EventDialogs.ShownDecisionDialogId!;
            Ui.EventDialogs.OnEvent(new WeddingCompletedEvent { Step = Frame.Step }, Frame.TowerEpoch);
            yield return Until(() => Ui.EventDialogs.ShownInfo != null, "the message shows behind the decision");
            Assert.AreEqual(2, Ui.Dialogs.Count, "both dialogs are open");
            Assert.AreEqual(decisionId, Ui.Dialogs.Front!.Id, "the decision stays in front");
            lock (errors) CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator ATimedOutDecisionClosesAndWordsItsNotice()
        {
            yield return Load("bomb-search");
            yield return Console("event bomb");
            yield return Until(() => Ui.EventDialogs.ShownEventId != null, "the bomb's dialog shows");
            var decision = OpenDecision(Frame);
            var id = EventDialogsPresenter.DecisionIdPrefix + decision.Id;

            var steps = (int)(decision.DeadlineStep - Frame.Step) + 2;
            bootstrap!.Host.Dev(DevRequest.RunSteps(steps));
            yield return Until(() => !Ui.Dialogs.IsOpen(id), "the dialog closes at the deadline");
            yield return Until(() => Ui.Notices.Items.Any(notice => notice.Key == "news.decisionDefault"), "the timeout's notice");
            var notice = Ui.Notices.Items.Last(item => item.Key == "news.decisionDefault");
            Assert.AreEqual("Se terminó el plazo. Se aplicó: No pagar.", notice.Text);
            // The news line shows it once the notices before it had their time.
            var deadline = Time.realtimeSinceStartup + 30f;
            while (!ReferenceEquals(Ui.NewsLine.Shown, notice) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreSame(notice, Ui.NewsLine.Shown, "the news line shows the timeout's notice");

            // A late answer is refused by the engine and says so in a toast.
            Ui.EventDialogs.Answer(decision.Id, "pay");
            yield return Until(() => Ui.Toasts.Text.text == Ui.Strings.Get("error.EVENT_EXPIRED"), "the toast says the time is up");
            Assert.AreEqual(0, Ui.Dialogs.Count, "nothing reopens");
        }

        [UnityTest]
        public IEnumerator StarsPendingShowsTheStarsDialogAndAcceptReleasesTheClock()
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "DevTowers", "state-vertical-slice.json")));
            state.StarsPending = true;
            var json = EngineApi.SerializeState(state);
            startTower = () =>
            {
                var source = TowerSource.FromJson(json);
                source.LocalOnly = true;
                return source;
            };
            yield return Load(GameSpeeds.Slowest);
            yield return Until(() => Ui.EventDialogs.ShownInfo != null, "the stars dialog shows");
            Assert.IsTrue(Frame.StarsPending, "the tower waits for the player");
            var stars = Frame.Ui.Status.Stars;
            Assert.AreEqual(stars, Ui.EventDialogs.ShownInfo!.Stars);
            var id = Ui.EventDialogs.ShownInfoDialogId!;
            var spec = Ui.Dialogs.Front!;
            Assert.AreEqual(DialogKind.Information, spec.Kind);
            Assert.IsTrue(spec.Scrim, "a new rating holds the game: the scrim");
            Assert.IsFalse(spec.Closable, "no close button and no Esc");
            Assert.IsNull(DialogFrame(id).Q<Button>(DialogHost.CloseButtonName), "no close button");
            Assert.AreEqual(Ui.Strings.UpperOf(Ui.Strings.Format(StringKeys.StarsUpTitle, ("n", stars.ToString()))), Text(id, "tm-dialog-title"));
            CollectionAssert.AreEqual(new[] { "ACEPTAR Y CONTINUAR" }, Buttons(id).Select(button => button.text));
            Assert.IsTrue(Ui.Dialogs.CloseFrontWithSafeChoice(), "Esc stops at the message");
            Assert.IsTrue(Ui.Dialogs.IsOpen(id), "Esc leaves it open");

            var held = Frame.Step;
            for (var index = 0; index < 30; index++) yield return null;
            Assert.AreEqual(held, Frame.Step, "the clock stands still at x1");

            yield return ClickElement(Buttons(id)[0]);
            Assert.IsFalse(Ui.Dialogs.IsOpen(id), "the button closes the message");
            yield return Until(() => !Frame.StarsPending, "the accept releases the rating");
            yield return Until(() => Frame.Step > held, "the clock runs again");
            for (var index = 0; index < 30; index++) yield return null;
            Assert.AreEqual(0, Ui.Dialogs.Count, "the message does not come back");
            lock (errors) CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator WelcomeShowsOnANewTower()
        {
            yield return Load("every-unit");
            Assert.IsNull(Ui.EventDialogs.ShownInfo, "a built tower gets no welcome");

            yield return ReplaceWith(TowerSource.New(7));
            yield return Until(() => Ui.EventDialogs.ShownInfo != null, "the welcome shows");
            var id = Ui.EventDialogs.ShownInfoDialogId!;
            Assert.AreEqual("BIENVENIDA", Text(id, "tm-dialog-title"));
            Assert.AreEqual(Ui.Strings.Get(StringKeys.WelcomeBody), Text(id, "tm-dialog-body"));
            var spec = Ui.Dialogs.Front!;
            Assert.IsFalse(spec.Scrim, "the welcome lets the tower show");
            CollectionAssert.AreEqual(new[] { "ACEPTAR" }, Buttons(id).Select(button => button.text));
            Assert.IsNotNull(DialogFrame(id).Q<Button>(DialogHost.CloseButtonName), "a close button");

            Assert.IsTrue(Ui.Dialogs.CloseFrontWithSafeChoice(), "Esc closes the welcome");
            Assert.AreEqual(0, Ui.Dialogs.Count);
            for (var index = 0; index < 10; index++) yield return null;
            Assert.IsNull(Ui.EventDialogs.ShownInfo, "the welcome shows once per tower");

            // The next new tower gets its own welcome.
            yield return ReplaceWith(TowerSource.New(8));
            yield return Until(() => Ui.EventDialogs.ShownInfo != null, "the next tower's welcome shows");
            Assert.AreEqual("BIENVENIDA", Text(Ui.EventDialogs.ShownInfoDialogId!, "tm-dialog-title"));
            Assert.AreEqual(1, Ui.Dialogs.Count, "one dialog");
            lock (errors) CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator AutoPausePausesOnFireAboveX1()
        {
            yield return Load("event-showcase");
            const int x5 = 3;
            Assert.AreEqual(5, GameSpeeds.Multipliers[x5]);
            Ui.SpeedRow.Pick(x5);
            yield return Until(() => bootstrap!.Host.Speed == x5, "the tower runs at x5");

            yield return Console("event fire");
            yield return Until(() => bootstrap!.Host.Speed == GameSpeeds.Paused, "the fire pauses the tower");
            Assert.AreEqual(x5, Ui.SpeedRow.Remembered, "Space goes back to x5");
            yield return Until(() => Ui.EventDialogs.ShownEventId != null, "the fire's dialog shows");
            var decision = OpenDecision(Frame);
            Assert.AreEqual("fire", decision.Kind);
            var id = EventDialogsPresenter.DecisionIdPrefix + decision.Id;
            Assert.AreEqual("INCENDIO", Text(id, "tm-dialog-title"));
            StringAssert.Contains("piso " + decision.Level, Text(id, "tm-dialog-body"));
            CollectionAssert.AreEqual(new[] { "LLAMAR AL HELICÓPTERO ($500.000)", "NO LLAMAR" }, Buttons(id).Select(button => button.text));
            lock (errors) CollectionAssert.IsEmpty(errors);
        }
    }
}
